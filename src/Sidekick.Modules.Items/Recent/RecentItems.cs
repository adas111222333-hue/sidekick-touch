using System.Text.Json;
using Microsoft.Extensions.Logging;
using Sidekick.Common;
using Sidekick.Game.Parser.Items;

namespace Sidekick.Modules.Items.Recent;

/// <summary>
/// Remembers the last items that were checked and what they cost, also after a restart.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed class RecentItems(ILogger<RecentItems> logger)
{
    private const int MostItems = 30;

    private readonly Lock gate = new();

    private readonly SemaphoreSlim saveGate = new(1, 1);

    private List<RecentItem>? items;

    /// <summary>
    /// Raised when an item was added or its price changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets the items, the last one first.
    /// </summary>
    public IReadOnlyList<RecentItem> All
    {
        get
        {
            lock (gate)
            {
                return [.. Load()];
            }
        }
    }

    private static string FilePath => SidekickPaths.GetDataFilePath("recent-items.json");

    /// <summary>
    /// Remembers an item that is checked now.
    /// </summary>
    /// <param name="item">The item.</param>
    public void Add(Item item)
    {
        var text = item.Text.Text;
        var type = item.Type ?? item.Definition.Name;
        Update(list =>
        {
            var before = list.Find(x => x.Text == text);
            list.RemoveAll(x => x.Text == text);
            list.Insert(0, new RecentItem
            {
                Text = text,
                Name = string.IsNullOrEmpty(item.Name) ? type : item.Name,
                Type = string.IsNullOrEmpty(item.Name) || item.Name == type ? null : type,
                Rarity = item.Properties.Rarity.ToString(),
                At = DateTimeOffset.Now,
                Amount = before?.Amount,
                Currency = before?.Currency,
            });
            if (list.Count > MostItems)
            {
                list.RemoveRange(MostItems, list.Count - MostItems);
            }

            return true;
        });
    }

    /// <summary>
    /// Remembers what an item costs.
    /// </summary>
    /// <param name="text">The text of the item.</param>
    /// <param name="amount">The price.</param>
    /// <param name="currency">Its currency.</param>
    public void SetPrice(string text, decimal amount, string? currency) => Update(list =>
    {
        var index = list.FindIndex(x => x.Text == text);
        if (index < 0 || (list[index].Amount == amount && list[index].Currency == currency))
        {
            return false;
        }

        list[index] = list[index] with
        {
            Amount = amount,
            Currency = currency,
        };
        return true;
    });

    /// <summary>
    /// Forgets all items.
    /// </summary>
    public void Clear() => Update(list =>
    {
        list.Clear();
        return true;
    });

    private void Update(Func<List<RecentItem>, bool> change)
    {
        lock (gate)
        {
            if (!change(Load()))
            {
                return;
            }
        }

        _ = SaveAsync();
        Changed?.Invoke();
    }

    private List<RecentItem> Load()
    {
        if (items != null)
        {
            return items;
        }

        try
        {
            items = File.Exists(FilePath) ? JsonSerializer.Deserialize<List<RecentItem>>(File.ReadAllText(FilePath)) : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "[Recent] The recent items could not be read.");
        }

        return items ??= [];
    }

    private async Task SaveAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            // Half a file would lose everything when the app is closed meanwhile.
            var temporary = FilePath + ".new";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(All));
            File.Move(temporary, FilePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(e, "[Recent] The recent items could not be saved.");
        }
        finally
        {
            saveGate.Release();
        }
    }
}
