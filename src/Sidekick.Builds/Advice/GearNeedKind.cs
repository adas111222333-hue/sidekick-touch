namespace Sidekick.Builds.Advice;

/// <summary>
/// Something about an item that a build stops working without. The kind of weapon isn't one of them, since nobody can do without that.
/// </summary>
public enum GearNeedKind
{
    /// <summary>The stat or skill that comes with the base type of the guide, e.g. "Grants Skill: Firebolt".</summary>
    Base,

    /// <summary>Armour, evasion or energy shield, whichever the passives make better.</summary>
    Defence,

    /// <summary>The spirit that keeps persistent skills on.</summary>
    Spirit,
}
