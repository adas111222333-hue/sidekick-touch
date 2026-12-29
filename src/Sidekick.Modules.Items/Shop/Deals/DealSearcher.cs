using System.Globalization;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Set;
using Sidekick.Modules.Items.Upgrades;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Goes through offers on the trade site and compares those that seem cheap with others like them.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="queries">Writes the searches.</param>
/// <param name="gameData">Knows the uniques.</param>
/// <param name="items">Reads items.</param>
/// <param name="worth">Knows what buyers want.</param>
/// <param name="clock">The clock.</param>
/// <param name="logger">The logger.</param>
internal sealed class DealSearcher(IItemTradeService tradeService, DealQuery queries, IBuildGameData gameData, IItemAdvisor items, ItemWorth worth, TimeProvider clock, ILogger logger)
{
    /// <summary>
    /// How many items of one search are compared.
    /// </summary>
    private const int MostComparisons = 2;

    private const int MostNewComparisons = 4;

    /// <summary>
    /// How many pages of ten are loaded. The trade site allows many more of them than searches.
    /// </summary>
    private const int StockPages = 2;

    private const int NewPages = 6;

    private const int ComparisonPages = 2;

    /// <summary>
    /// With fewer items a search says little, and with more the cheap ones have only a bit of everything.
    /// </summary>
    private const int FewItems = 8;

    private const int ManyItems = 250;

    /// <summary>
    /// The trade site doesn't tell about more items than this at once.
    /// </summary>
    private const int MostIds = 100;

    /// <summary>
    /// With fewer new offers than this, the next search asks for a bit less.
    /// </summary>
    private const int FewNew = 40;

    /// <summary>
    /// The least score for the buyer an item was looked for.
    /// </summary>
    private const double LeastScore = 30;

    /// <summary>
    /// The first time, these new offers are looked at.
    /// </summary>
    private static readonly TimeSpan FirstNewAge = TimeSpan.FromHours(3);

    /// <summary>
    /// How many times its price an item has to be worth so that being wrong a bit doesn't matter. On a made-up market, 1 in 20 of these lost money, and 1 in 5
    /// of those below the second one.
    /// </summary>
    private const decimal SureFactor = 3.5m;

    private const decimal UsualFactor = 2.2m;

    /// <summary>
    /// Offers this old were seen by everybody, and nobody took them.
    /// </summary>
    private static readonly TimeSpan OldAge = TimeSpan.FromDays(3);

    /// <summary>
    /// Goods sell at once, so how long others wait says nothing about them. This is neither new nor old.
    /// </summary>
    private static readonly TimeSpan UsualGoodsAge = TimeSpan.FromDays(1);

    /// <summary>
    /// An offer that is still new after this time got another price.
    /// </summary>
    private static readonly TimeSpan SeenAge = TimeSpan.FromHours(1);

    private static readonly Dictionary<string, string> Newest = new() { ["indexed"] = "desc" };

    private readonly DealPool pool = new(worth);

    /// <summary>
    /// The new offers that were loaded already, and when.
    /// </summary>
    private readonly Dictionary<string, DateTimeOffset> seen = [];


    /// <summary>
    /// The items that were compared already, with their price then. Looking again would say the same.
    /// </summary>
    private readonly HashSet<(string Id, decimal Price)> compared = [];

    private bool canSort = true;

