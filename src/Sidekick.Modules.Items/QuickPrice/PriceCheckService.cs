using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade.Clients;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Modules.Items.Recent;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Trade;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// The price check of the item that is shown: what is known about its price, and the search for more.
/// </summary>
/// <param name="estimator">Finds out what the item is worth.</param>
/// <param name="tradeService">Keeps the list of items that were found.</param>
/// <param name="market">What the currencies are worth.</param>
/// <param name="recentItems">Remembers the price for later.</param>
/// <param name="settings">Whether the player wants to be asked before a search.</param>
/// <param name="logger">The logger.</param>
public sealed class PriceCheckService
(
    PriceEstimator estimator,
    TradeService tradeService,
    MarketPrices market,
    RecentItems recentItems,
    ISettingsService settings,
    ILogger<PriceCheckService> logger
)
{
    /// <summary>
    /// Whether the panel with all the stats and numbers to change is open.
    /// </summary>
    public const string AdjustSettingKey = "PriceCheck_AdjustOpen";

    private const string NoAnswer = "The trade site didn't answer. Check your internet and try again.";

    private CancellationTokenSource? source;

    /// <summary>
    /// Raised when anything here changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets the item, or null before the first one.
    /// </summary>
    public Item? Item { get; private set; }

    /// <summary>
    /// Gets everything the item can be searched by.
    /// </summary>
    public List<TradeFilter> Filters { get; private set; } = [];

    /// <summary>
    /// Gets what is known without a search, or null while that is looked up.
    /// </summary>
    public PriceOutlook? Outlook { get; private set; }

    /// <summary>
    /// Gets what the item is worth, or null when it wasn't looked up.
    /// </summary>
    public PriceEstimate? Estimate { get; private set; }

    /// <summary>
    /// Gets what the currencies are worth.
    /// </summary>
    public ShopRates Rates { get; private set; } = ShopRates.Unknown;

    /// <summary>
    /// Gets a value indicating whether the trade site is asked right now.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Gets what is looked for right now.
    /// </summary>
    public IReadOnlyList<string> LookingFor { get; private set; } = [];

    /// <summary>
    /// Gets a value indicating whether the prices are from a search with the numbers of the player.
    /// </summary>
    public bool IsOwnSearch { get; private set; }

    /// <summary>
    /// Gets why the last search failed, or null.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// Shows another item, and looks up its price when that makes sense.
    /// </summary>
    /// <param name="item">The item.</param>
    public async Task StartAsync(Item item)
    {
        source?.Cancel();
        Item = item;
        (Filters, Outlook, Estimate, Error, IsRunning, IsOwnSearch, LookingFor) = ([], null, null, null, false, false, []);
        tradeService.Init();
        Changed?.Invoke();

        var filters = GetTidy(await estimator.GetFiltersAsync(item));
        if (Item != item) return;

        Filters = filters;
        Changed?.Invoke();
        await LoadRatesAsync();
        var outlook = await estimator.LookAsync(item, filters);
        if (Item != item) return;

        Outlook = outlook;
        if (outlook.Usual is { } usual) Finish(usual);
        else if (outlook.IsWorthSearch && await settings.GetBoolAsync(TouchSettingKeys.QuickPrice)) await RunAsync();
        else Changed?.Invoke();
    }

    /// <summary>
    /// Finds out what the item is worth, without any choice of the player.
    /// </summary>
    public Task RunAsync() => SearchAsync(false, async (item, token) =>
    {
        var estimate = await estimator.SearchAsync(item, Filters, onStep: ShowStep, cancellationToken: token);
        if (token.IsCancellationRequested) return null;

        tradeService.Show(estimate.Search, estimate.Offers);
        return estimate;
    });

    /// <summary>
    /// Searches with the filters as the player set them.
    /// </summary>
    public Task SearchAsync() => SearchAsync(true, async (item, _) => await tradeService.SearchItems(item, Filters)
        ? PriceEstimator.Summarize(tradeService.TradeItems, tradeService.ItemTradeResult?.Total ?? 0, Rates) with { Search = tradeService.ItemTradeResult, Searches = 1 }
        : null);

    /// <summary>
    /// Sets all filters back to how they were.
    /// </summary>
    public async Task ResetFiltersAsync()
    {
        if (Item is not { } item) return;

        foreach (var filter in Filters) await filter.Initialize(item, settings);
        Changed?.Invoke();
    }

    private async Task SearchAsync(bool isOwn, Func<Item, CancellationToken, Task<PriceEstimate?>> search)
    {
        if (Item is not { } item) return;

        source?.Cancel();
        using var current = new CancellationTokenSource();
        source = current;
        (IsRunning, Error, Estimate, IsOwnSearch, LookingFor) = (true, null, null, isOwn, []);
        tradeService.Clear();
        Changed?.Invoke();
        try
        {
            await LoadRatesAsync();
            var estimate = await search(item, current.Token);
            if (source == current && estimate != null) Finish(estimate);
        }
        catch (OperationCanceledException) when (current.IsCancellationRequested)
        {
            // Another item is shown by now, or another search was started.
        }
        catch (SidekickException e) when (source == current)
        {
            Error = e is ApiErrorException ? NoAnswer : string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x)));
        }
        catch (Exception e) when (source == current)
        {
            logger.LogError(e, "[Price] The price could not be looked up.");
            Error = NoAnswer;
        }
        finally
        {
            if (source == current)
            {
                source = null;
                IsRunning = false;
                Changed?.Invoke();
            }
        }
    }

    private void ShowStep(IReadOnlyList<string> lookingFor)
    {
        LookingFor = lookingFor;
        Changed?.Invoke();
    }

    private void Finish(PriceEstimate estimate)
    {
        Estimate = estimate;
        if (Item is { } item && estimate.Low is { } low)
        {
            var (amount, currency) = Rates.GetUsual(low);
            recentItems.SetPrice(item.Text.Text, amount, currency);
        }

        Changed?.Invoke();
    }

    private async Task LoadRatesAsync()
    {
        try
        {
            Rates = await market.GetRatesAsync();
        }
        catch (Exception e) when (e is SidekickException or HttpRequestException)
        {
            logger.LogWarning(e, "[Price] The rates of the currencies are not known.");
        }
    }

    /// <summary>
    /// Leaves out lines between groups that have nothing on one side.
    /// </summary>
    private static List<TradeFilter> GetTidy(List<TradeFilter> filters)
    {
        var result = new List<TradeFilter>();
        foreach (var filter in filters.Where(x => x is not SeparatorFilter || (result.Count > 0 && result[^1] is not SeparatorFilter))) result.Add(filter);
        while (result.Count > 0 && result[^1] is SeparatorFilter) result.RemoveAt(result.Count - 1);
        return result;
    }
}
