namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// What counts when an item has more than one of the stats of a wish.
/// </summary>
internal enum WishSum
{
    /// <summary>
    /// Only the best one. Fire damage and cold damage on one ring don't help the same character.
    /// </summary>
    Best = 0,

    /// <summary>
    /// The first one adds to the best of the others: levels of all spells help the fire spells too.
    /// </summary>
    Levels = 1,

    /// <summary>
    /// All damage per second.
    /// </summary>
    AllDamage = 2,

    /// <summary>
    /// The physical damage per second.
    /// </summary>
    PhysicalDamage = 3,

    /// <summary>
    /// The elemental damage per second.
    /// </summary>
    ElementalDamage = 4,

    /// <summary>
    /// Armour, evasion and energy shield, each against the best base that has it.
    /// </summary>
    Defences = 5,
}
