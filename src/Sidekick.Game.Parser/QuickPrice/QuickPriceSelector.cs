using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Properties.Definitions;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Providers;
using Sidekick.Game.Providers.Languages;
using Sidekick.Game.TradeStats;

namespace Sidekick.Game.Parser.QuickPrice;

/// <summary>
/// Picks the few stats that make the price of an item, so that a price check needs no choices of the player.
/// </summary>
/// <param name="dataProvider">Reads the stats of the trade site.</param>
/// <param name="currentGameLanguage">The language of the game. What a stat is worth is looked up in English.</param>
public class QuickPriceSelector(DataProvider dataProvider, ICurrentGameLanguage currentGameLanguage)
{
    /// <summary>
    /// With more stats there is rarely any item left that has them all.
    /// </summary>
    private const int MostPicks = 4;

    private const string TotalResistance = "pseudo.pseudo_total_elemental_resistance";

    private const string TotalLife = "pseudo.pseudo_total_life";

    /// <summary>
    /// Damage of one kind has to be this much of a weapon's damage to look for that kind alone.
    /// </summary>
    private const double MostOfDamage = 0.7;

    private static readonly ItemClass[] Armours =
    [
        ItemClass.Helmet, ItemClass.BodyArmour, ItemClass.Gloves, ItemClass.Boots, ItemClass.Shield, ItemClass.Buckler, ItemClass.Focus,
    ];

    private readonly Dictionary<GameType, Dictionary<string, string>> texts = [];

    /// <summary>
    /// Whether an item can be checked without any choice of the player.
    /// </summary>
    /// <param name="item">The item.</param>
    public static bool CanSelect(Item item) => item.Definition.SupportsTrade
                                               && item.ItemClass?.IsArea() != true
                                               && item.Properties is { Unidentified: false, Rarity: Rarity.Magic or Rarity.Rare or Rarity.Unique };

    /// <summary>
    /// Whether the price should be looked up without being asked. Not when another site already has a price for it, which is there at once.
    /// </summary>
    /// <param name="item">The item.</param>
    public static bool IsNeeded(Item item) => CanSelect(item) && item.Definition is { NinjaStashItems: not { Count: > 0 }, NinjaExchangeItems: not { Count: > 0 }, ScoutItems: not { Count: > 0 } };

    /// <summary>
    /// Picks what to look for, and sets the filters to it.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">All filters of the price page.</param>
    /// <param name="judge">Says how much buyers care about a stat of this item, from its text on the item. Null for stats it doesn't know.</param>
    /// <returns>What was picked. Null when the filters are fine as they are: a unique is found by its name, and magic items have few stats.</returns>
    public async Task<QuickPriceSelection?> SelectAsync(Item item, IReadOnlyList<TradeFilter> filters, Func<string, double?>? judge = null)
    {
        if (item.Properties.Rarity != Rarity.Rare)
        {
            return null;
        }

        var all = filters.SelectMany(GetAll).ToList();
        var picks = await GetPicksAsync(item, all, judge);
        if (picks.Count == 0)
        {
            return null;
        }

        foreach (var filter in all.Where(x => x is StatFilter or PseudoFilter or DoublePropertyFilter or IntPropertyFilter))
        {
            filter.Checked = false;
        }

        // Another base with the same stats costs about the same.
        foreach (var filter in all.Where(x => x is ItemClassFilter or RarityFilter))
        {
            filter.Checked = true;
        }

        return new QuickPriceSelection(picks);
    }

    /// <summary>
    /// Says roughly how much buyers care about an item: the worth of its best stats together. The filters stay as they are.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="filters">All filters of the price page.</param>
    /// <returns>0 for nothing at all, and about 1 for each stat that everybody wants.</returns>
    public async Task<double> JudgeAsync(Item item, IReadOnlyList<TradeFilter> filters) => (await GetPicksAsync(item, filters.SelectMany(GetAll).ToList(), null)).Where(x => x.Worth >= StatWorth.Lowest).Sum(x => x.Worth);

    private static IEnumerable<TradeFilter> GetAll(TradeFilter filter) => filter is ExpandableFilter group ? group.Filters.SelectMany(GetAll) : [filter];

