using Sidekick.Builds.Data;
using Sidekick.Game.Parser;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
using Sidekick.Modules.Items.Upgrades;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Writes what to look for in the words of the trade site.
/// </summary>
/// <param name="statParser">Knows the ids of stats.</param>
/// <param name="gameData">Knows which stats a class can have.</param>
/// <param name="worth">Knows how high they go.</param>
internal sealed class DealQuery(StatParser statParser, IBuildGameData gameData, ItemWorth worth)
{
    /// <summary>
    /// The highest strictness.
    /// </summary>
    public const int Strictest = 6;

    /// <summary>
    /// How strict the first search is.
    /// </summary>
    public const int Usual = 2;

    private const string ElementalResistance = "pseudo.pseudo_total_elemental_resistance";

    /// <summary>
    /// The best resistance from one stat.
    /// </summary>
    private const double TopResistance = 45;

    /// <summary>
    /// The trade site limits how much one search can ask for.
    /// </summary>
    private const int MostFilters = 14;

    /// <summary>
    /// How much of its numbers others need to count as an alternative. On a made-up market this gives the price an item really sells for. With more, only
    /// better items are left, and their price is far too high.
    /// </summary>
    private const double SameShare = 0.7;

    /// <summary>
    /// From this many stats besides the first one on, others can lack one, and with two more of them two.
    /// </summary>
    private const int ManyStats = 3;

    /// <summary>
    /// How strict a search can be: the roll of what the buyer looks at first, that of the rest, and how many of the rest.
    /// </summary>
    private static readonly (double Must, double Other, int Count)[] Levels = [(0.55, 0.5, 1), (0.6, 0.55, 2), (0.7, 0.62, 2), (0.78, 0.65, 3), (0.86, 0.75, 3), (0.9, 0.8, 3), (0.93, 0.85, 4)];

    /// <summary>
    /// For weapons the damage says the most, and the best ones are far away from what most people can pay.
    /// </summary>
    private static readonly double[] DamageLevels = [0.36, 0.44, 0.52, 0.6, 0.7, 0.78, 0.86];

    /// <summary>
    /// The same for new offers, where every buyer counts: the roll, and how many stats.
    /// </summary>
    private static readonly (double Roll, int Count)[] NewLevels = [(0.35, 1), (0.4, 2), (0.55, 2), (0.5, 3), (0.65, 3), (0.6, 4), (0.75, 4)];

    private static readonly double[] NewDamageLevels = [0.15, 0.22, 0.3, 0.38, 0.46, 0.55, 0.65];

    /// <summary>
    /// How new offers can be on the trade site.
    /// </summary>
    private static readonly (TimeSpan Age, string Id)[] Ages = [(TimeSpan.FromHours(1), "1hour"), (TimeSpan.FromHours(3), "3hours"), (TimeSpan.FromHours(12), "12hours"), (TimeSpan.FromDays(1), "1day")];

    /// <summary>
    /// The least a unique costs that could still be worth looking at, compared to what the player wants to earn.
    /// </summary>
    private const decimal LeastUniqueShare = 0.05m;

    /// <summary>
    /// Looks for items that a kind of buyer wants.
    /// </summary>
    /// <param name="hunt">What to look for.</param>
    /// <param name="strictness">How much to ask for.</param>
    /// <returns>The search, or null when the trade site doesn't know what the buyer wants most.</returns>
    public Query? CreateHunt(DealHunt hunt, int strictness)
    {
        var use = hunt.Use!;
        var query = Create(hunt.ItemClass);
        var (must, other, count) = Levels[Math.Clamp(strictness, 0, Strictest)];
        var first = use.Must == null ? null : use.Wishes.First(x => x.Name == use.Must);
        if (first != null)
        {
            if (first.Sum is WishSum.PhysicalDamage or WishSum.ElementalDamage or WishSum.AllDamage)
            {
                if (worth.GetTop(hunt.ItemClass, first) is not { } damage) return null;

                SetDamage(query, first.Sum, damage.Top * DamageLevels[Math.Clamp(strictness, 0, Strictest)]);
                (count, other) = (Math.Max(1, count - 2), Math.Min(other, 0.6));
            }
            else if (first.Sum != WishSum.Defences)
            {
                var filters = GetFilters(hunt.ItemClass, first, must, addsOrigins: true);
                if (filters.Count == 0) return null;

                query.Stats.Add(CreateCount(filters, 1));
            }
            else
            {
                count++;
            }
        }
        else
        {
            count++;
        }

        // Each resistance on its own would be four filters, and buyers mostly add them up.
        var others = use.Wishes.Where(x => x != first && x.Sum is WishSum.Best or WishSum.Levels && x.Weight >= 0.35 && !IsElemental(x)).OrderByDescending(x => x.Weight)
            .Select(x => GetFilters(hunt.ItemClass, x, other, addsOrigins: false))
            .Where(x => x.Count > 0)
            .ToList();
        if (use.Wishes.Any(IsElemental)) others.Insert(Math.Min(2, others.Count), [new StatFilters { Id = ElementalResistance, Value = new StatFilterValue { Min = Math.Floor(TopResistance * other * 2) } }]);

        var chosen = new List<StatFilters>();
        foreach (var filters in others.Where(x => chosen.Count + x.Count <= MostFilters)) chosen.AddRange(filters);
        if (chosen.Count > 0) query.Stats.Add(CreateCount(chosen, Math.Min(count, others.Count)));

        return query;
    }

