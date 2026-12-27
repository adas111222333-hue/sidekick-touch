using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;
using Sidekick.Game;
using Sidekick.Game.Parser;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Offers;

/// <summary>
/// Looks on the trade site for things that don't go in a gear slot, or that are known by their name: uniques, jewels, charms, flasks and gems.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="statParser">Knows the ids of stats on the trade site.</param>
/// <param name="items">Reads items.</param>
/// <param name="market">Knows what currencies are worth.</param>
/// <param name="settings">Knows the game.</param>
/// <param name="logger">The logger.</param>
public sealed class OfferFinder
(
    IItemTradeService tradeService,
    StatParser statParser,
    IItemAdvisor items,
    MarketPrices market,
    ISettingsService settings,
    ILogger<OfferFinder> logger
)
{
    /// <summary>
    /// The trade site gives out ten items at a time.
    /// </summary>
    private const int PageSize = 10;

    /// <summary>
    /// With fewer items than this, the search asks for less.
    /// </summary>
    private const int EnoughItems = 5;

    private const int MostStats = 6;

    /// <summary>
    /// Jewels and charms have few stats, so an item with this many of the wanted ones is a good one.
    /// </summary>
    private const int UsefulStats = 3;

    private static readonly Dictionary<string, string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Jewels"] = "jewel",
        ["Charms"] = "flask.charm",
        ["Life Flasks"] = "flask.life",
        ["Mana Flasks"] = "flask.mana",
    };

    /// <summary>
    /// Looks for offers.
    /// </summary>
    /// <param name="search">What to look for.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The offers, the cheapest first. Their score says how many of the wanted stats they have in percent.</returns>
    public async Task<UpgradeResult> FindAsync(OfferSearch search, CancellationToken cancellationToken = default)
    {
        if (await settings.GetGameAsync() != GameType.Poe2)
        {
            return new UpgradeResult { Problem = "This works for Path of Exile 2. Choose a PoE 2 league in the settings." };
        }

        try
        {
            var stats = GetStats(search);
            var most = Math.Min(UsefulStats, stats.Count);
            var result = await tradeService.Search(CreateQuery(search, stats, most), GameType.Poe2, cancellationToken: cancellationToken);
            for (var least = most - 1; least > 0 && result.Total < EnoughItems; least--)
            {
                result = await tradeService.Search(CreateQuery(search, stats, least), GameType.Poe2, cancellationToken: cancellationToken);
            }

            var rates = await market.GetRatesAsync(cancellationToken);
            return new UpgradeResult
            {
                Offers = await GetOffersAsync(search, result, 0, rates, cancellationToken),
                Total = result.Total,
                QueryId = result.Id,
                ListingIds = result.Result ?? [],
                LookedFor = stats.Count == 0 ? [search.Title] : stats.Select(x => StatName.Get(x.Text)).ToList(),
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SidekickException e)
        {
            return new UpgradeResult { Problem = string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x))) };
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Shop] The search for {Title} failed.", search.Title);
            return new UpgradeResult { Problem = "The trade site didn't answer." };
        }
    }

    /// <summary>
    /// Gets the next items of a search.
    /// </summary>
    /// <param name="search">What was looked for.</param>
    /// <param name="result">What was found so far.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task<UpgradeResult> GetMoreAsync(OfferSearch search, UpgradeResult result, CancellationToken cancellationToken = default)
    {
        if (result.QueryId == null || result.Loaded >= result.ListingIds.Count) return result;

        try
        {
            var more = await GetOffersAsync(search, new TradeSearchResult { Id = result.QueryId, Result = [.. result.ListingIds] }, result.Loaded, await market.GetRatesAsync(cancellationToken), cancellationToken);
            return result with
            {
                Offers = [.. result.Offers, .. more],
                Loaded = result.Loaded + PageSize,
            };
        }
        catch (SidekickException e)
        {
            // What is there already is still good.
            logger.LogWarning("[Shop] No more offers: {Message}", e.Message);
            return result with { Loaded = result.ListingIds.Count };
        }
    }

    /// <summary>
    /// Gets a link to the search on the trade site.
    /// </summary>
    /// <param name="search">What to look for.</param>
    public Uri GetUri(OfferSearch search)
    {
        var stats = GetStats(search);
        return tradeService.GetSearchUri(CreateQuery(search, stats, Math.Min(UsefulStats, stats.Count)), GameType.Poe2);
    }

    /// <summary>
    /// Gets a link to one item on the trade site, to buy it there.
    /// </summary>
    /// <param name="offer">The item.</param>
    /// <param name="status">Which sellers count.</param>
    public Uri? GetBuyUri(UpgradeOffer offer, string status) => SellerQuery.Create(offer.Result, offer.Item?.IsUnique == true, status) is { } query ? tradeService.GetSearchUri(query, GameType.Poe2) : null;

    private async Task<List<UpgradeOffer>> GetOffersAsync(OfferSearch search, TradeSearchResult result, int start, ShopRates rates, CancellationToken cancellationToken)
    {
        var ids = (result.Result ?? []).Skip(start).Take(PageSize).ToList();
        if (ids.Count == 0 || result.Id == null) return [];

        var wanted = search.Stats.Select(x => new WantedStat { Text = x }).ToList();
        return (await tradeService.GetResults(GameType.Poe2, result.Id, ids, cancellationToken)).Select(x =>
        {
            var text = TradeItemText.Create(x.Item, search.ItemClass ?? "Jewels");
            var item = items.Parse(text);
            var price = x.Listing.Price is { Currency: { } currency, Amount: var amount } ? (double?)rates.Convert(amount, currency, ShopRates.Exalted) : null;
            var score = item == null || wanted.Count == 0 ? 0 : 100d * items.FindStats(wanted, item).Count(y => y.IsMatch) / wanted.Count;
            return new UpgradeOffer(x, text, item, null, price, score);
        }).ToList();
    }

    private List<(string Text, List<string> Ids)> GetStats(OfferSearch search) => search.IsUnique()
        ? []
        : search.Stats.Select(x => (Text: x, Ids: TradeStatIds.Find(statParser, x))).Where(x => x.Ids.Count > 0).Take(MostStats).ToList();

    private static Query CreateQuery(OfferSearch search, List<(string Text, List<string> Ids)> stats, int least)
    {
        var query = new Query
        {
            Name = search.Name,
            Type = search.Type,
        };
        query.Status.Option = search.Status;
        if (search.IsUnique())
        {
            query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("unique");
        }
        else if (search.ItemClass != null && Categories.TryGetValue(search.ItemClass, out var category))
        {
            query.Filters.GetOrCreateTypeFilters().Filters.Category = new SearchFilterOption(category);
            query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("nonunique");
        }

        if (search.IsCorrupted is { } isCorrupted)
        {
            query.Filters.GetOrCreateMiscFilters().Filters.Corrupted = new SearchFilterOption(isCorrupted ? "true" : "false");
        }

        if (search.MaxPrice is { } price)
        {
            query.Filters.GetOrCreateTradeFilters().Filters.Price = new StatFilterValue { Max = price };
        }

        if (least > 0)
        {
            // How much a jewel has of a stat differs too much between stats to ask for a number, so having it is enough.
            query.Stats.Add(new StatFilterGroup
            {
                Type = StatType.Count,
                Value = new StatFilterValue { Min = least },
                Filters = stats.SelectMany(x => x.Ids).Select(x => new StatFilters { Id = x }).ToList(),
            });
        }

        return query;
    }
}
