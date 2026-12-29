using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Everything the deal finder can look for.
/// </summary>
internal static class DealHunts
{
    /// <summary>
    /// Whole piles of cheap goods aren't sold together.
    /// </summary>
    private const decimal LeastGoodsPrice = 15;

    /// <summary>
    /// How many times the money of the player a unique may cost usually. More expensive ones are hardly ever listed for so little.
    /// </summary>
    private const decimal MostUniquePrice = 2.5m;

    /// <summary>
    /// With fewer on sale, the usual price is only a guess.
    /// </summary>
    private const int FewListed = 6;

    private static readonly string[] UniqueTypes = ["UniqueAccessories", "UniqueArmours", "UniqueWeapons", "UniqueJewels", "UniqueCharms"];

    private static readonly string[] GoodsTypes = ["LineageSupportGems", "Ritual", "Runes", "SoulCores", "Idols", "Abyss", "Expedition", "Verisium", "Fragments"];

    /// <summary>
    /// The classes of rare items, those that sell the best first.
    /// </summary>
    private static readonly (DealKind Kind, string[] Classes)[] Classes =
    [
        (DealKind.Jewellery, ["Rings", "Amulets", "Belts"]),
        (DealKind.Armour, ["Boots", "Body Armours", "Gloves", "Helmets", "Foci", "Quivers", "Bucklers", "Tower Shields", "Crest Shields", "Targes"]),
        (DealKind.Weapons, ["Wands", "Staves", "Bows", "Quarterstaves", "Spears", "Daggers", "Crossbows", "Sceptres", "Two Hand Maces", "One Hand Maces", "Talismans", "Claws", "One Hand Swords", "Two Hand Swords", "Flails", "One Hand Axes", "Two Hand Axes", "Traps"]),
        (DealKind.Jewels, ["Jewels"]),
        (DealKind.Tablets, [KnownStats.Tablets]),
    ];

    /// <summary>
    /// Gets everything for rare items.
    /// </summary>
    public static IReadOnlyList<DealHunt> Rares { get; } = Classes
        .SelectMany(x => x.Classes.Select(y => (x.Kind, Class: y)))
        .SelectMany(x => WantedItems.Uses.Where(y => y.Classes.Contains(x.Class)).Select(y => new DealHunt($"{x.Class}|{y.Buyers}", x.Kind, $"{x.Class.ToLowerInvariant()} for {y.Buyers}", x.Class, y)))
        .ToList();

    /// <summary>
    /// Gets the kinds of uniques on poe.ninja.
    /// </summary>
    public static IEnumerable<MarketCategory> UniqueCategories => MarketCategory.All.Where(x => UniqueTypes.Contains(x.Type));

    /// <summary>
    /// Gets the kinds of goods with a price of their own.
    /// </summary>
    public static IEnumerable<MarketCategory> GoodsCategories => MarketCategory.All.Where(x => GoodsTypes.Contains(x.Type));

    /// <summary>
    /// Gets the goods that can be a deal for this money, those that are traded the most first.
    /// </summary>
    /// <param name="entries">All goods with their usual prices.</param>
    /// <param name="goal">What the player has and wants.</param>
    public static IReadOnlyList<DealHunt> GetGoods(IEnumerable<MarketEntry> entries, DealGoal goal) => entries
        .Where(x => x.Price >= LeastGoodsPrice && x.Price <= goal.Budget * MostUniquePrice && x.Traded is not (null or 0))
        .DistinctBy(x => x.Name)
        .OrderByDescending(x => x.Traded * x.Price)
        .Select(x => new DealHunt($"goods|{x.Name}", DealKind.Goods, x.Name, string.Empty, null, x))
        .ToList();

    /// <summary>
    /// Gets the uniques that can be a deal for this money.
    /// </summary>
    /// <param name="entries">All uniques with their usual prices.</param>
    /// <param name="goal">What the player has and wants.</param>
    public static IReadOnlyList<DealHunt> GetUniques(IEnumerable<MarketEntry> entries, DealGoal goal) => entries
        .Where(x => x is { IsCorrupted: false, Price: { } price } && price > goal.Least && price <= goal.Budget * MostUniquePrice && x.Listed is null or >= FewListed)
        .GroupBy(x => x.Name)

        // The same unique can have variants with other prices. The search finds all of them, so the cheapest one is the honest price.
        .Select(x => x.MinBy(y => y.Price)!)
        .OrderByDescending(x => x.Listed ?? 0)
        .Select(x => new DealHunt($"unique|{x.Name}", DealKind.Uniques, x.Name, string.Empty, null, x))
        .ToList();

    /// <summary>
    /// Gets the searches for all new uniques at once.
    /// </summary>
    public static IReadOnlyList<DealHunt> NewUniques { get; } = new[] { ("accessory", "jewellery"), ("armour", "armour"), ("weapon", "weapons"), ("jewel", "jewels") }
        .Select(x => new DealHunt($"new|{x.Item1}", DealKind.Uniques, $"unique {x.Item2}", string.Empty, null) { IsNew = true, Category = x.Item1 })
        .ToList();

    /// <summary>
    /// Gets the searches for the new rare items of a class, whoever wants them.
    /// </summary>
    public static IReadOnlyList<DealHunt> NewRares { get; } = Classes
        .SelectMany(x => x.Classes.Select(y => new DealHunt($"new|{y}", x.Kind, y.ToLowerInvariant(), y, null) { IsNew = true }))
        .ToList();
}
