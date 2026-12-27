namespace Sidekick.Builds.Advice;

/// <summary>
/// What kind of thing a wanted item is.
/// </summary>
public enum WantedKind
{
    /// <summary>Weapons, armour, jewellery and belts.</summary>
    Gear,

    /// <summary>A life or mana flask.</summary>
    Flask,

    /// <summary>A charm.</summary>
    Charm,

    /// <summary>A jewel in the passive tree.</summary>
    Jewel,

    /// <summary>A gem that can't be cut, like a lineage support. It only drops or is bought.</summary>
    Gem,
}
