using System.Globalization;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Round;
using Sidekick.Modules.Items.Shop.Set;
using Sidekick.Modules.Items.Upgrades;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Looks for items that are on sale for much less than others like them. It only works when the player starts it, ends by itself after a round, and leaves
/// everything that has to do with buying to the player.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="statParser">Knows the ids of stats.</param>
/// <param name="gameData">Knows what items can have.</param>
/// <param name="items">Reads items.</param>
/// <param name="worth">Knows what buyers want.</param>
/// <param name="finder">Looks at an item again.</param>
/// <param name="market">The usual prices of uniques and currencies.</param>
/// <param name="runner">Goes through a round within the limits of the trade site.</param>
/// <param name="store">Keeps the deals after a restart.</param>
/// <param name="logger">The logger.</param>
public sealed class DealFinder
(
    IItemTradeService tradeService,
    StatParser statParser,
    IBuildGameData gameData,
    IItemAdvisor items,
    ItemWorth worth,
    UpgradeFinder finder,
    MarketPrices market,
    ShopRunner runner,
    DealStore store,
    ILogger<DealFinder> logger
)
{
    /// <summary>
    /// How many searches a round has room for. With their comparisons, that is about what the trade site allows in five minutes without signing in.
    /// </summary>
    private const int RoundSize = 10;

    /// <summary>
    /// About how many requests one of them needs.
    /// </summary>
    private const int Requests = 3;

    /// <summary>
    /// The least a deal has to bring in Exalted Orbs, and compared to its price. Everything below isn't worth the clicks and the gold.
    /// </summary>
    private const decimal LeastProfit = 5;

    private const decimal LeastFactor = 1.7m;

    /// <summary>
    /// The same against what the first search shows. It only decides what gets compared for real, so it can be wrong.
    /// </summary>
    private const decimal LooseFactor = 1.4m;

    /// <summary>
    /// How many items of one search are compared.
    /// </summary>
    private const int MostComparisons = 2;

    /// <summary>
    /// With fewer items a search says little, and with more the cheap ones have only a bit of everything.
    /// </summary>
    private const int FewItems = 8;

    private const int ManyItems = 250;

    /// <summary>
    /// The least score for the buyer an item was looked for.
    /// </summary>
    private const double LeastScore = 30;

    private const int MostDeals = 60;

    private const int MostHidden = 500;

    /// <summary>
    /// After this time, nothing says that a deal is still there.
    /// </summary>
    private static readonly TimeSpan DealAge = TimeSpan.FromDays(2);

    /// <summary>
    /// A deal that was seen this short ago doesn't have to be looked at again to buy it.
    /// </summary>
    private static readonly TimeSpan FreshAge = TimeSpan.FromMinutes(1);

    /// <summary>
    /// New offers were seen by nobody yet. Old ones were seen by everybody, and nobody took them.
    /// </summary>
    private static readonly TimeSpan NewAge = TimeSpan.FromHours(12);

    /// <summary>
    /// Goods sell at once, so how long others wait says nothing about them. This is neither new nor old.
    /// </summary>
    private static readonly TimeSpan UsualGoodsAge = TimeSpan.FromDays(1);

    private static readonly TimeSpan OldAge = TimeSpan.FromDays(3);

    private readonly Lock gate = new();

    private readonly DealQuery queries = new(statParser, gameData, worth);

    /// <summary>
    /// Raised when anything changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when there are new deals.
    /// </summary>
    public event Action<IReadOnlyList<Deal>>? Found;

    /// <summary>
    /// Gets what goes through the round.
    /// </summary>
    public ShopRunner Runner => runner;

    /// <summary>
    /// Gets a value indicating whether it is looking.
    /// </summary>
    public bool IsBusy { get; private set; }

    /// <summary>
    /// Gets how the last round went, or null before the first one.
    /// </summary>
    public DealRound? LastRound { get; private set; }

    /// <summary>
    /// Gets what was found and isn't too old, the best first.
    /// </summary>
    public IReadOnlyList<Deal> Deals => store.Current.Deals.Where(x => DateTimeOffset.Now - x.Item.SeenAt < DealAge).OrderBy(x => x.IsGone).ThenBy(x => x.Profit <= 0).ThenByDescending(x => x.Chance).ThenByDescending(x => x.Profit).ToList();

    /// <summary>
    /// Whether a kind of items is looked for.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public bool IsWanted(DealKind kind) => !store.Current.Skipped.Contains(kind);

    /// <summary>
    /// Leaves a kind out, or takes it in again.
    /// </summary>
    /// <param name="kind">The kind.</param>
    public void Toggle(DealKind kind) => Update(x => x with { Skipped = IsWanted(kind) ? [.. x.Skipped, kind] : x.Skipped.Where(y => y != kind).ToList() });

    /// <summary>
    /// Looks through the next few kinds of items. Does nothing while it is still looking.
    /// </summary>
    /// <param name="budget">The money of the player in Exalted Orbs.</param>
    public async Task RunAsync(decimal budget)
    {
        if (IsBusy) return;

        IsBusy = true;
        LastRound = null;
        runner.Changed += Raise;
        var round = new DealRound(0, 0, 0, null);
        try
        {
            var hunts = DealHunts.Rares.Where(x => IsWanted(x.Kind)).ToList();
            if (IsWanted(DealKind.Uniques)) hunts.AddRange(DealHunts.GetUniques(await GetPricesAsync(DealHunts.UniqueCategories), budget));
            if (IsWanted(DealKind.Goods)) hunts.AddRange(DealHunts.GetGoods(await GetPricesAsync(DealHunts.GoodsCategories), budget));

            await runner.RunAsync(DealHunts.Choose(hunts, store.Current.LookedAt, RoundSize), x => x.Title, async (hunt, token) =>
            {
                var (found, searches, problem) = await Task.Run(() => FindAsync(hunt, budget, token), token);
                round = new DealRound(round.Kinds + 1, round.Searches + searches, round.Found + Keep(hunt, found), problem ?? round.Problem);
            }, requests: Requests);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Deals] The round could not be finished.");
        }
        finally
        {
            runner.Changed -= Raise;
            LastRound = round;
            IsBusy = false;
            Raise();
        }

        void Raise() => Changed?.Invoke();
    }

    /// <summary>
    /// Looks whether a deal is still there for the same price.
    /// </summary>
    /// <param name="deal">The deal.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>The deal as it is now, or null when it can't be bought any more.</returns>
    public async Task<Deal?> LookAgainAsync(Deal deal, CancellationToken cancellationToken = default)
    {
        if (deal.IsGone || deal.Item.ToItem().Offer is not { } offer) return null;
        if (DateTimeOffset.Now - deal.Item.SeenAt < FreshAge) return deal;

        var now = await finder.LookAgainAsync(offer, cancellationToken);
        var next = now == null
            ? deal with { IsGone = true }
            : deal with { Item = SetFileItem.From(new SetItem(deal.Id, deal.Item.Text, deal.Item.Item, now.Price ?? deal.Price, deal.Item.Score, now) { SeenAt = DateTimeOffset.Now }) };
        Update(x => x with { Deals = x.Deals.Select(y => y.Id == deal.Id ? next : y).ToList() });
        return next.IsGone ? null : next;
    }

    /// <summary>
    /// Never shows an item again.
    /// </summary>
    /// <param name="deal">The deal.</param>
    public void Hide(Deal deal) => Update(x => x with { Deals = x.Deals.Where(y => y.Id != deal.Id).ToList(), Hidden = [deal.Id, .. x.Hidden.Take(MostHidden - 1)] });

    /// <summary>
    /// Looks for one kind of item, and compares those that seem cheap with others like them.
    /// </summary>
    /// <param name="hunt">What to look for.</param>
    /// <param name="budget">The most an item may cost in Exalted Orbs.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>The deals, how many searches it took, and what went wrong, or null.</returns>
    internal async Task<(IReadOnlyList<Deal> Deals, int Searches, string? Problem)> FindAsync(DealHunt hunt, decimal budget, CancellationToken cancellationToken)
    {
        var comparer = new DealComparer(tradeService, queries);
        var searches = 0;
        var deals = new List<Deal>();
        try
        {
            var rates = await market.GetRatesAsync(cancellationToken);
            if (hunt.Unique != null)
            {
                searches++;
                var known = hunt.Kind == DealKind.Goods ? await FindGoodsAsync(hunt, budget, rates, cancellationToken) : await FindUniqueAsync(hunt, budget, rates, cancellationToken);
                return (known == null ? [] : [known], searches, null);
            }

            var (found, count) = await SearchAsync(hunt, cancellationToken);
            searches += count;
            if (found?.Id == null || found.Result is not { Count: > 0 } ids) return (deals, searches, null);

            var results = await tradeService.GetResults(GameType.Poe2, found.Id, ids.Take(DealComparer.PageSize).ToList(), cancellationToken);
            foreach (var (result, reading, item, price) in GetCheap(hunt, results, found.Total, budget, rates))
            {
                if (await comparer.CompareAsync(reading, result, rates, cancellationToken) is not { } comparison) continue;

                logger.LogInformation("[Deals] {Name} for {Price:0} ex, others from {Worth:0} ex ({Total}).", item.Name, price, comparison.Worth, comparison.Total);
                if (Create(hunt, result, item, price, comparison, reading.Score) is { } deal) deals.Add(deal);
            }

            return (deals, searches + comparer.Searches, null);
        }
        catch (SidekickException e)
        {
            return (deals, searches + comparer.Searches, string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x))));
        }
    }

    /// <summary>
    /// Asks for as much as leaves a few to compare. What fits best is remembered for the next time.
    /// </summary>
    private async Task<(TradeSearchResult? Found, int Searches)> SearchAsync(DealHunt hunt, CancellationToken cancellationToken)
    {
        var strictness = store.Current.Strictness.TryGetValue(hunt.Id, out var last) ? last : DealQuery.Usual;
        if (queries.CreateHunt(hunt, strictness) is not { } query) return (null, 0);

        var found = await tradeService.Search(query, GameType.Poe2, cancellationToken: cancellationToken);
        var next = found.Total < FewItems ? strictness - 1 : found.Total > ManyItems ? strictness + 1 : strictness;
        if (next is < 0 or > DealQuery.Strictest || next == strictness) return (found, 1);

        Update(x => x with { Strictness = new Dictionary<string, int>(x.Strictness) { [hunt.Id] = next } });
        var other = await tradeService.Search(queries.CreateHunt(hunt, next)!, GameType.Poe2, cancellationToken: cancellationToken);

        // Few good items are more useful than none.
        return (other.Total >= FewItems || other.Total > found.Total ? other : found, 2);
    }

    /// <summary>
    /// Picks the items that cost much less than those that are as good, as far as the first page of a search can tell.
    /// </summary>
    private List<(TradeResult Result, WorthReading Reading, CopiedItem Item, decimal Price)> GetCheap(DealHunt hunt, IReadOnlyList<TradeResult> results, int total, decimal budget, ShopRates rates)
    {
        var known = store.Current.Hidden.Concat(store.Current.Deals.Select(x => x.Id)).ToHashSet();
        var all = results
            .Select(x => (Result: x, Item: items.Parse(TradeItemText.Create(x.Item, hunt.ItemClass)), Price: GetPrice(x, rates)))
            .Where(x => x is { Item: not null, Price: not null })
            .Select(x => (x.Result, Reading: worth.Read(WorthItem.Read(x.Item!), hunt.Use!), Item: x.Item!, Price: x.Price!.Value))
            .ToList();
        if (all.Count == 0) return [];

        // Everything that wasn't loaded costs at least as much as the last one.
        var dearest = all.Max(x => x.Price);
        return all
            .Where(x => x.Price <= budget && !known.Contains(x.Result.Id) && x.Reading.Score >= LeastScore && x.Result.Item is { Corrupted: false, Mirrored: false })
            .Select(x => (Candidate: x, Usual: all.Where(y => y.Result.Id != x.Result.Id && y.Reading.Score >= x.Reading.Score * 0.95).Select(y => y.Price).Append(total > results.Count ? dearest : 0).Where(y => y > 0).Order().Skip(1).FirstOrDefault(dearest)))
            .Where(x => x.Usual >= x.Candidate.Price * LooseFactor)
            .OrderByDescending(x => x.Usual / x.Candidate.Price * (decimal)x.Candidate.Reading.Score)
            .Take(MostComparisons)
            .Select(x => x.Candidate)
            .ToList();
    }

    private async Task<Deal?> FindUniqueAsync(DealHunt hunt, decimal budget, ShopRates rates, CancellationToken cancellationToken)
    {
        var entry = hunt.Unique!;
        var found = await tradeService.Search(DealQuery.CreateUnique(entry.Name, gameData.FindUnique(entry.Name)?.BaseType ?? entry.BaseType), GameType.Poe2, cancellationToken: cancellationToken);
        if (found.Id == null || found.Result is not { Count: > 0 } ids) return null;

        var known = store.Current.Hidden.Concat(store.Current.Deals.Select(x => x.Id)).ToHashSet();
        var results = await tradeService.GetResults(GameType.Poe2, found.Id, ids.Take(DealComparer.PageSize).ToList(), cancellationToken);
        var cheapest = results.Where(x => x.Item is { Corrupted: false, Mirrored: false, Identified: true } && GetPrice(x, rates) != null).MinBy(x => GetPrice(x, rates));
        if (cheapest == null || known.Contains(cheapest.Id) || GetPrice(cheapest, rates) is not { } price || price > budget) return null;

        var itemClass = gameData.FindUnique(entry.Name)?.ItemClass ?? gameData.FindBase(entry.BaseType)?.ItemClass ?? "Jewels";
        if (items.Parse(TradeItemText.Create(cheapest.Item, itemClass)) is not { } item) return null;
        if (DealComparison.Create(results.Where(x => x.Id != cheapest.Id && x.Listing.Account.Name != cheapest.Listing.Account.Name), found.Total - 1, rates) is not { } comparison) return null;

        // Both have to say so. The usual price can be old, and the others can hope for too much.
        return Create(hunt, cheapest, item, price, comparison with { Worth = Math.Min(comparison.Worth, entry.Price!.Value) }, null);
    }

    /// <summary>
    /// Creates the deal when it is one.
    /// </summary>
    private Deal? Create(DealHunt hunt, TradeResult result, CopiedItem item, decimal price, DealComparison comparison, double? score)
    {
        if (comparison.Worth < price * LeastFactor || comparison.Worth - price < LeastProfit) return null;

        var age = DateTimeOffset.Now - result.Listing.Indexed;
        var points = (comparison.Total >= 8 ? 1 : 0) + (comparison.Worth >= price * 3 ? 1 : 0) + (age < NewAge ? 1 : age > OldAge ? -1 : 0) + (score is null or >= ItemWorth.GoodScore ? 1 : 0) + (hunt.Kind switch { DealKind.Uniques => -1, DealKind.Goods => 1, _ => 0 });
        var chance = points >= 3 ? DealChance.Good : points >= 1 ? DealChance.Fair : DealChance.Risky;
        var text = TradeItemText.Create(result.Item, item.ItemClass);
        var offer = new UpgradeOffer(result, text, item, null, (double)price, score ?? 0);
        return new Deal(hunt.Kind, SetFileItem.From(new SetItem(result.Id, text, item, (double)price, score ?? 0, offer)), (double)comparison.Worth, comparison.Total, chance, GetReason(), result.Listing.Indexed, DateTimeOffset.Now)
        {
            UsualAge = comparison.UsualAge,
        };

        string GetReason() => hunt.Kind == DealKind.Goods
            ? string.Create(CultureInfo.InvariantCulture, $"Sells for about {ShopRates.Format(hunt.Unique!.Price!.Value)} ex each at the currency exchange, right away")
            : hunt.Unique != null
            ? string.Create(CultureInfo.InvariantCulture, $"Usually about {ShopRates.Format(hunt.Unique.Price!.Value)} ex. Look at its rolls, low ones sell for less")
            : worth.Judge(text)?.Reason ?? $"Wanted by {hunt.Use!.Buyers}";
    }

    /// <summary>
    /// Everybody can sell these at the currency exchange in the game for the usual price, so there is nothing to compare.
    /// </summary>
    private async Task<Deal?> FindGoodsAsync(DealHunt hunt, decimal budget, ShopRates rates, CancellationToken cancellationToken)
    {
        var entry = hunt.Unique!;
        var found = await tradeService.Search(DealQuery.CreateGoods(entry.Name), GameType.Poe2, cancellationToken: cancellationToken);
        if (found.Id == null || found.Result is not { Count: > 0 } ids) return null;

        var known = store.Current.Hidden.Concat(store.Current.Deals.Select(x => x.Id)).ToHashSet();
        var results = await tradeService.GetResults(GameType.Poe2, found.Id, ids.Take(DealComparer.PageSize).ToList(), cancellationToken);
        var best = results
            .Where(x => !known.Contains(x.Id) && x.Item is { Corrupted: false })
            .Select(x => (Result: x, Price: GetPrice(x, rates), Count: Math.Max(1, x.Item.StackSize ?? 1)))
            .Where(x => x.Price is { } price && price <= budget)
            .OrderBy(x => x.Price / x.Count)
            .FirstOrDefault();
        if (best.Result == null || items.Parse(TradeItemText.Create(best.Result.Item, entry.Category.Label)) is not { } item) return null;

        return Create(hunt, best.Result, item, best.Price!.Value, new DealComparison(entry.Price!.Value * best.Count, found.Total, UsualGoodsAge), null);
    }

    private async Task<IReadOnlyList<MarketEntry>> GetPricesAsync(IEnumerable<MarketCategory> categories)
    {
        var entries = new List<MarketEntry>();
        foreach (var category in categories)
        {
            try
            {
                entries.AddRange(await market.GetAsync(category));
            }
            catch (Exception e) when (e is SidekickException or HttpRequestException or OperationCanceledException)
            {
                logger.LogWarning(e, "[Deals] No usual prices for {Category}.", category.Label);
            }
        }

        return entries;
    }

    private static decimal? GetPrice(TradeResult result, ShopRates rates) => result.Listing.Price is { Amount: > 0 } price ? rates.Convert(price.Amount, price.Currency, ShopRates.Exalted) : null;

    /// <summary>
    /// Keeps what was found, and tells the player once for all of it.
    /// </summary>
    private int Keep(DealHunt hunt, IReadOnlyList<Deal> found)
    {
        var isNew = found.Where(x => store.Current.Deals.All(y => y.Id != x.Id)).ToList();
        Update(x => x with
        {
            LookedAt = new Dictionary<string, DateTimeOffset>(x.LookedAt) { [hunt.Id] = DateTimeOffset.Now },
            Deals = [.. isNew, .. x.Deals.Where(y => DateTimeOffset.Now - y.Item.SeenAt < DealAge).Take(MostDeals - isNew.Count)],
        });
        if (isNew.Count > 0) Found?.Invoke(isNew);
        return isNew.Count;
    }

    private void Update(Func<DealFile, DealFile> change)
    {
        lock (gate)
        {
            store.Save(change(store.Current));
        }

        Changed?.Invoke();
    }
}
