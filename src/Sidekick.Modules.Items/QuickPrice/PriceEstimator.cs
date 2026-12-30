using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Filters;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Items;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Properties;
using Sidekick.Game.Parser.Properties.Definitions;
using Sidekick.Game.Parser.QuickPrice;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Finds out what an item is worth. The price check, the sell page and the deals all ask here, so they give the same answer.
/// </summary>
/// <param name="itemParser">Reads the items.</param>
/// <param name="propertyParser">Reads their numbers.</param>
/// <param name="statParser">Reads their stats.</param>
/// <param name="pseudoParser">Adds up their stats.</param>
/// <param name="tradeFilterParser">The filters every search has.</param>
/// <param name="selector">Turns the stats that make the price into a search.</param>
/// <param name="worth">Knows which stats make the price.</param>
/// <param name="tradeService">The trade site.</param>
/// <param name="market">The usual prices, and what the currencies are worth.</param>
/// <param name="logger">The logger.</param>
public sealed class PriceEstimator
(
    ItemParser itemParser,
    PropertyParser propertyParser,
    StatParser statParser,
    PseudoParser pseudoParser,
    TradeFilterParser tradeFilterParser,
    QuickPriceSelector selector,
    IItemWorth worth,
    IItemTradeService tradeService,
    MarketPrices market,
    ILogger<PriceEstimator> logger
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

    /// <summary>
    /// With this many, one more or less changes nothing.
    /// </summary>
    private const int ManyItems = 15;

    /// <summary>
    /// The trade site only allows a few searches in a short time.
    /// </summary>
    private const int MostSearches = 4;

    private const int PageSize = 10;

    /// <summary>
    /// When the prices are further apart than this, any of them could be right.
    /// </summary>
    private const decimal CloseTogether = 2;

    /// <summary>
    /// Up to this level, nobody looks for an item to keep it. So it only competes with others a character of its level can wear.
    /// </summary>
    private const int LastEarlyLevel = 40;

    /// <summary>
    /// A buyer also takes something for a few levels later.
    /// </summary>
    private const int LevelMargin = 2;

    /// <summary>
    /// Stats that don't make the price can only be looked for when there is nothing else.
    /// </summary>
    private const double SideStat = 0.3;

    /// <summary>
    /// Finds out what an item is worth.
    /// </summary>
    /// <param name="itemText">The item as the game copies it.</param>
    /// <param name="exceptListingId">The id of an offer that doesn't count, because it is the item itself.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>The estimate, or null when the item can't be read or has no price of its own.</returns>
    /// <exception cref="SidekickException">The trade site didn't answer. The message is for the player.</exception>
    public async Task<PriceEstimate?> EstimateAsync(string itemText, string? exceptListingId = null, CancellationToken cancellationToken = default)
    {
        if (Read(itemText) is not { } item) return null;

        var outlook = await LookAsync(item, cancellationToken: cancellationToken);
        if (outlook.Usual != null) return outlook.Usual;

        return outlook.CanSearch ? await SearchAsync(item, await GetFiltersAsync(item), exceptListingId, cancellationToken: cancellationToken) : null;
    }

    /// <summary>
    /// Reads an item.
    /// </summary>
    /// <param name="itemText">The item as the game copies it.</param>
    /// <returns>The item, or null when it can't be read.</returns>
    public Item? Read(string itemText)
    {
        try
        {
            return itemParser.ParseItem(itemText);
        }
        catch (Exception e) when (e is SidekickException or ArgumentException or InvalidOperationException)
        {
            logger.LogInformation("[Price] An item could not be read: {Message}", e.Message);
            return null;
        }
    }

    /// <summary>
    /// Gets everything an item can be searched by.
    /// </summary>
    /// <param name="item">The item.</param>
    public async Task<List<TradeFilter>> GetFiltersAsync(Item item) =>
    [
        .. await propertyParser.GetFilters(item),
        new SeparatorFilter(),
        .. await statParser.GetFilters(item),
        new SeparatorFilter(),
        .. await pseudoParser.GetFilters(item),
        new SeparatorFilter(),
        .. await tradeFilterParser.GetFilters(item),
    ];

    /// <summary>
    /// Says what is known about the price without a search.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">What it can be searched by, or null to get that here.</param>
    /// <param name="cancellationToken">Stops waiting for the usual prices.</param>
    public async Task<PriceOutlook> LookAsync(Item item, List<TradeFilter>? filters = null, CancellationToken cancellationToken = default)
    {
        var canSearch = item.Definition.SupportsTrade && !item.Properties.Unidentified;
        if (await FindUsualAsync(item, cancellationToken) is { } entry)
        {
            return new PriceOutlook
            {
                CanSearch = canSearch,
                Usual = new PriceEstimate
                {
                    Source = PriceSource.Usual,
                    Low = entry.Price,
                    High = entry.Price,
                    Total = entry.Listed ?? 0,
                    Confidence = entry.IsUncertain ? PriceConfidence.Guess : PriceConfidence.Sure,
                    Note = entry.IsUncertain ? "The usual price, but few are traded"
                        : item.Properties.Rarity == Rarity.Unique && item.Stats.Any(x => x.HasValues) ? "The usual price of this unique. Great rolls can be worth more"
                        : "The usual price right now",
                },
            };
        }

        if (item.Properties.Unidentified) return new PriceOutlook { Reason = "Identify it first, then I can tell" };
        if (!canSearch) return new PriceOutlook { Reason = "This can't be traded" };

        // Another site has a price for it, which is shown on its own.
        if (item.Definition is { NinjaStashItems.Count: > 0 } or { NinjaExchangeItems.Count: > 0 } or { ScoutItems.Count: > 0 }) return new PriceOutlook { CanSearch = true };
        if (!QuickPriceSelector.CanSelect(item)) return new PriceOutlook { CanSearch = true, Reason = item.Properties.Rarity == Rarity.Normal ? "A plain base. Only crafters buy those, and only the best ones" : null };
        if (item.Properties.Rarity == Rarity.Unique) return new PriceOutlook { CanSearch = true, IsWorthSearch = true };

        // The stats alone can't tell what somebody pays, so only clear junk isn't worth a search.
        var judgement = Judge(item);
        var isGood = judgement != null ? judgement.Grade > ItemGrade.Junk : await selector.JudgeAsync(item, filters ?? await GetFiltersAsync(item)) >= WorthOfSearch;
        return new PriceOutlook
        {
            CanSearch = true,
            Judgement = judgement,
            IsWorthSearch = isGood,
            Reason = judgement?.Reason ?? (isGood ? null : "Nothing on it that buyers look for"),
        };
    }

    /// <summary>
    /// Looks for items like it on the trade site, and asks for less step by step until there are enough.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">What it can be searched by. They are set to what was looked for at last.</param>
    /// <param name="exceptListingId">The id of an offer that doesn't count, because it is the item itself.</param>
    /// <param name="onStep">Called before each search with what it looks for.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <exception cref="SidekickException">The trade site didn't answer. The message is for the player.</exception>
    public async Task<PriceEstimate> SearchAsync(Item item, List<TradeFilter> filters, string? exceptListingId = null, Action<IReadOnlyList<string>>? onStep = null, CancellationToken cancellationToken = default)
    {
        UseInstantOffers(filters);
        var judgement = Judge(item);
        var selection = await selector.SelectAsync(item, filters, CreateJudge(judgement));
        var wearLevel = LimitLevel(item, filters, judgement);
        PriceEstimate? strict = null;
        for (var searches = 1;; searches++)
        {
            var lookedFor = selection?.Picks.Select(x => Describe(x.Filter)).ToList() ?? [];
            if (wearLevel != null) lookedFor.Add($"for level {wearLevel} or less");
            onStep?.Invoke(lookedFor);
            var found = await tradeService.Search(item, filters);
            cancellationToken.ThrowIfCancellationRequested();
            var ids = (found.Result ?? []).Where(x => x != exceptListingId).Take(PageSize).ToList();
            var offers = ids.Count == 0 || found.Id == null ? [] : await tradeService.GetResults(item.Game, found.Id, ids, cancellationToken);
            var estimate = Summarize(offers, Math.Max(0, found.Total - (exceptListingId != null && found.Result?.Contains(exceptListingId) == true ? 1 : 0)), await GetRatesAsync(cancellationToken)) with
            {
                Search = found,
                LookedFor = lookedFor,
                Searches = searches,
                IsLoose = selection?.IsLoose == true,
            };
            if (estimate.Total >= EnoughItems || searches >= MostSearches || selection?.Loosen() != true) return Finish(estimate, strict);

            // The few that are as good say what is the most one can ask for.
            if (estimate.Low != null) strict ??= estimate;
        }
    }

    /// <summary>
    /// Says what the prices of some offers mean.
    /// </summary>
    /// <param name="offers">The cheapest offers.</param>
    /// <param name="total">How many there are.</param>
    /// <param name="rates">What the currencies are worth.</param>
    public static PriceEstimate Summarize(IReadOnlyList<TradeResult> offers, int total, ShopRates rates)
    {
        // Somebody with ten of them would count ten times.
        var prices = offers
            .Where(x => x.Listing.Price is { Amount: > 0 })
            .Select(x => (Offer: x, Price: rates.Convert(x.Listing.Price.Amount, x.Listing.Price.Currency, ShopRates.Exalted)))
            .Where(x => x.Price != null)
            .OrderBy(x => x.Price)
            .DistinctBy(x => x.Offer.Listing.Account.Name ?? x.Offer.Id)
            .ToList();
        var result = new PriceEstimate
        {
            Total = total,
            Offers = offers,
            Note = total == 0 ? "Nothing like it is on sale right now" : "The prices of the others can't be compared right now",
        };
        if (PriceSpread.Read(prices.Select(x => x.Price!.Value).ToList()) is not var (low, high, ignored)) return result;

        return result with
        {
            Low = low,
            High = high,
            Ignored = prices.Take(ignored).Select(x => x.Offer.Id).ToHashSet(),
            Confidence = total < EnoughItems ? PriceConfidence.Guess : total >= ManyItems && high <= low * CloseTogether ? PriceConfidence.Sure : PriceConfidence.Fair,
            Note = total < EnoughItems ? $"Only {total} on sale" : $"{total} like it on sale",
        };
    }

    /// <summary>
    /// Compares the items that are a bit worse with those that are as good but too few to count on.
    /// </summary>
    private static PriceEstimate Finish(PriceEstimate last, PriceEstimate? strict)
    {
        if (!last.IsLoose || last.Low is not { } low || last.High is not { } high) return last.Low == null && strict != null ? strict : last;

        // It is better than those that were found, so it is worth at least as much. As good ones cost more, but nobody bought them yet.
        const decimal MostAbove = 3;
        if (strict?.Low is { } asked && asked > high) high = Math.Min(asked, high * MostAbove);
        return last with
        {
            Low = low,
            High = high,
            Confidence = last.Total >= EnoughItems && strict != null ? PriceConfidence.Fair : PriceConfidence.Guess,
            Note = last.Total < EnoughItems ? $"Only {last.Total} on sale, and none is as good" : strict != null ? $"Only {strict.Total} as good on sale, so it's between those and worse ones" : "Yours is better than all of these, so it can be worth more",
        };
    }

    /// <summary>
    /// Offers that can be bought at once have a real price. Everything else can be there only to look cheap.
    /// </summary>
    private static void UseInstantOffers(List<TradeFilter> filters)
    {
        foreach (var filter in filters.OfType<ExpandableFilter>().SelectMany(x => x.Filters).Concat(filters).OfType<PlayerStatusFilter>())
        {
            if (filter.Options.Any(x => x.Value == PlayerStatusFilterFactory.Securable)) filter.Value = PlayerStatusFilterFactory.Securable;
        }
    }

    /// <summary>
    /// Leaves out what the buyers of a low level item can't wear yet. Items with the same stats that need level 70 cost nothing, and those for level 14 can
    /// be worth a lot.
    /// </summary>
    /// <returns>The highest level others may need, or null when that doesn't matter.</returns>
    private static int? LimitLevel(Item item, List<TradeFilter> filters, ItemJudgement? judgement)
    {
        if (item.Game != GameType.Poe2 || item.Properties.Rarity is not (Rarity.Rare or Rarity.Magic)) return null;
        if (judgement?.WearLevel == null && item.Properties.RequiresLevel is < 1 or > LastEarlyLevel) return null;
        if (judgement is { Grade: >= ItemGrade.Good, WearLevel: null }) return null;

        var filter = filters.OfType<ExpandableFilter>().SelectMany(x => x.Filters).Concat(filters).OfType<RequiresLevelFilter>().FirstOrDefault();
        if (filter == null) return null;

        (filter.Checked, filter.Min, filter.Max) = (true, null, item.Properties.RequiresLevel + LevelMargin);
        return filter.Max;
    }

    private ItemJudgement? Judge(Item item)
    {
        if (item.Game != GameType.Poe2 || item.Properties.Rarity is not (Rarity.Rare or Rarity.Magic)) return null;

        try
        {
            return worth.Judge(item.Text.Text);
        }
        catch (Exception e)
        {
            // Without it, the price is only a bit less exact.
            logger.LogWarning(e, "[Price] An item could not be judged.");
            return null;
        }
    }

    private static Func<string, double?>? CreateJudge(ItemJudgement? judgement)
    {
        if (judgement == null || !judgement.Stats.Any(x => x.IsKey)) return null;

        var known = judgement.Stats.GroupBy(x => StatLine.GetPlain(x.Text)).ToDictionary(x => x.Key, x => x.Max(y => y.IsKey ? Math.Max(y.Worth, 0.5) : Math.Min(y.Worth, SideStat)));
        return text => text.Split('\n').Select(x => known.TryGetValue(StatLine.GetPlain(x), out var value) ? value : (double?)null).Max();
    }

    private static string Describe(TradeFilter filter) => filter switch
    {
        DoublePropertyFilter property => $"{property.Text} {property.Min:0}+",
        IntPropertyFilter property => $"{property.Text} {property.Min}+",
        StatFilter { Min: { } minimum } stat => $"{StatName.Get(StatLine.GetPlain(stat.Text))} {minimum:0.##}+",
        PseudoFilter { Min: { } minimum } stat => $"{StatName.Get(StatLine.GetPlain(stat.Text))} {minimum:0.##}+",
        _ => filter.Text,
    };

    private async Task<ShopRates> GetRatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await market.GetRatesAsync(cancellationToken);
        }
        catch (Exception e) when (e is SidekickException or HttpRequestException)
        {
            logger.LogWarning(e, "[Price] The rates of the currencies are not known.");
            return ShopRates.Unknown;
        }
    }

    private async Task<MarketEntry?> FindUsualAsync(Item item, CancellationToken cancellationToken)
    {
        // The name of a rare is only a name, and a white base has no usual price.
        if (item.Game != GameType.Poe2) return null;
        if (item.Properties.Rarity is Rarity.Rare or Rarity.Magic or Rarity.Normal && item.InvariantDefinition is not { NinjaExchangeItems.Count: > 0 }) return null;

        var names = new[] { item.InvariantTradeItem?.Name, item.InvariantDefinition?.NinjaExchangeItems?.FirstOrDefault()?.Name, item.InvariantDefinition?.Name }
            .OfType<string>()
            .Where(x => x.Length > 0)
            .Distinct()
            .ToList();
        try
        {
            var prices = await market.FindAsync(names, cancellationToken);
            return names.Select(x => prices.GetValueOrDefault(x)).FirstOrDefault(x => x?.Price != null);
        }
        catch (Exception e) when (e is SidekickException or HttpRequestException)
        {
            logger.LogWarning(e, "[Price] The usual prices could not be loaded.");
            return null;
        }
    }
}
