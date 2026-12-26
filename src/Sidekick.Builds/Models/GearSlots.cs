namespace Sidekick.Builds.Models;

/// <summary>
/// Small helpers for <see cref="GearSlot"/>, so every caller treats the weapon sets the same way.
/// </summary>
public static class GearSlots
{
    /// <summary>All slots in the order they are shown to the player.</summary>
    public static IReadOnlyList<GearSlot> All { get; } = Enum.GetValues<GearSlot>();

    /// <summary>The weapon set the slot belongs to, or <see cref="WeaponSets.None"/> for all other gear.</summary>
    /// <param name="slot">The slot.</param>
    public static WeaponSets GetWeaponSet(this GearSlot slot) => slot switch
    {
        GearSlot.Weapon1 or GearSlot.Offhand1 => WeaponSets.Set1,
        GearSlot.Weapon2 or GearSlot.Offhand2 => WeaponSets.Set2,
        GearSlot.Weapon3 or GearSlot.Offhand3 => WeaponSets.Set3,
        _ => WeaponSets.None,
    };

    /// <summary>True for main and off hands of any weapon set.</summary>
    /// <param name="slot">The slot.</param>
    public static bool IsWeapon(this GearSlot slot) => slot.GetWeaponSet() != WeaponSets.None;

    /// <summary>True for the main hand of any weapon set.</summary>
    /// <param name="slot">The slot.</param>
    public static bool IsMainHand(this GearSlot slot) => slot is GearSlot.Weapon1 or GearSlot.Weapon2 or GearSlot.Weapon3;

    /// <summary>True for flasks and charms, which have no resistances or life to compare.</summary>
    /// <param name="slot">The slot.</param>
    public static bool IsFlaskOrCharm(this GearSlot slot) => slot is GearSlot.LifeFlask or GearSlot.ManaFlask or GearSlot.Charm1 or GearSlot.Charm2 or GearSlot.Charm3;

    /// <summary>The English name shown to the player, e.g. "Weapon (set 2)".</summary>
    /// <param name="slot">The slot.</param>
    public static string GetName(this GearSlot slot) => slot switch
    {
        GearSlot.Weapon1 => "Weapon (set 1)",
        GearSlot.Offhand1 => "Off hand (set 1)",
        GearSlot.Weapon2 => "Weapon (set 2)",
        GearSlot.Offhand2 => "Off hand (set 2)",
        GearSlot.Weapon3 => "Weapon (set 3)",
        GearSlot.Offhand3 => "Off hand (set 3)",
        GearSlot.BodyArmour => "Body armour",
        GearSlot.Ring1 => "Ring 1",
        GearSlot.Ring2 => "Ring 2",
        GearSlot.Ring3 => "Ring 3",
        GearSlot.LifeFlask => "Life flask",
        GearSlot.ManaFlask => "Mana flask",
        GearSlot.Charm1 => "Charm 1",
        GearSlot.Charm2 => "Charm 2",
        GearSlot.Charm3 => "Charm 3",
        _ => slot.ToString(),
    };
}
