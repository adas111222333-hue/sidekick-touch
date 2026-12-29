using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Platform;
using Sidekick.Game.Parser;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Round;
using Sidekick.Modules.Items.Shop.Set;
using Sidekick.Modules.Items.Upgrades;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Looks for items that are on sale for much less than others like them. It only works when the player starts it, goes on until the player stops it or
/// doesn't play any more, and leaves everything that has to do with buying to the player.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="statParser">Knows the ids of stats.</param>
/// <param name="gameData">Knows what items can have.</param>
/// <param name="items">Reads items.</param>
/// <param name="worth">Knows what buyers want.</param>
/// <param name="finder">Looks at an item again.</param>
/// <param name="market">The usual prices of uniques and currencies.</param>
/// <param name="runner">Does one step after the other within the limits of the trade site.</param>
/// <param name="store">Keeps the deals after a restart.</param>
/// <param name="logger">The logger.</param>
/// <param name="processes">Knows whether the player is in the game, or null when that doesn't matter.</param>
/// <param name="timeProvider">The clock, or null for the real one.</param>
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
    ILogger<DealFinder> logger,
    IProcessProvider? processes = null,
    TimeProvider? timeProvider = null
)
{
    /// <summary>
    /// The least a deal has to bring in Exalted Orbs, as long as the player doesn't say something else. Everything below isn't worth the clicks and the gold.
    /// </summary>
    public const decimal UsualLeast = 50;

    /// <summary>
    /// About how many searches a step needs.
    /// </summary>
    private const int Requests = 3;

    /// <summary>
    /// How many searches are left for the player, who checks prices meanwhile.
    /// </summary>
    private const int Reserve = 8;

    private const int MostDeals = 80;

    private const int MostHidden = 500;

    /// <summary>
    /// How often the trade site can fail in a row before it is no use to go on.
    /// </summary>
    private const int MostProblems = 6;

    /// <summary>
    /// After this time, nothing says that a deal is still there.
    /// </summary>
    private static readonly TimeSpan DealAge = TimeSpan.FromHours(12);

    /// <summary>
    /// A sold one is only shown so that the player knows why it can't be bought.
    /// </summary>
    private static readonly TimeSpan GoneAge = TimeSpan.FromMinutes(10);

    /// <summary>
    /// A deal that was seen this short ago doesn't have to be looked at again to buy it.
    /// </summary>
    private static readonly TimeSpan FreshAge = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Nobody buys anything when the game wasn't in front for this long, and the trade site shouldn't work for nobody.
    /// </summary>
    private static readonly TimeSpan AwayAge = TimeSpan.FromHours(2);

    private static readonly TimeSpan ShortestBreak = TimeSpan.FromSeconds(20);

    private readonly Lock gate = new();

    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    private readonly DealSearcher searcher = new(tradeService, new DealQuery(statParser, gameData, worth), gameData, items, worth, timeProvider ?? TimeProvider.System, logger);

    private decimal budget;

    private ShopRates rates = ShopRates.Unknown;

    /// <summary>
    /// Raised when anything changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Raised when there are new deals.
    /// </summary>
    public event Action<IReadOnlyList<Deal>>? Found;

    /// <summary>
    /// Gets what does the steps.
    /// </summary>
    public ShopRunner Runner => runner;

    /// <summary>
    /// Gets a value indicating whether it is looking.
    /// </summary>
    public bool IsBusy { get; private set; }

    /// <summary>
    /// Gets what it did since it was started the last time, or null before that.
    /// </summary>
    public DealTally? Tally { get; private set; }

    /// <summary>
    /// Gets the least a deal has to bring in the currency the player chose, or null for the usual.
    /// </summary>
    public decimal? Least => store.Current.Least;

    /// <summary>
    /// Gets the currency of it.
    /// </summary>
    public string LeastCurrency => store.Current.LeastCurrency;

    /// <summary>
    /// Gets what was found and could still be there, the most promising first.
    /// </summary>
    public IReadOnlyList<Deal> Deals
    {
        get
        {
            var now = clock.GetUtcNow();
            var least = (double)LeastProfit;
            return store.Current.Deals
                .Where(x => x.IsGone ? now - x.GoneAt < GoneAge : now - x.Item.SeenAt < DealAge && (x.Profit >= least || x.IsPriceUp))
                .OrderBy(x => x.IsGone)
                .ThenBy(x => x.IsPriceUp)
                .ThenByDescending(x => x.Profit * GetTrust(x.Chance))
                .ToList();
        }
    }

    /// <summary>
    /// Gets the least a deal has to bring in Exalted Orbs.
    /// </summary>
    public decimal LeastProfit => Least is { } least ? rates.Convert(least, LeastCurrency, ShopRates.Exalted) ?? UsualLeast : UsualLeast;

    /// <summary>
    /// Changes the least a deal has to bring. It counts at once, also for what was found already.
    /// </summary>
    /// <param name="amount">The amount, or null for the usual.</param>
    /// <param name="currency">Its currency.</param>
    public void SetLeast(decimal? amount, string currency) => Update(x => x with { Least = amount is >= 0 ? amount : null, LeastCurrency = currency });

    /// <summary>
    /// Changes what an item may cost and what currencies are worth, also while it is looking.
    /// </summary>
    /// <param name="money">The money of the player in Exalted Orbs.</param>
    /// <param name="known">What the currencies are worth.</param>
    public void Use(decimal money, ShopRates known) => (budget, rates) = (money, known);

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
    /// Looks for deals until it is stopped. Does nothing while it is looking already.
    /// </summary>
    public async Task RunAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        Tally = new DealTally(clock.GetUtcNow(), 0, 0, 0, null, null);
        runner.Changed += Raise;
        try
        {
            var plan = new DealPlan(clock);
            var played = clock.GetUtcNow();
            var problems = 0;
            IReadOnlyList<MarketEntry> uniques = [], goods = [];
            DateTimeOffset? pricedAt = null;
            await runner.RunEndlessAsync(async token =>
            {
                // Without a game that can be watched, somebody else has to stop it.
                if (processes == null || processes.IsPathOfExileInFocus || processes.IsSidekickInFocus) played = clock.GetUtcNow();
                if (clock.GetUtcNow() - played > AwayAge)
                {
                    Stop("I stopped, you haven't been in the game for 2 hours.");
                    return null;
                }

                if (pricedAt == null || clock.GetUtcNow() - pricedAt > TimeSpan.FromHours(1))
                {
                    (uniques, goods) = (await GetPricesAsync(DealHunts.UniqueCategories), await GetPricesAsync(DealHunts.GoodsCategories));
                    pricedAt = clock.GetUtcNow();
                }

                token.ThrowIfCancellationRequested();
                await UpdateRatesAsync(token);
                return plan.Next(GetHunts(uniques, goods, new DealGoal(budget, LeastProfit)), store.Current.Marks, Deals);
            }, x => x.Title, async (step, token) =>
            {
                var problem = await Task.Run(() => DoAsync(step, uniques, token), token);
                problems = problem == null ? 0 : problems + 1;
                if (problems >= MostProblems) Stop($"I stopped, the trade site doesn't work right now. It says: {problem}");
                else if (problems > 0) await Task.Delay(ShortestBreak * Math.Pow(2, problems - 1), clock, token);
            }, Requests, Reserve);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Deals] It could not go on.");
        }
        finally
        {
            runner.Changed -= Raise;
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
        if (clock.GetUtcNow() - deal.Item.SeenAt < FreshAge) return deal;

        var now = await finder.LookAgainAsync(offer, cancellationToken);
        var next = now == null
            ? deal with { IsGone = true, GoneAt = clock.GetUtcNow() }
            : deal with { IsPriceUp = now.Price > deal.Price * 1.05, Item = SetFileItem.From(new SetItem(deal.Id, deal.Item.Text, deal.Item.Item, now.Price ?? deal.Price, deal.Item.Score, now) { SeenAt = clock.GetUtcNow() }) };
        Update(x => x with { Deals = x.Deals.Select(y => y.Id == deal.Id ? next : y).ToList() });
        return next.IsGone ? null : next;
    }

    /// <summary>
    /// Never shows an item again.
    /// </summary>
    /// <param name="deal">The deal.</param>
    public void Hide(Deal deal) => Update(x => x with { Deals = x.Deals.Where(y => y.Id != deal.Id).ToList(), Hidden = [deal.Id, .. x.Hidden.Take(MostHidden - 1)] });

    /// <summary>
    /// A small sure profit is better than a big one that is probably wrong.
    /// </summary>
    private static double GetTrust(DealChance chance) => chance switch
    {
        DealChance.Good => 1,
        DealChance.Fair => 0.6,
        _ => 0.2,
    };

    private IReadOnlyList<DealHunt> GetHunts(IReadOnlyList<MarketEntry> uniques, IReadOnlyList<MarketEntry> goods, DealGoal goal)
    {
        var hunts = DealHunts.NewRares.Concat(DealHunts.Rares).Where(x => IsWanted(x.Kind)).ToList();
        if (IsWanted(DealKind.Uniques)) hunts.AddRange([.. DealHunts.NewUniques, .. DealHunts.GetUniques(uniques, goal)]);
        if (IsWanted(DealKind.Goods)) hunts.AddRange(DealHunts.GetGoods(goods, goal));
        return hunts;
    }

    /// <summary>
    /// Does one step, and keeps what it brought.
    /// </summary>
    /// <returns>What went wrong, or null.</returns>
    private async Task<string?> DoAsync(DealStep step, IReadOnlyList<MarketEntry> uniques, CancellationToken cancellationToken)
    {
        try
        {
            if (step.Hunt != null) return await LookAsync(step.Hunt, uniques, cancellationToken);

            await LookAgainAsync(step.Deal!, cancellationToken);
            Tally = Tally! with { Searches = Tally!.Searches + 1 };
            return null;
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            // One failed step shouldn't end hours of looking.
            logger.LogWarning(e, "[Deals] {Title} failed.", step.Title);
            return e is SidekickException ? e.Message : "The trade site didn't answer.";
        }
    }

    private async Task<string?> LookAsync(DealHunt hunt, IReadOnlyList<MarketEntry> uniques, CancellationToken cancellationToken)
    {
        var goal = new DealGoal(budget, LeastProfit);
        var current = store.Current;
        var prices = new DealPrices(current.Points);
        var known = current.Hidden.Concat(current.Deals.Select(x => x.Id)).ToHashSet();
        var usual = uniques.Where(x => x is { IsCorrupted: false, Price: > 0 }).GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.MinBy(y => y.Price)!);
        var found = await searcher.LookAsync(hunt, current.Marks.GetValueOrDefault(hunt.Id) ?? new DealMark(), goal, known, prices, usual, rates, cancellationToken);

        var isNew = found.Deals.DistinctBy(x => x.Id).ToList();
        var oldest = clock.GetUtcNow() - DealAge;
        Update(x => x with
        {
            Marks = new Dictionary<string, DealMark>(x.Marks) { [hunt.Id] = found.Mark },
            Points = prices.Points,
            Deals = [.. isNew, .. x.Deals.Where(y => y.Item.SeenAt > oldest).Take(MostDeals - isNew.Count)],
        });
        Tally = Tally! with { Seen = Tally!.Seen + found.Seen, Searches = Tally.Searches + found.Searches, Found = Tally.Found + isNew.Count, Problem = found.Problem };
        if (isNew.Count > 0) Found?.Invoke(isNew);
        return found.Problem;
    }

    /// <summary>
    /// The last known ones are good enough when there are no new ones.
    /// </summary>
    private async Task UpdateRatesAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (await market.GetRatesAsync(cancellationToken) is { IsKnown: true } known) rates = known;
        }
        catch (Exception e) when (e is SidekickException or HttpRequestException)
        {
            logger.LogWarning(e, "[Deals] No new rates.");
        }
    }

    private void Stop(string reason)
    {
        Tally = Tally! with { StoppedBy = reason };
        runner.Stop();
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

    private void Update(Func<DealFile, DealFile> change)
    {
        lock (gate)
        {
            store.Save(change(store.Current));
        }

        Changed?.Invoke();
    }
}
