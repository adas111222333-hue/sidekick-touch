using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Filters;
using Sidekick.Common.Exceptions;
using Sidekick.Game.Parser;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Properties;
using Sidekick.Game.Parser.QuickPrice;
using Sidekick.Modules.Items.Exchange;
using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop.Sell;

/// <summary>
/// Finds out what items are worth. What poe.ninja knows needs no search. For everything else it says first whether a search makes sense, because the trade
/// site only allows a few.
/// </summary>
/// <param name="itemParser">Reads the items.</param>
/// <param name="propertyParser">Reads their numbers.</param>
/// <param name="statParser">Reads their stats.</param>
/// <param name="pseudoParser">Adds up their stats.</param>
/// <param name="tradeFilterParser">The filters every search has.</param>
/// <param name="selector">Knows which stats make the price.</param>
/// <param name="tradeService">The trade site.</param>
/// <param name="market">The usual prices.</param>
/// <param name="logger">The logger.</param>
public sealed class SellPricer
(
    ItemParser itemParser,
    PropertyParser propertyParser,
    StatParser statParser,
    PseudoParser pseudoParser,
    TradeFilterParser tradeFilterParser,
    QuickPriceSelector selector,
    IItemTradeService tradeService,
    MarketPrices market,
    ILogger<SellPricer> logger
)
{
    /// <summary>
    /// Two good stats, or one great one with something on top. Below that, items lie in the trade site for days.
    /// </summary>
    private const double WorthOfSearch = 1.6;

    /// <summary>
    /// With at least this many items, their prices say something.
    /// </summary>
    private const int EnoughItems = 5;

    private const int MostSearches = 2;

    private const int PageSize = 10;

    /// <summary>
    /// The place in the list of the price that is shown as the usual one, like for a single price check.
    /// </summary>
    private const int UsualPlace = 6;

    /// <summary>
    /// Reads an item and says what is known about its price without a search.
    /// </summary>
    /// <param name="text">The text the game copied.</param>
    /// <returns>The item, or null when it can't be read.</returns>
    public async Task<SellItem?> ReadAsync(string text)
    {
        Item item;
        try
        {
            item = itemParser.ParseItem(text);
        }
        catch (Exception e) when (e is SidekickException or ArgumentException or InvalidOperationException)
        {
            logger.LogInformation("[Sell] An item could not be read: {Message}", e.Message);
            return null;
        }

        var type = item.Type ?? item.Definition.Name;
        var result = new SellItem
        {
            Text = text,
            Name = string.IsNullOrEmpty(item.Name) ? type : item.Name,
            BaseType = item.InvariantTradeItem?.Type ?? item.InvariantDefinition?.Name,
            Rarity = item.Properties.Rarity.ToString(),
            Count = StackSize.Read(text),
        };
        try
        {
            if (await FindUsualAsync(item) is { } entry)
            {
                return result with
                {
                    State = SellState.Usual,
                    Price = entry.Price,
                    Note = entry.IsUncertain ? "Few are traded, so take it as a guess" : null,
                };
            }
        }
        catch (Exception e) when (e is SidekickException or HttpRequestException or OperationCanceledException)
        {
            logger.LogWarning(e, "[Sell] The usual prices could not be loaded.");
        }

        if (item.Properties.Unidentified) return result with { State = SellState.Unknown, Note = "Identify it first" };
        if (!QuickPriceSelector.CanSelect(item)) return result with { State = SellState.Unknown };
        if (item.Properties.Rarity == Rarity.Unique) return result with { State = SellState.Open };

        var worth = await selector.JudgeAsync(item, await GetFiltersAsync(item));
        return result with { State = worth >= WorthOfSearch ? SellState.Open : SellState.Junk };
    }

    /// <summary>
    /// Looks on the trade site for what items like it cost.
    /// </summary>
    /// <param name="sold">The item.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    public async Task<SellItem> SearchAsync(SellItem sold, CancellationToken cancellationToken = default)
    {
        try
        {
            var item = itemParser.ParseItem(sold.Text);
            var filters = await GetFiltersAsync(item);
            var selection = await selector.SelectAsync(item, filters);
            var found = await tradeService.Search(item, filters);
            for (var search = 1; search < MostSearches && found.Total < EnoughItems && selection?.Loosen() == true; search++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                found = await tradeService.Search(item, filters);
            }

            cancellationToken.ThrowIfCancellationRequested();
            var ids = (found.Result ?? []).Take(PageSize).ToList();
            if (ids.Count == 0 || found.Id == null) return sold with { State = SellState.Unknown, Price = null, UpTo = null, Note = "Nothing like it is on sale" };

            var rates = await market.GetRatesAsync(cancellationToken);
            var prices = (await tradeService.GetResults(item.Game, found.Id, ids, cancellationToken))
                .Select(x => x.Listing.Price)
                .Where(x => x is { Amount: > 0 })
                .Select(x => rates.Convert(x!.Amount, x.Currency, ShopRates.Exalted))
                .OfType<decimal>()
                .ToList();
            if (prices.Count == 0) return sold with { State = SellState.Unknown, Price = null, UpTo = null, Note = "Nobody wrote a price" };

            var usual = prices[Math.Min(prices.Count - 1, UsualPlace)];
            return sold with
            {
                State = SellState.Found,
                Price = prices[0],
                UpTo = usual > prices[0] ? usual : null,
                Note = found.Total < 3 ? $"Only {found.Total} on sale, so take it as a guess" : selection?.IsLoose == true ? "Few are as good, so it can be worth more" : $"{found.Total} like it on sale",
            };
        }
        catch (SidekickException e)
        {
            return sold with { State = SellState.Open, Note = e.Message };
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(e, "[Sell] The search for {Name} failed.", sold.Name);
            return sold with { State = SellState.Open, Note = "The trade site didn't answer" };
        }
    }

    private async Task<MarketEntry?> FindUsualAsync(Item item)
    {
        // The name of a rare is only a name, and a white base has no usual price.
        if (item.Properties.Rarity is Rarity.Rare or Rarity.Magic or Rarity.Normal && item.InvariantDefinition is not { NinjaExchangeItems.Count: > 0 }) return null;

        var names = new[] { item.InvariantTradeItem?.Name, item.InvariantDefinition?.NinjaExchangeItems?.FirstOrDefault()?.Name, item.InvariantDefinition?.Name }
            .OfType<string>()
            .Where(x => x.Length > 0)
            .Distinct()
            .ToList();
        var prices = await market.FindAsync(names);
        return names.Select(x => prices.GetValueOrDefault(x)).FirstOrDefault(x => x != null);
    }

    private async Task<List<TradeFilter>> GetFiltersAsync(Item item) =>
    [
        .. await propertyParser.GetFilters(item),
        .. await statParser.GetFilters(item),
        .. await pseudoParser.GetFilters(item),
        .. await tradeFilterParser.GetFilters(item),
    ];
}
