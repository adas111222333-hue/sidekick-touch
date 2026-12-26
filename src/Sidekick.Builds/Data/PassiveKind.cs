namespace Sidekick.Builds.Data;

/// <summary>
/// The kind of a passive, for icons and sizes in the tree.
/// </summary>
public enum PassiveKind
{
    /// <summary>A small passive.</summary>
    Small,

    /// <summary>A travel node where the player picks strength, dexterity or intelligence.</summary>
    Attribute,

    /// <summary>A notable.</summary>
    Notable,

    /// <summary>A keystone.</summary>
    Keystone,

    /// <summary>A jewel socket.</summary>
    JewelSocket,

    /// <summary>Where a class starts. It costs nothing.</summary>
    ClassStart,

    /// <summary>Where an ascendancy starts. It costs nothing.</summary>
    AscendancyStart,

    /// <summary>A small ascendancy passive.</summary>
    AscendancySmall,

    /// <summary>An ascendancy notable.</summary>
    AscendancyNotable,
}
