using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Everything the deal finder can look for.
/// </summary>
internal static class DealHunts
{
    /// <summary>
    /// A cheap unique isn't worth the way to the seller.
    /// </summary>
    private const decimal LeastUniquePrice = 15;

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
    /// <param name="budget">The money of the player in Exalted Orbs.</param>
    public static IReadOnlyList<DealHunt> GetGoods(IEnumerable<MarketEntry> entries, decimal budget) => entries
        .Where(x => x.Price >= LeastUniquePrice && x.Price <= budget * MostUniquePrice && x.Traded is not (null or 0))
        .DistinctBy(x => x.Name)
        .OrderByDescending(x => x.Traded * x.Price)
        .Select(x => new DealHunt($"goods|{x.Name}", DealKind.Goods, x.Name, string.Empty, null, x))
        .ToList();

    /// <summary>
    /// Gets the uniques that can be a deal for this money.
    /// </summary>
    /// <param name="entries">All uniques with their usual prices.</param>
    /// <param name="budget">The money of the player in Exalted Orbs.</param>
    public static IReadOnlyList<DealHunt> GetUniques(IEnumerable<MarketEntry> entries, decimal budget) => entries
        .Where(x => x is { IsCorrupted: false, Price: { } price } && price >= LeastUniquePrice && price <= budget * MostUniquePrice && x.Listed is null or >= FewListed)
        .GroupBy(x => x.Name)

        // The same unique can have variants with other prices. The search finds all of them, so the cheapest one is the honest price.
        .Select(x => x.MinBy(y => y.Price)!)
        .OrderByDescending(x => x.Listed ?? 0)
        .Select(x => new DealHunt($"unique|{x.Name}", DealKind.Uniques, x.Name, string.Empty, null, x))
        .ToList();

    /// <summary>
    /// Chooses what to look for in a round: from each kind something, and what wasn't looked at for the longest time.
    /// </summary>
    /// <param name="hunts">Everything that can be looked for.</param>
    /// <param name="lookedAt">When each was looked for the last time.</param>
    /// <param name="count">How many fit in a round.</param>
    public static IReadOnlyList<DealHunt> Choose(IEnumerable<DealHunt> hunts, IReadOnlyDictionary<string, DateTimeOffset> lookedAt, int count)
    {
        // Two searches for the same class in a row would mostly find the same items.
        var kinds = hunts.GroupBy(x => x.Kind)
            .Select(kind => new Queue<DealHunt>(kind
                .GroupBy(x => x.ItemClass)
                .SelectMany(x => x.OrderBy(y => lookedAt.GetValueOrDefault(y.Id)).Select((y, i) => (Hunt: y, Turn: i)))
                .OrderBy(x => lookedAt.GetValueOrDefault(x.Hunt.Id))
                .ThenBy(x => x.Turn)
                .Select(x => x.Hunt)))
            .ToList();
        var result = new List<DealHunt>();
        while (result.Count < count && kinds.Any(x => x.Count > 0))
        {
            foreach (var kind in kinds)
            {
                if (result.Count < count && kind.TryDequeue(out var hunt)) result.Add(hunt);
            }
        }

        return result;
    }
}
