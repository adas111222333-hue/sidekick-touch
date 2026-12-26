namespace Sidekick.Builds.Models;

/// <summary>
/// The weapon sets something is used with. A flags enum, because the game lets a skill use one set, or several.
/// The third set only exists for characters that get "an additional Weapon Set" (Master at Arms).
/// </summary>
[Flags]
public enum WeaponSets
{
    /// <summary>The guide doesn't say, or it doesn't matter (e.g. a spirit gem that is always on).</summary>
    None = 0,

    /// <summary>Weapon set 1 (I in the game).</summary>
    Set1 = 1,

    /// <summary>Weapon set 2 (II in the game).</summary>
    Set2 = 2,

    /// <summary>Weapon set 3 (III in the game).</summary>
    Set3 = 4,

    /// <summary>Both normal weapon sets.</summary>
    Both = Set1 | Set2,
}
