namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// The kinds of items the player can look for deals in.
/// </summary>
public enum DealKind
{
    /// <summary>
    /// Everything held in a hand to hit or to cast.
    /// </summary>
    Weapons = 0,

    /// <summary>
    /// Armour, shields, foci and quivers.
    /// </summary>
    Armour = 1,

    /// <summary>
    /// Rings, amulets and belts.
    /// </summary>
    Jewellery = 2,

    /// <summary>
    /// Jewels for the passive tree.
    /// </summary>
    Jewels = 3,

    /// <summary>
    /// Uniques, which have a usual price.
    /// </summary>
    Uniques = 4,

    /// <summary>
    /// Tablets for maps.
    /// </summary>
    Tablets = 5,

    /// <summary>
    /// Runes, soul cores, omens and support gems: things that are the same whoever sells them.
    /// </summary>
    Goods = 6,
}