    /// <summary>
    /// Looks for new offers that have something for any buyer of the class.
    /// </summary>
    /// <param name="itemClass">The class.</param>
    /// <param name="strictness">How much to ask for.</param>
    /// <param name="goal">What the player can pay.</param>
    /// <param name="age">How new they have to be at least.</param>
    public Query CreateNew(string itemClass, int strictness, DealGoal goal, TimeSpan age)
    {
        var query = OnlyNew(Create(itemClass), goal, age);
        var level = Math.Clamp(strictness, 0, Strictest);
        var uses = WantedItems.Uses.Where(x => x.Classes.Contains(itemClass)).ToList();
        if (uses.Any(x => x.Wishes.Any(y => y.Sum is WishSum.PhysicalDamage or WishSum.ElementalDamage or WishSum.AllDamage)))
        {
            // Without damage nobody wants a weapon, whatever else it has.
            var damage = uses.SelectMany(x => x.Wishes).First(x => x.Sum == WishSum.AllDamage);
            if (worth.GetTop(itemClass, damage) is { } top) SetDamage(query, WishSum.AllDamage, top.Top * NewDamageLevels[level]);
            return query;
        }

        var (roll, count) = NewLevels[level];
        var chosen = new List<StatFilters>();
        if (uses.Any(x => x.Wishes.Any(IsElemental))) chosen.Add(new StatFilters { Id = ElementalResistance, Value = new StatFilterValue { Min = Math.Floor(TopResistance * roll * 2) } });
        foreach (var filters in uses
            .SelectMany(x => x.Wishes)
            .Where(x => x.Sum is WishSum.Best or WishSum.Levels && !IsElemental(x))
            .OrderByDescending(x => x.Weight)
            .Select(x => GetFilters(itemClass, x, roll, addsOrigins: false)))
        {
            var added = filters.Where(x => chosen.All(y => y.Id != x.Id)).ToList();
            if (chosen.Count + added.Count <= MostFilters) chosen.AddRange(added);
        }

        if (chosen.Count > 0) query.Stats.Add(CreateCount(chosen, Math.Min(count, chosen.Count)));
        return query;
    }

    /// <summary>
    /// Limits a search to new offers.
    /// </summary>
    private static Query OnlyNew(Query query, DealGoal goal, TimeSpan age)
    {
        var filters = query.Filters.GetOrCreateTradeFilters().Filters;
        filters.Price = new StatFilterValue { Max = (double)Math.Floor(goal.Budget) };
        filters.Indexed = new StatFilterValue(Ages.Where(x => age <= x.Age).Select(x => x.Id).FirstOrDefault(Ages[^1].Id));
        return query;
    }

    /// <summary>
    /// Looks for uniques of a category.
    /// </summary>
    /// <param name="category">The category of the trade site.</param>
    /// <param name="goal">What the player can pay. Uniques for next to nothing are left out, there are too many of them.</param>
    /// <param name="age">How new they have to be at least.</param>
    public static Query CreateNewUniques(string category, DealGoal goal, TimeSpan age)
    {
        var query = CreateUnique(null, null);
        query.Filters.GetOrCreateTypeFilters().Filters.Category = new SearchFilterOption(category);
        query = OnlyNew(query, goal, age);
        query.Filters.GetOrCreateTradeFilters().Filters.Price!.Min = (double)Math.Max(1, Math.Floor(goal.Least * LeastUniqueShare));
        return query;
    }

    /// <summary>
    /// Looks for items that a buyer would look at instead of one.
    /// </summary>
    /// <param name="reading">The item.</param>
    public Query CreateComparison(WorthReading reading)
    {
        var query = Create(reading.Item.ItemClass);
        var filters = new List<List<StatFilters>>();
        double resistance = 0;
        foreach (var part in reading.Keys)
        {
            if (part.Wish.Sum is WishSum.PhysicalDamage or WishSum.ElementalDamage or WishSum.AllDamage) SetDamage(query, part.Wish.Sum, part.Value * SameShare);
            else if (part.Wish.Sum == WishSum.Defences) SetDefences(query, reading.Item);
            else if (IsElemental(part.Wish)) resistance += part.Value * (part.Wish.Name.StartsWith("all", StringComparison.Ordinal) ? 3 : 1);
            else filters.AddRange(part.Lines.Select(line => GetSame(reading.Item.ItemClass, line)).Where(x => x.Count > 0));
        }

        if (resistance > 0) filters.Add([new StatFilters { Id = ElementalResistance, Value = new StatFilterValue { Min = Math.Floor(resistance * SameShare) } }]);
        if (filters.Count == 0) return query;

        // Somebody who wants this item could do without one of the smaller stats, but not without the first one.
        query.Stats.Add(CreateCount(filters[0], 1));
        var rest = filters.Skip(1).ToList();
        if (rest.Count > 0) query.Stats.Add(CreateCount(rest.SelectMany(x => x).Take(MostFilters).ToList(), rest.Count - (rest.Count >= ManyStats + 2 ? 2 : rest.Count >= ManyStats ? 1 : 0)));
        return query;
    }

