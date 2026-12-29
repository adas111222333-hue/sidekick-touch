using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Common.Exceptions;
using Sidekick.Game;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Asks the trade site for more or for less until there are a few items to choose from. It counts its searches, because only a few are allowed in a short time.
/// </summary>
/// <param name="tradeService">The trade site.</param>
/// <param name="query">What every search asks for besides the stats.</param>
/// <param name="stats">The stats that the player wants.</param>
/// <param name="needed">The groups that every item must have, for the build.</param>
/// <param name="mostSearches">How often it may ask.</param>
/// <param name="logger">The logger.</param>
internal sealed class UpgradeSearch(IItemTradeService tradeService, Query query, IReadOnlyList<WantedTradeStat> stats, IReadOnlyList<StatFilterGroup> needed, int mostSearches, ILogger logger)
{
    /// <summary>
    /// The trade site gives out ten items at a time.
    /// </summary>
    public const int PageSize = 10;

    /// <summary>
    /// With fewer items, there is nothing to choose from.
    /// </summary>
    private const int EnoughItems = 3;

    /// <summary>
    /// With more items than this, only the cheap ones would be seen, and those are cheap for a reason.
    /// </summary>
    private const int ManyItems = 60;

    /// <summary>
    /// With more than this, one more stat makes hardly a difference.
    /// </summary>
    private const int TooManyItems = 1000;

    private const string ElementalResistances = "pseudo.pseudo_total_elemental_resistance";

    /// <summary>
    /// How much of the damage of the strongest weapons a cheaper one needs. Less isn't an upgrade, whatever else it has.
    /// </summary>
    private const double DamageShare = 0.7;

    /// <summary>
    /// How many of the strongest weapons are left out to see what is usual at the top. One of them can be a lucky find.
    /// </summary>
    private const int LuckyFinds = 3;

    private readonly List<WishedStat> wished = GetWishedStats(stats);

    /// <summary>
    /// How many searches were done so far.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    /// The groups for the stats that an item must have. One that has two ids needs only one of them.
    /// </summary>
    /// <param name="stats">The stats.</param>
    public static IEnumerable<StatFilterGroup> CreateMustGroups(IEnumerable<WantedTradeStat> stats) => stats.Where(x => x.Wish == UpgradeWish.Must).Select(stat => new StatFilterGroup
    {
        Type = StatType.Count,
        Value = new StatFilterValue { Min = 1 },
        Filters = stat.AllIds.Select(id => CreateFilter(id, stat.Minimum)).ToList(),
    });

    /// <summary>
    /// Looks for the strongest weapons that the rest of the search allows.
    /// </summary>
    /// <param name="damage">The kind of damage that counts.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The result, the strongest first.</returns>
    public async Task<TradeSearchResult> FindStrongestAsync(WeaponDamage damage, CancellationToken cancellationToken)
    {
        try
        {
            query.Stats = [.. CreateMustGroups(stats), .. needed];
            Count++;
            return await tradeService.Search(query, GameType.Poe2, new Dictionary<string, string> { [damage.Id] = "desc" }, cancellationToken);
        }
        catch (SidekickException e)
        {
            logger.LogWarning("[Upgrades] The trade site didn't sort by damage: {Message}", e.Message);
        }

        // The next best guess: who asks the most for a weapon that everybody else sells for less has a reason for it.
        Count++;
        var result = await tradeService.Search(query, GameType.Poe2, cancellationToken: cancellationToken);
        result.Result?.Reverse();
        return result;
    }

