using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sidekick.Common;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Saved;

namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// Remembers what belongs to the shop, also after a restart: the money, what the player has already, found prices and saved offers.
/// </summary>
public sealed class ShopBook
{
    private const int MostSaved = 60;

    /// <summary>
    /// Found prices are only a help for a while. After this time they say nothing any more.
    /// </summary>
    private static readonly TimeSpan FoundAge = TimeSpan.FromDays(2);

    private readonly ILogger<ShopBook> logger;

    private readonly string path;

    private readonly Lock gate = new();

    private readonly SemaphoreSlim saveGate = new(1, 1);

    private ShopFile? file;

    /// <summary>
    /// Creates the book with the file of the app.
    /// </summary>
    /// <param name="logger">The logger.</param>
    public ShopBook(ILogger<ShopBook> logger)
        : this(logger, SidekickPaths.GetDataFilePath("shop.json"))
    {
    }

    /// <summary>
    /// Creates the book with another file, for tests.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="path">The path of the file.</param>
    internal ShopBook(ILogger<ShopBook> logger, string path)
    {
        this.logger = logger;
        this.path = path;
    }

    /// <summary>
    /// Raised when anything changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets everything.
    /// </summary>
    public ShopFile Current
    {
        get
        {
            lock (gate)
            {
                return Load();
            }
        }
    }

    /// <summary>
    /// Gets the money of the player in Exalted Orbs, or null when it isn't known.
    /// </summary>
    /// <param name="rates">What currencies are worth.</param>
    public decimal? GetMoney(ShopRates rates) => Current is { Money: { } money, MoneyCurrency: var currency } ? rates.Convert(money, currency, ShopRates.Exalted) : null;

    /// <summary>
    /// Remembers how much the player can spend.
    /// </summary>
    /// <param name="money">The amount, or null to forget it.</param>
    /// <param name="currency">Its currency.</param>
    public void SetMoney(decimal? money, string currency) => Update(x => x with
    {
        Money = money is > 0 ? money : null,
        MoneyCurrency = currency,
    });

    /// <summary>
    /// Shows prices in the next currency: the usual one, Exalted, Chaos and Divine Orbs.
    /// </summary>
    public void ShowNextCurrency() => Update(x => x with
    {
        ShownCurrency = x.ShownCurrency switch
        {
            null => ShopRates.Exalted,
            ShopRates.Exalted => ShopRates.Chaos,
            ShopRates.Chaos => ShopRates.Divine,
            _ => null,
        },
    });

    /// <summary>
    /// Whether the player said to have something.
    /// </summary>
    /// <param name="guideId">The guide.</param>
    /// <param name="key">The key of the item on the list.</param>
    public bool IsOwned(string guideId, string key) => Current.Owned.GetValueOrDefault(guideId)?.Contains(key) == true;

    /// <summary>
    /// Remembers that the player has something, or doesn't.
    /// </summary>
    /// <param name="guideId">The guide.</param>
    /// <param name="key">The key of the item on the list.</param>
    /// <param name="isOwned">Whether the player has it.</param>
    public void SetOwned(string guideId, string key, bool isOwned) => Update(x =>
    {
        var keys = (x.Owned.GetValueOrDefault(guideId) ?? []).Where(y => y != key);
        return x with { Owned = new Dictionary<string, IReadOnlyList<string>>(x.Owned) { [guideId] = [.. isOwned ? keys.Append(key) : keys] } };
    });

    /// <summary>
    /// Gets what a search found before, or null when there was none lately.
    /// </summary>
    /// <param name="key">What was looked for.</param>
    public FoundPrice? GetFound(string key) => Current.Found.GetValueOrDefault(key) is { } found && DateTimeOffset.Now - found.At < FoundAge ? found : null;

    /// <summary>
    /// Remembers what a search found.
    /// </summary>
    /// <param name="key">What was looked for.</param>
    /// <param name="found">What was found.</param>
    public void SetFound(string key, FoundPrice found) => Update(x => x with
    {
        Found = new Dictionary<string, FoundPrice>(x.Found.Where(y => DateTimeOffset.Now - y.Value.At < FoundAge)) { [key] = found },
    });

    /// <summary>
    /// Whether something is saved.
    /// </summary>
    /// <param name="id">Its id.</param>
    public bool IsSaved(string id) => Current.Saved.Any(x => x.Id == id);

    /// <summary>
    /// Saves something, or changes what is saved.
    /// </summary>
    /// <param name="item">The saved thing.</param>
    public void Save(SavedItem item) => Update(x =>
    {
        var index = x.Saved.ToList().FindIndex(y => y.Id == item.Id);
        return x with { Saved = index < 0 ? [item, .. x.Saved.Take(MostSaved - 1)] : [.. x.Saved.Take(index), item, .. x.Saved.Skip(index + 1)] };
    });

    /// <summary>
    /// Forgets something.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <returns>Whether it was saved.</returns>
    public bool RemoveSaved(string id)
    {
        if (!IsSaved(id)) return false;

        Update(x => x with { Saved = x.Saved.Where(y => y.Id != id).ToList() });
        return true;
    }

    /// <summary>
    /// Changes the items the player may sell.
    /// </summary>
    /// <param name="change">Gets the new list from the last one.</param>
    public void SetSelling(Func<IReadOnlyList<Sell.SellItem>, IReadOnlyList<Sell.SellItem>> change) => Update(x => x with { Selling = change(x.Selling) });

    private void Update(Func<ShopFile, ShopFile> change)
    {
        lock (gate)
        {
            file = change(Load());
        }

        _ = SaveAsync();
        Changed?.Invoke();
    }

    private ShopFile Load()
    {
        if (file != null) return file;

        try
        {
            file = File.Exists(path) ? JsonSerializer.Deserialize<ShopFile>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "[Shop] What the shop remembers could not be read.");
        }

        return file ??= new ShopFile();
    }

    private async Task SaveAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            // Half a file would lose everything when the app is closed meanwhile.
            var temporary = path + ".new";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(Current));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "[Shop] What the shop remembers could not be saved.");
        }
        finally
        {
            saveGate.Release();
        }
    }
}