    /// <summary>
    /// Looks for a unique.
    /// </summary>
    /// <param name="name">Its name.</param>
    /// <param name="baseType">Its base.</param>
    public static Query CreateUnique(string? name, string? baseType)
    {
        var query = new Query { Name = name, Type = baseType };
        query.Status.Option = new UpgradeOptions().Status;
        query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("unique");
        query.Filters.GetOrCreateMiscFilters().Filters.Corrupted = new SearchFilterOption("false");
        return query;
    }

    /// <summary>
    /// Asks for something that is the same whoever sells it, like a rune.
    /// </summary>
    /// <param name="name">Its name.</param>
    public static Query CreateGoods(string name)
    {
        var query = new Query { Type = name };
        query.Status.Option = new UpgradeOptions().Status;
        return query;
    }

    private static Query Create(string itemClass)
    {
        var query = new Query();
        query.Status.Option = new UpgradeOptions().Status;
        query.Filters.GetOrCreateTypeFilters().Filters.Category = new SearchFilterOption(UpgradeFinder.GetCategory(itemClass) ?? "jewel");
        query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption(itemClass == KnownStats.Tablets ? "nonunique" : "rare");

        // Corrupted items are cheaper for a reason, and copies of mirrored ones can't be changed either.
        query.Filters.GetOrCreateMiscFilters().Filters.Corrupted = new SearchFilterOption("false");
        query.Filters.GetOrCreateMiscFilters().Filters.Mirrored = new SearchFilterOption("false");
        return query;
    }

    private static bool IsElemental(BuyerWish wish) => wish.Name is "fire resistance" or "cold resistance" or "lightning resistance" or "all resistances";

    private static StatFilterGroup CreateCount(IEnumerable<StatFilters> filters, int least) => new()
    {
        Type = StatType.Count,
        Value = new StatFilterValue { Min = least },
        Filters = filters.ToList(),
    };

    private static void SetDamage(Query query, WishSum kind, double minimum)
    {
        var filters = query.Filters.GetOrCreateEquipmentFilters().Filters;
        var value = new StatFilterValue { Min = Math.Floor(minimum) };
        if (kind == WishSum.PhysicalDamage) filters.PhysicalDps = value;
        else if (kind == WishSum.ElementalDamage) filters.ElementalDps = value;
        else filters.DamagePerSecond = value;
    }

    private static void SetDefences(Query query, WorthItem item)
    {
        var filters = query.Filters.GetOrCreateEquipmentFilters().Filters;
        if (item.Armour > 0) filters.Armour = Get(item.Armour);
        if (item.Evasion > 0) filters.EvasionRating = Get(item.Evasion);
        if (item.EnergyShield > 0) filters.EnergyShield = Get(item.EnergyShield);

        static StatFilterValue Get(double value) => new() { Min = Math.Floor(value * SameShare) };
    }

    private List<StatFilters> GetFilters(string itemClass, BuyerWish wish, double roll, bool addsOrigins) => wish.Stats
        .Select(x => worth.GetStats(itemClass).GetValueOrDefault(StatKey.Of(x)))
        .OfType<ClassStat>()
        .SelectMany(x => GetIds(itemClass, x, addsOrigins).Select(id => new StatFilters { Id = id, Value = new StatFilterValue { Min = GetMinimum(x.Top * roll) } }))
        .ToList();

    private List<StatFilters> GetSame(string itemClass, WorthLine line) => worth.GetStats(itemClass).GetValueOrDefault(line.Key) is { } stat && line.Value is { } value
        ? GetIds(itemClass, stat, true).Select(id => new StatFilters { Id = id, Value = new StatFilterValue { Min = GetMinimum(value * SameShare) } }).ToList()
        : [];

    /// <summary>
    /// Small whole numbers like levels are rounded, since one level less is another item.
    /// </summary>
    private static double GetMinimum(double value) => Math.Max(1, value < 10 ? Math.Round(value, MidpointRounding.AwayFromZero) : Math.Floor(value));

    private List<string> GetIds(string itemClass, ClassStat stat, bool addsOrigins)
    {
        var (text, ids, _) = TradeStatIds.FindOnItem(statParser, stat.Text, gameData.GetRareStats(itemClass));
        return addsOrigins && ids.Count > 0 ? TradeStatIds.AddOtherOrigins(statParser, text, ids) : ids;
    }
}
