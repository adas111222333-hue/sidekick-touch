using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Common.Exceptions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.QuickPrice;
using Sidekick.Modules.Items.Recent;
using Sidekick.Modules.Items.Trade;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Looks up what an item is worth without any choice of the player. The results are in the usual list, so everything can still be changed there.
/// </summary>
public sealed class QuickPriceService : IDisposable
{
    /// <summary>
    /// With at least this many items, their prices say something.
    /// </summary>
    private const int EnoughItems = 5;

    /// <summary>
    /// The trade site only allows a few searches in a short time.
    /// </summary>
    private const int MostSearches = 3;

    /// <summary>
    /// The place in the list of the price that is shown as the usual one. The very first are often in a hurry to sell.
    /// </summary>
    private const int UsualPlace = 6;

    private readonly TradeService tradeService;

    private readonly QuickPriceSelector selector;

    private readonly RecentItems recentItems;

    private readonly ILogger<QuickPriceService> logger;

    private Item? current;

    /// <summary>
    /// Creates the service.
    /// </summary>
    public QuickPriceService(TradeService tradeService, QuickPriceSelector selector, RecentItems recentItems, ILogger<QuickPriceService> logger)
    {
        this.tradeService = tradeService;
        this.selector = selector;
        this.recentItems = recentItems;
        this.logger = logger;
        tradeService.Changed += OnTradeChanged;
    }

    /// <summary>
    /// Raised when anything here changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets a value indicating whether a price is being looked up.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Gets what the item is worth, or null when it wasn't looked up.
    /// </summary>
    public QuickPriceEstimate? Estimate { get; private set; }

    /// <summary>
    /// Gets why the last try failed, or null.
    /// </summary>
    public string? Error { get; private set; }

    /// <summary>
    /// Forgets the last item.
    /// </summary>
    /// <param name="item">The item that is shown now.</param>
    public void Reset(Item item)
    {
        current = item;
        IsRunning = false;
        Estimate = null;
        Error = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Picks the stats that matter and searches for them. Asks for less when there are too few items like that.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">The filters of the page, which are set to what is searched.</param>
    public async Task RunAsync(Item item, List<TradeFilter> filters)
    {
        Reset(item);
        IsRunning = true;
        Changed?.Invoke();
        try
        {
            var selection = await selector.SelectAsync(item, filters);
            Changed?.Invoke();

            var searches = 1;
            var isDone = await tradeService.SearchItems(item, filters, result =>
            {
                if (result.Total >= EnoughItems || searches >= MostSearches || selection?.Loosen() != true)
                {
                    return false;
                }

                searches++;
                Changed?.Invoke();
                return true;
            });

            // Another item is shown by now.
            if (!isDone || !ReferenceEquals(current, item))
            {
                return;
            }

            Estimate = Create(selection);
        }
        catch (SidekickException e) when (ReferenceEquals(current, item))
        {
            Error = string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x)));
        }
        catch (Exception e) when (ReferenceEquals(current, item))
        {
            logger.LogError(e, "[QuickPrice] The price could not be looked up.");
            Error = "The trade site didn't answer.";
        }
        finally
        {
            if (ReferenceEquals(current, item))
            {
                IsRunning = false;
                Changed?.Invoke();
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose() => tradeService.Changed -= OnTradeChanged;

    private QuickPriceEstimate Create(QuickPriceSelection? selection)
    {
        var prices = tradeService.TradeItems.Select(x => x.Listing.Price).Where(x => x is { Amount: > 0 }).ToList();
        var cheapest = prices.FirstOrDefault();
        var usual = prices.Count > 0 ? prices[Math.Min(prices.Count - 1, UsualPlace)] : null;
        return new QuickPriceEstimate(
            cheapest,
            usual?.Amount == cheapest?.Amount && usual?.Currency == cheapest?.Currency ? null : usual,
            tradeService.ItemTradeResult?.Total ?? 0,
            selection?.IsLoose == true,
            selection?.Picks.Select(x => Describe(x.Filter)).ToList() ?? []);
    }

    private static string Describe(TradeFilter filter) => filter switch
    {
        DoublePropertyFilter property => $"{property.Text} {property.Min:0}+",
        IntPropertyFilter property => $"{property.Text} {property.Min}+",
        StatFilter { Min: { } minimum } stat => $"{stat.Text} (from {minimum:0.##})",
        PseudoFilter { Min: { } minimum } stat => $"{stat.Text} (from {minimum:0.##})",
        _ => filter.Text,
    };

    /// <summary>
    /// Searches of the player say what the item is worth as well.
    /// </summary>
    private void OnTradeChanged()
    {
        if (current != null && !tradeService.IsLoading && tradeService.TradeItems.FirstOrDefault()?.Listing.Price is { Amount: > 0 } price)
        {
            recentItems.SetPrice(current.Text.Text, price.Amount, price.Currency);
        }
    }
}