    /// <summary>
    /// Looks once.
    /// </summary>
    /// <param name="hunt">What to look for.</param>
    /// <param name="mark">What is known about it.</param>
    /// <param name="goal">What the player has and wants.</param>
    /// <param name="known">The offers the player knows already.</param>
    /// <param name="prices">What things cost. It learns from everything it sees.</param>
    /// <param name="uniques">The usual prices of uniques by their name.</param>
    /// <param name="rates">What the currencies are worth.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task<DealCatch> LookAsync(DealHunt hunt, DealMark mark, DealGoal goal, IReadOnlySet<string> known, DealPrices prices, IReadOnlyDictionary<string, MarketEntry> uniques, ShopRates rates, CancellationToken cancellationToken)
    {
        var look = new Look(goal, known, prices, rates, cancellationToken) { Mark = mark };
        string? problem = null;
        try
        {
            if (hunt.Category != null) await LookForNewUniquesAsync(hunt, look, uniques);
            else if (hunt.Kind == DealKind.Goods) await LookForGoodsAsync(hunt, look);
            else if (hunt.Unique != null) await LookForUniqueAsync(hunt, look);
            else if (hunt.IsNew) await LookForNewAsync(hunt, look);
            else await LookForAllAsync(hunt, look);
        }
        catch (SidekickException e)
        {
            problem = string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x)));
        }

        // Also after a problem, or the same search would fail again and again.
        return new DealCatch(look.Deals, look.Mark with { LookedAt = clock.GetUtcNow() }, look.Seen, look.Searches, problem);
    }

    private static decimal? GetPrice(TradeResult result, ShopRates rates) => result.Listing.Price is { Amount: > 0 } price ? rates.Convert(price.Amount, price.Currency, ShopRates.Exalted) : null;

    /// <summary>
    /// Goes through everything on sale, the cheapest first.
    /// </summary>
    private async Task LookForAllAsync(DealHunt hunt, Look look)
    {
        var (found, results) = await SearchAllAsync(hunt, look);
        if (found == null) return;

        // Everything that wasn't loaded costs at least as much as the last one.
        var all = results.Select(x => Read(hunt, x, look)).OfType<Candidate>().ToList();
        if (all.Count == 0) return;

        pool.Add(hunt.ItemClass, all.Select(x => (x.Result.Id, x.Reading.Item, x.Price)));
        look.Prices.Add(hunt.Id, all.Select(x => new DealPoint(x.Reading.Score, (double)x.Price, false)));
        var dearest = all.Max(x => x.Price);
        var cheap = all
            .Where(x => MayCompare(x, look))
            .Select(x => (Item: x, Guess: Math.Max(GetUsual(x), Guess(x, look))));
        await CompareAsync(cheap, MostComparisons, look);

        decimal GetUsual(Candidate x) => all.Where(y => y.Result.Id != x.Result.Id && y.Reading.Score >= x.Reading.Score * 0.95).Select(y => y.Price).Append(found.Total > results.Count ? dearest : 0).Where(y => y > 0).Order().Skip(1).FirstOrDefault(dearest);
    }

    /// <summary>
    /// Asks for as much as leaves a few to compare, and nothing that is too cheap to earn enough with it. What fits best is remembered for the next time.
    /// </summary>
    private async Task<(TradeSearchResult? Found, IReadOnlyList<TradeResult> Results)> SearchAllAsync(DealHunt hunt, Look look)
    {
        var strictness = look.Mark.Strictness;
        if (queries.CreateHunt(hunt, strictness) is not { } query) return (null, []);

        var found = await SearchAsync(query, look);
        var results = found.Total < FewItems || found.Total > ManyItems ? [] : await LoadAsync(found, found.Result ?? [], StockPages, look);
        var next = found.Total < FewItems ? strictness - 1 : found.Total > ManyItems || IsTooCheap() ? strictness + 1 : strictness;
        if (next is >= 0 and <= DealQuery.Strictest && next != strictness)
        {
            look.Mark = look.Mark with { Strictness = next };
            var other = await SearchAsync(queries.CreateHunt(hunt, next)!, look);

            // Few good items are more useful than none.
            if (other.Total >= FewItems || other.Total > found.Total) (found, results) = (other, []);
        }

        return (found, results.Count > 0 ? results : await LoadAsync(found, found.Result ?? [], StockPages, look));

        bool IsTooCheap() => results.Select(x => GetPrice(x, look.Rates)).OfType<decimal>().Order().Skip(results.Count / 2).FirstOrDefault(decimal.MaxValue) < look.Goal.Least;
    }

    /// <summary>
    /// Goes through the new offers. There are no others to compare with on the same page, so what was learned before says which could be cheap.
    /// </summary>
    private async Task LookForNewAsync(DealHunt hunt, Look look)
    {
        var age = GetNewAge(look.Mark);
        var (results, total, unseen) = await LoadNewAsync(queries.CreateNew(hunt.ItemClass, look.Mark.Strictness, look.Goal, age), look);
        Adapt(total, unseen, look);
        var before = look.Deals.Count;
        pool.Add(hunt.ItemClass, results.Select(x => (x.Id, Item: items.Parse(TradeItemText.Create(x.Item, hunt.ItemClass)), Price: GetPrice(x, look.Rates))).Where(x => x is { Item: not null, Price: not null }).Select(x => (x.Id, WorthItem.Read(x.Item!), x.Price!.Value)));
        var cheap = results
            .Select(x => ReadBest(hunt.ItemClass, x, look))
            .OfType<(Candidate Item, decimal Guess)>()
            .Where(x => MayCompare(x.Item, look));
        await CompareAsync(cheap, MostNewComparisons, look);
        Learn(look, age, before);
    }

    /// <summary>
    /// Loads the newest offers that weren't loaded yet.
    /// </summary>
    private async Task<(IReadOnlyList<TradeResult> Results, int Total, int Unseen)> LoadNewAsync(Query query, Look look)
    {
        var found = await SearchNewestAsync(query, look);
        var now = clock.GetUtcNow();
        foreach (var (id, _) in seen.Where(x => now - x.Value > SeenAge).ToList()) seen.Remove(id);

        var ids = (found.Result ?? []).Where(x => !seen.ContainsKey(x)).ToList();
        var results = await LoadAsync(found, ids, NewPages, look);
        foreach (var result in results) seen[result.Id] = now;
        return (results, found.Total, ids.Count);
    }

    private TimeSpan GetNewAge(DealMark mark) => mark.LookedAt is { } at ? clock.GetUtcNow() - at : FirstNewAge;

    private static void Adapt(int total, int unseen, Look look)
    {
        var strictness = look.Mark.Strictness;
        var next = unseen >= MostIds || total > MostIds * 3 ? strictness + 1 : unseen < FewNew && total < MostIds ? strictness - 1 : strictness;
        look.Mark = look.Mark with { Strictness = Math.Clamp(next, 0, DealQuery.Strictest) };
    }

    /// <summary>
    /// Remembers how much new offers of this kind bring. One lucky find doesn't count more than a few usual ones.
    /// </summary>
    private static void Learn(Look look, TimeSpan age, int before) => look.Mark = look.Mark with
    {
        Hours = look.Mark.Hours + Math.Min(age.TotalHours, 1),
        Gain = look.Mark.Gain + look.Deals.Skip(before).Sum(x => Math.Clamp(x.Profit / Math.Max(1, (double)look.Goal.Least), 1, 4)),
    };

    /// <summary>
    /// Looks for others like the most promising items.
    /// </summary>
    private async Task CompareAsync(IEnumerable<(Candidate Item, decimal Guess)> cheap, int most, Look look)
    {
        var chosen = cheap
            .Where(x => look.Goal.MayBeDeal(x.Item.Price, x.Guess))
            .OrderByDescending(x => (x.Guess * Deal.Undercut) - x.Item.Price)
            .Take(most)
            .ToList();
        foreach (var (item, guess) in chosen)
        {
            compared.Add((item.Result.Id, item.Price));
            var found = await SearchAsync(queries.CreateComparison(item.Reading), look);
            var others = (await LoadAsync(found, (found.Result ?? []).Where(x => x != item.Result.Id).ToList(), ComparisonPages, look))
                .Where(x => x.Listing.Account.Name != item.Result.Listing.Account.Name)
                .Select(x => Read(item.Hunt, x, look))
                .OfType<Candidate>()
                .ToList();
            pool.Add(item.Hunt.ItemClass, others.Select(x => (x.Result.Id, x.Reading.Item, x.Price)));
            if (DealEstimate.Get(others.Select(x => ((double)x.Price, item.Reading.Score - x.Reading.Score)).ToList()) is not { } price) continue;

            look.Prices.Add(item.Hunt.Id, [new DealPoint(item.Reading.Score, price, true)]);
            var comparison = new DealComparison(DealEstimate.BeCareful(item.Price, (decimal)price, guess), found.Total - 1, DealComparison.GetUsualAge(others.Select(x => x.Result), clock.GetUtcNow()));

            logger.LogInformation("[Deals] {Name} for {Price:0} ex, guessed {Guess:0} ex, others from {Worth:0} ex ({Total}).", item.Item.Name, item.Price, guess, comparison.Worth, comparison.Total);
            if (Create(item.Hunt, item.Result, item.Item, item.Price, comparison, item.Reading.Score, look.Goal) is { } deal) look.Deals.Add(deal);
        }
    }

    /// <summary>
    /// Others like the item say the most. Without them, all items of that kind say what one with this score costs about.
    /// </summary>
    private decimal Guess(Candidate x, Look look) => (decimal)(pool.GetPrice(x.Result.Id, x.Reading) ?? look.Prices.Guess(x.Hunt.Id, x.Reading.Score) ?? 0);

    private bool MayCompare(Candidate x, Look look) => x.Reading.Score >= LeastScore && !look.Known.Contains(x.Result.Id) && !compared.Contains((x.Result.Id, x.Price)) && x.Result.Item is { Corrupted: false, Mirrored: false };

    private Candidate? Read(DealHunt hunt, TradeResult result, Look look) => GetPrice(result, look.Rates) is { } price && items.Parse(TradeItemText.Create(result.Item, hunt.ItemClass)) is { } item
        ? new Candidate(hunt, result, item, worth.Read(WorthItem.Read(item), hunt.Use!), price)
        : null;

    /// <summary>
    /// The buyer who pays the most counts.
    /// </summary>
    private (Candidate Item, decimal Guess)? ReadBest(string itemClass, TradeResult result, Look look)
    {
        if (GetPrice(result, look.Rates) is not { } price || items.Parse(TradeItemText.Create(result.Item, itemClass)) is not { } item) return null;

        var read = WorthItem.Read(item);
        return DealHunts.Rares
            .Where(x => x.ItemClass == itemClass)
            .Select(x => new Candidate(x, result, item, worth.Read(read, x.Use!), price))
            .Where(x => x.Reading.Score >= LeastScore)
            .Select(x => (Item: x, Guess: Guess(x, look)))
            .OrderByDescending(x => x.Guess)
            .Select(x => ((Candidate, decimal)?)x)
            .FirstOrDefault();
    }

    /// <summary>
    /// One search shows all new uniques of a kind, and their usual prices are known. Only the cheap ones need a search of their own.
    /// </summary>
    private async Task LookForNewUniquesAsync(DealHunt hunt, Look look, IReadOnlyDictionary<string, MarketEntry> uniques)
    {
        var age = GetNewAge(look.Mark);
        var (results, _, _) = await LoadNewAsync(DealQuery.CreateNewUniques(hunt.Category!, look.Goal, age), look);
        var before = look.Deals.Count;
        var cheap = results
            .Where(x => x.Item is { Corrupted: false, Mirrored: false, Identified: true } && !look.Known.Contains(x.Id))
            .Select(x => (Entry: x.Item.Name is { Length: > 0 } name ? uniques.GetValueOrDefault(name) : null, Price: GetPrice(x, look.Rates)))
            .Where(x => x is { Entry.Price: { } usual, Price: { } price } && price <= look.Goal.Budget && look.Goal.IsDeal(price, usual, isSure: true))
            .DistinctBy(x => x.Entry!.Name)
            .OrderByDescending(x => x.Entry!.Price - x.Price)
            .Take(MostNewComparisons)
            .ToList();
        foreach (var (entry, _) in cheap) await LookForUniqueAsync(new DealHunt($"unique|{entry!.Name}", DealKind.Uniques, entry.Name, string.Empty, null, entry), look);
        Learn(look, age, before);
    }

    private async Task LookForUniqueAsync(DealHunt hunt, Look look)
    {
        var entry = hunt.Unique!;
        var found = await SearchAsync(DealQuery.CreateUnique(entry.Name, gameData.FindUnique(entry.Name)?.BaseType ?? entry.BaseType), look);
        var results = await LoadAsync(found, found.Result ?? [], 1, look);
        var cheapest = results.Where(x => x.Item is { Corrupted: false, Mirrored: false, Identified: true } && GetPrice(x, look.Rates) != null).MinBy(x => GetPrice(x, look.Rates));
        if (cheapest == null || look.Known.Contains(cheapest.Id) || GetPrice(cheapest, look.Rates) is not { } price || price > look.Goal.Budget) return;

        var itemClass = gameData.FindUnique(entry.Name)?.ItemClass ?? gameData.FindBase(entry.BaseType)?.ItemClass ?? "Jewels";
        if (items.Parse(TradeItemText.Create(cheapest.Item, itemClass)) is not { } item) return;
        if (DealComparison.Create(results.Where(x => x.Id != cheapest.Id && x.Listing.Account.Name != cheapest.Listing.Account.Name).ToList(), found.Total - 1, look.Rates, clock.GetUtcNow()) is not { } comparison) return;

        // Both have to say so. The usual price can be old, and the others can hope for too much.
        if (Create(hunt, cheapest, item, price, comparison with { Worth = Math.Min(comparison.Worth, entry.Price!.Value) }, null, look.Goal) is { } deal) look.Deals.Add(deal);
    }

    /// <summary>
    /// Everybody can sell these at the currency exchange in the game for the usual price, so there is nothing to compare.
    /// </summary>
    private async Task LookForGoodsAsync(DealHunt hunt, Look look)
    {
        var entry = hunt.Unique!;
        var found = await SearchAsync(DealQuery.CreateGoods(entry.Name), look);
        var best = (await LoadAsync(found, found.Result ?? [], 1, look))
            .Where(x => !look.Known.Contains(x.Id) && x.Item is { Corrupted: false })
            .Select(x => (Result: x, Price: GetPrice(x, look.Rates), Count: Math.Max(1, x.Item.StackSize ?? 1)))
            .Where(x => x.Price is { } price && price <= look.Goal.Budget)
            .OrderByDescending(x => (entry.Price!.Value * x.Count) - x.Price)
            .FirstOrDefault();
        if (best.Result == null || items.Parse(TradeItemText.Create(best.Result.Item, entry.Category.Label)) is not { } item) return;

        if (Create(hunt, best.Result, item, best.Price!.Value, new DealComparison(entry.Price!.Value * best.Count, found.Total, UsualGoodsAge), null, look.Goal) is { } deal) look.Deals.Add(deal);
    }

    /// <summary>
    /// The newest first is only a wish. Without it, the search still leaves out what is older.
    /// </summary>
    private async Task<TradeSearchResult> SearchNewestAsync(Query query, Look look)
    {
        if (!canSort) return await SearchAsync(query, look);

        try
        {
            return await SearchAsync(query, look, Newest);
        }
        catch (SidekickException e)
        {
            var found = await SearchAsync(query, look);
            logger.LogWarning(e, "[Deals] The trade site doesn't sort by age.");
            canSort = false;
            return found;
        }
    }

    private async Task<TradeSearchResult> SearchAsync(Query query, Look look, Dictionary<string, string>? sort = null)
    {
        look.Searches++;
        return await tradeService.Search(query, GameType.Poe2, sort, look.CancellationToken);
    }

    private async Task<IReadOnlyList<TradeResult>> LoadAsync(TradeSearchResult found, IReadOnlyList<string> ids, int pages, Look look)
    {
        var results = new List<TradeResult>();
        if (found.Id == null) return results;

        foreach (var page in ids.Chunk(DealGoal.PageSize).Take(pages)) results.AddRange(await tradeService.GetResults(GameType.Poe2, found.Id, [.. page], look.CancellationToken));
        look.Seen += results.Count;
        return results;
    }

    /// <summary>
    /// Creates the deal when it is one.
    /// </summary>
    private Deal? Create(DealHunt hunt, TradeResult result, CopiedItem item, decimal price, DealComparison comparison, double? score, DealGoal goal)
    {
        if (!goal.IsDeal(price, comparison.Worth, hunt.Unique != null)) return null;

        var now = clock.GetUtcNow();
        var age = now - result.Listing.Indexed;
        var points = (comparison.Worth >= price * SureFactor ? 2 : comparison.Worth >= price * UsualFactor ? 1 : 0) + (comparison.Total >= FewItems ? 1 : 0) + (age > OldAge ? -2 : 0) + (hunt.Kind == DealKind.Goods ? 2 : 0);
        var chance = points >= 3 ? DealChance.Good : points >= 1 ? DealChance.Fair : DealChance.Risky;
        var text = TradeItemText.Create(result.Item, item.ItemClass);
        var offer = new UpgradeOffer(result, text, item, null, (double)price, score ?? 0);
        return new Deal(hunt.Kind, SetFileItem.From(new SetItem(result.Id, text, item, (double)price, score ?? 0, offer) { SeenAt = now }), (double)comparison.Worth, comparison.Total, chance, GetReason(), result.Listing.Indexed, now)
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
    /// An offer that was read.
    /// </summary>
    private sealed record Candidate(DealHunt Hunt, TradeResult Result, CopiedItem Item, WorthReading Reading, decimal Price);

    /// <summary>
    /// What one look needs and collects.
    /// </summary>
    private sealed class Look(DealGoal goal, IReadOnlySet<string> known, DealPrices prices, ShopRates rates, CancellationToken cancellationToken)
    {
        public DealGoal Goal => goal;

        public IReadOnlySet<string> Known => known;

        public DealPrices Prices => prices;

        public ShopRates Rates => rates;

        public CancellationToken CancellationToken => cancellationToken;

        public List<Deal> Deals { get; } = [];

        public required DealMark Mark { get; set; }

        public int Searches { get; set; }

        public int Seen { get; set; }
    }
}
