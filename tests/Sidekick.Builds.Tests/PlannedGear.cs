using Sidekick.Builds.Models;

namespace Sidekick.Builds.Tests;

/// <summary>
/// Rare items as the game copies them, which a level 80 character could buy.
/// </summary>
internal static class PlannedGear
{
    public static Dictionary<GearSlot, string> Daggers => new(Armour)
    {
        [GearSlot.Weapon1] = Dagger,
        [GearSlot.Offhand1] = Dagger,
        [GearSlot.Weapon2] = Dagger,
        [GearSlot.Offhand2] = Dagger,
    };

    public static Dictionary<GearSlot, string> Bow => new(Armour)
    {
        [GearSlot.Weapon1] = Warbow,
        [GearSlot.Offhand1] = Quiver,
    };

    public static string Dagger => Item("Daggers", "Cinquedea", ["Extracts an additional Impale on Hit"], "Adds 17 to 34 Physical Damage", "132% increased Physical Damage", "+3 to Level of all Attack Skills", "18% increased Attack Speed");

    public static string Warbow => Item("Bows", "Warmonger Bow", [], "Adds 22 to 41 Physical Damage", "128% increased Physical Damage", "Adds 5 to 160 Lightning Damage", "16% increased Attack Speed", "+3 to Level of all Projectile Skills");

    public static string Quiver => Item("Quivers", "Visceral Quiver", ["25% increased Critical Hit Chance for Attacks"], "Adds 9 to 16 Physical Damage to Attacks", "34% increased Damage with Bow Skills", "9% increased Attack Speed");

    public static string Jacket(int evasion) => Item("Body Armours", "Reckoner Jacket", [], $"+{evasion} to Evasion Rating", "82% increased Evasion and Energy Shield", "+91 to maximum Life", "+38% to Fire Resistance", "+35% to Cold Resistance");

    public static string Ring(int fire) => Item("Rings", "Ruby Ring", ["+25% to Fire Resistance"], "+72 to maximum Life", $"+{fire}% to Fire Resistance", "+33% to Lightning Resistance");

    private static Dictionary<GearSlot, string> Armour => new()
    {
        [GearSlot.Helmet] = Item("Helmets", "Jade Tiara", [], "+68 to maximum Energy Shield", "61% increased Energy Shield", "+84 to maximum Life", "+36% to Lightning Resistance", "+24 to Intelligence"),
        [GearSlot.BodyArmour] = Jacket(84),
        [GearSlot.Gloves] = Item("Gloves", "Grand Manchettes", [], "+77 to maximum Life", "Adds 5 to 9 Physical Damage to Attacks", "+34% to Cold Resistance", "11% increased Attack Speed"),
        [GearSlot.Boots] = Item("Boots", "Daggerfoot Shoes", [], "30% increased Movement Speed", "+71 to maximum Life", "+33% to Fire Resistance", "+37% to Lightning Resistance"),
        [GearSlot.Amulet] = Item("Amulets", "Jade Amulet", ["+13 to Dexterity"], "+81 to maximum Life", "+42 to Spirit", "+2 to Level of all Projectile Skills", "28% increased Critical Damage Bonus"),
        [GearSlot.Ring1] = Ring(20),
        [GearSlot.Ring2] = Item("Rings", "Sapphire Ring", ["+27% to Cold Resistance"], "Adds 6 to 11 Physical Damage to Attacks", "+66 to maximum Life", "+31% to Cold Resistance", "+17% to Chaos Resistance"),
        [GearSlot.Belt] = Item("Belts", "Heavy Belt", ["25% increased Stun Threshold"], "+93 to maximum Life", "+29% to Fire Resistance", "+34% to Lightning Resistance"),
    };

    private static string Item(string itemClass, string baseType, string[] implicits, params string[] stats) => string.Join('\n', (string[])
    [
        $"Item Class: {itemClass}",
        "Rarity: Rare",
        "Test Bane",
        baseType,
        "--------",
        "Item Level: 80",
        .. implicits.Length > 0 ? ["--------", .. implicits.Select(x => x + " (implicit)")] : Array.Empty<string>(),
        "--------",
        .. stats,
    ]);
}