    /// <summary>
    /// Asks only for weapons that are nearly as strong as those, or stronger than the worn one when that is already good.
    /// </summary>
    /// <param name="damage">The kind of damage that counts.</param>
    /// <param name="strongest">Some of the strongest weapons, the best first.</param>
    /// <param name="worn">The damage of the worn weapon, or 0 when it isn't known.</param>
    public void AskForDamage(WeaponDamage damage, IReadOnlyList<TradeResult> strongest, double worn)
    {
        var values = strongest.Select(damage.Get).Where(x => x > 0).OrderDescending().ToList();
        if (values.Count == 0) return;

        var usual = values[Math.Min(LuckyFinds, values.Count - 1)];
        var least = usual * DamageShare;
        if (worn > least && worn < usual) least = worn;
        damage.Set(query.Filters.GetOrCreateEquipmentFilters().Filters, Math.Floor(least));
    }

    /// <summary>
    /// Looks for items with as many of the wished stats as there are items for, the cheapest first.
    /// </summary>
    /// <param name="cancellationToken">Cancels the search.</param>
    public async Task<TradeSearchResult> FindCheapestAsync(CancellationToken cancellationToken)
    {
        // What hardly any item has helps to find one, but nothing can depend on it.
        var most = wished.Count(x => !x.IsRare);
        if (most == 0) most = Math.Min(1, wished.Count);

        var count = (most + 1) / 2;
        var isGood = false;
        TradeSearchResult? found = null;
        TradeSearchResult? few = null;
        while (true)
        {
            var result = await SearchAsync(count, isGood, cancellationToken);
            if (result.Total >= EnoughItems)
            {
                // After too much was asked for, this is as good as it gets.
                var isLast = few != null;
                found = result;
                if (isLast || result.Total <= ManyItems || isGood || Count >= mostSearches) break;

                if (count < most) count = Math.Min(most, count + (result.Total > TooManyItems ? 2 : 1));
                else if (most > 0 && wished.Any(x => Math.Floor(x.Good) > Math.Floor(x.Decent))) isGood = true;
                else break;
            }
            else
            {
                if (few == null || result.Total > few.Total) few = result;
                if (found != null || count == 0 || Count >= mostSearches) break;

                // A search that finds nothing says that it is far off. The last one allowed has to find something.
                count = Count == mostSearches - 1 ? Math.Min(count - 1, 1) : result.Total == 0 ? count / 2 : count - 1;
            }
        }

        return found ?? few!;
    }

    private Task<TradeSearchResult> SearchAsync(int count, bool isGood, CancellationToken cancellationToken)
    {
        query.Stats = [.. CreateMustGroups(stats), .. needed];
        if (count > 0)
        {
            query.Stats.Add(new StatFilterGroup
            {
                Type = StatType.Count,
                Value = new StatFilterValue { Min = count },
                Filters = wished.SelectMany(x => x.Ids.Select(id => CreateFilter(id, isGood ? x.Good : x.Decent))).ToList(),
            });
        }

        Count++;
        return tradeService.Search(query, GameType.Poe2, cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Gets what counts. Fire, cold and lightning resistance count together, since a lot of one is as good as a bit of each: the others come from another item.
    /// </summary>
    private static List<WishedStat> GetWishedStats(IReadOnlyList<WantedTradeStat> stats)
    {
        var nice = stats.Where(x => x.Wish == UpgradeWish.Nice).ToList();
        var resistances = nice.Where(x => x.Resistance is "Fire" or "Cold" or "Lightning").ToList();
        var result = nice.Except(resistances.Count > 1 ? resistances : []).Select(x => new WishedStat([.. x.UsefulIds], x.Usual, x.Decent, x.IsRare)).ToList();
        if (resistances.Count > 1)
        {
            // Each step counts like one more of them.
            result.AddRange(Enumerable.Range(1, resistances.Count).Select(x => new WishedStat([ElementalResistances], resistances.Average(y => y.Usual) * x, resistances.Average(y => y.Decent) * x, false)));
        }

        return result;
    }

    private static StatFilters CreateFilter(string id, double minimum) => new()
    {
        Id = id,
        Value = new StatFilterValue { Min = Math.Max(1, Math.Floor(minimum)) },
    };

    private sealed record WishedStat(IReadOnlyList<string> Ids, double Good, double Decent, bool IsRare);
}