    private async Task<List<QuickPricePick>> GetPicksAsync(Item item, List<TradeFilter> filters, Func<string, double?>? judge)
    {
        var isWeapon = item.ItemClass?.IsWeapon() == true && item.Properties.TotalDps > 0;
        var isArmour = item.ItemClass != null && Armours.Contains(item.ItemClass.Type);
        var pseudos = filters.OfType<PseudoFilter>().ToList();
        var candidates = new List<QuickPricePick>();
        candidates.AddRange(isWeapon ? GetDamage(item, filters) : []);
        candidates.AddRange(isArmour ? GetDefences(filters) : []);
        candidates.AddRange(GetTotals(pseudos).Select(x => judge != null && JudgeTotal((PseudoFilter)x.Filter) is { } worth ? x with { Worth = worth } : x));

        var hasTotals = pseudos.Any(x => x.Stat.Id is TotalLife or TotalResistance);
        foreach (var filter in filters.OfType<StatFilter>().Where(x => x.Stat.HasTradeSupport && IsOwn(x.Stat)))
        {
            var text = await GetTextAsync(item.Game, filter.Stat);
            if (isWeapon && StatWorth.IsWeaponDamage(text) || isArmour && StatWorth.IsArmourDefence(text) || hasTotals && StatWorth.IsInTotals(text))
            {
                continue;
            }

            // A fractured stat is only worth more to somebody who crafts with it.
            filter.UsePrimaryCategory = false;
            candidates.Add(new QuickPricePick(filter, judge?.Invoke(filter.Stat.Text) ?? StatWorth.Get(text)));
        }

        var good = candidates.Where(x => x.Worth >= StatWorth.Lowest).OrderByDescending(x => x.Worth).Take(MostPicks).ToList();
        return good.Count > 0 ? good : candidates.OrderByDescending(x => x.Worth).Take(MostPicks).ToList();

        // A total is worth as much as the best stat that is in it.
        double? JudgeTotal(PseudoFilter total) => item.Stats
            .Where(x => x.Text.Contains(total.Stat.Id == TotalLife ? "maximum Life" : "Resistance", StringComparison.OrdinalIgnoreCase))
            .Select(x => judge(x.Text))
            .Max();
    }

    /// <summary>
    /// Runes can be added by anybody, and the stat of the base is on every item like it.
    /// </summary>
    private static bool IsOwn(Stat stat) => stat.Category is not (StatCategory.Rune or StatCategory.Enchant or StatCategory.Implicit or StatCategory.Skill or StatCategory.Pseudo);

    private static IEnumerable<QuickPricePick> GetDamage(Item item, List<TradeFilter> filters)
    {
        var total = item.Properties.TotalDps ?? 0;
        TradeFilter? filter = item.Properties.PhysicalDps >= total * MostOfDamage ? filters.OfType<PhysicalDpsFilter>().FirstOrDefault()
            : item.Properties.ElementalDps >= total * MostOfDamage ? filters.OfType<ElementalDpsFilter>().FirstOrDefault()
            : null;
        filter ??= filters.OfType<TotalDpsFilter>().FirstOrDefault();
        return filter == null ? [] : [new QuickPricePick(filter, 1)];
    }

    private static IEnumerable<QuickPricePick> GetDefences(List<TradeFilter> filters)
    {
        // For an armour with two kinds of defences the bigger number says enough.
        const double Worth = 0.55;
        var filter = filters.OfType<IntPropertyFilter>().Where(x => x is ArmourFilter or EvasionRatingFilter or EnergyShieldFilter).MaxBy(x => x.Value);
        return filter == null ? [] : [new QuickPricePick(filter, Worth)];
    }

    private static IEnumerable<QuickPricePick> GetTotals(List<PseudoFilter> pseudos)
    {
        foreach (var filter in pseudos)
        {
            var value = filter.Stat.Value;
            switch (filter.Stat.Id)
            {
                case TotalLife when value > 0:
                    // A low roll is on every second item.
                    yield return new QuickPricePick(filter, value >= 70 ? 0.9 : value >= 40 ? 0.7 : 0.3);
                    break;
                case TotalResistance when value > 0:
                    yield return new QuickPricePick(filter, Math.Min(0.9, 0.4 + value / 150));
                    break;
            }
        }
    }

    /// <summary>
    /// Gets the English text of a stat, the way the trade site writes it.
    /// </summary>
    private async Task<string> GetTextAsync(GameType game, Stat stat)
    {
        if (!texts.TryGetValue(game, out var known))
        {
            var definitions = await dataProvider.Read<List<TradeStatDefinition>>(game, GameDataType.TradeStats, currentGameLanguage.InvariantLanguage);
            texts[game] = known = definitions.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First().Text);
        }

        return stat.Definitions.SelectMany(x => x.TradeIds ?? []).Select(x => known.GetValueOrDefault(x)).FirstOrDefault(x => x != null) ?? stat.Text;
    }
}
