namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// The parts of a shopping list, in the order they are shown.
/// </summary>
public enum ShoppingKind
{
    /// <summary>
    /// Weapons, armour and jewellery.
    /// </summary>
    Gear,

    /// <summary>
    /// Lineage supports, which can't be cut.
    /// </summary>
    Lineage,

    /// <summary>
    /// Jewels for the passive tree.
    /// </summary>
    Jewel,

    /// <summary>
    /// Runes, soul cores and idols.
    /// </summary>
    Rune,

    /// <summary>
    /// Emotions to anoint an amulet.
    /// </summary>
    Emotion,

    /// <summary>
    /// Flasks and charms.
    /// </summary>
    Flask,

    /// <summary>
    /// Uncut gems for the skills and supports.
    /// </summary>
    Uncut,
}
