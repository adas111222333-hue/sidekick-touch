namespace Sidekick.Modules.Items.Shop.Prices;

/// <summary>
/// A kind of items that poe.ninja has prices for.
/// </summary>
/// <param name="Type">The name poe.ninja uses.</param>
/// <param name="Label">The name for the player.</param>
/// <param name="IsExchange">Whether it is traded at the Currency Exchange of the game. Everything else is sold as single items.</param>
public sealed record MarketCategory(string Type, string Label, bool IsExchange)
{
    /// <summary>
    /// The kinds of Path of Exile 2, those most players look for first.
    /// </summary>
    public static IReadOnlyList<MarketCategory> All { get; } =
    [
        new("Currency", "Currency", true),
        new("LineageSupportGems", "Lineage gems", true),
        new("UncutGems", "Uncut gems", true),
        new("Runes", "Runes", true),
        new("SoulCores", "Soul cores", true),
        new("Idols", "Idols", true),
        new("Essences", "Essences", true),
        new("Ritual", "Omens", true),
        new("Breach", "Catalysts", true),
        new("Delirium", "Emotions", true),
        new("Abyss", "Abyss", true),
        new("Expedition", "Expedition", true),
        new("Verisium", "Verisium", true),
        new("Fragments", "Fragments", true),
        new("UniqueWeapons", "Unique weapons", false),
        new("UniqueArmours", "Unique armour", false),
        new("UniqueAccessories", "Unique jewellery", false),
        new("UniqueJewels", "Unique jewels", false),
        new("UniqueCharms", "Unique charms", false),
        new("UniqueFlasks", "Unique flasks", false),
        new("UniqueTablets", "Unique tablets", false),
        new("UniqueSanctumRelics", "Unique relics", false),
        new("PrecursorTablets", "Tablets", false),
    ];

    /// <summary>
    /// Finds a kind by the name of poe.ninja. New ones that aren't in the list still work.
    /// </summary>
    /// <param name="type">The name poe.ninja uses.</param>
    /// <param name="isExchange">Whether it is traded at the Currency Exchange.</param>
    public static MarketCategory Get(string type, bool isExchange) => All.FirstOrDefault(x => x.Type == type) ?? new MarketCategory(type, type, isExchange);
}
