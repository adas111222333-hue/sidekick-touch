namespace Sidekick.Builds.Models;

/// <summary>
/// A place on the character where an item goes, with every weapon set as its own slot.
/// </summary>
public enum GearSlot
{
    /// <summary>Main hand of weapon set 1.</summary>
    Weapon1,

    /// <summary>Off hand of weapon set 1 (shield, focus, quiver, second weapon).</summary>
    Offhand1,

    /// <summary>Main hand of weapon set 2.</summary>
    Weapon2,

    /// <summary>Off hand of weapon set 2.</summary>
    Offhand2,

    /// <summary>Main hand of weapon set 3, only for characters with a third set.</summary>
    Weapon3,

    /// <summary>Off hand of weapon set 3, only for characters with a third set.</summary>
    Offhand3,

    /// <summary>Helmet.</summary>
    Helmet,

    /// <summary>Body armour.</summary>
    BodyArmour,

    /// <summary>Gloves.</summary>
    Gloves,

    /// <summary>Boots.</summary>
    Boots,

    /// <summary>Amulet.</summary>
    Amulet,

    /// <summary>Left ring.</summary>
    Ring1,

    /// <summary>Right ring.</summary>
    Ring2,

    /// <summary>Third ring, only for characters with an extra ring slot.</summary>
    Ring3,

    /// <summary>Belt.</summary>
    Belt,

    /// <summary>Life flask.</summary>
    LifeFlask,

    /// <summary>Mana flask.</summary>
    ManaFlask,

    /// <summary>First charm.</summary>
    Charm1,

    /// <summary>Second charm.</summary>
    Charm2,

    /// <summary>Third charm.</summary>
    Charm3,
}
