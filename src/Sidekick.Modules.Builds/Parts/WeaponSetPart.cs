namespace Sidekick.Modules.Builds.Parts;

/// <summary>
/// A part of the check of the weapon sets. Each is only on the page where it can be fixed.
/// </summary>
public enum WeaponSetPart
{
    /// <summary>
    /// The passives, on the page of the tree.
    /// </summary>
    Passives = 0,

    /// <summary>
    /// The skills that belong to one set, on the page of the skills.
    /// </summary>
    Skills = 1,

    /// <summary>
    /// The weapons, on the page of the gear.
    /// </summary>
    Weapons = 2,
}
