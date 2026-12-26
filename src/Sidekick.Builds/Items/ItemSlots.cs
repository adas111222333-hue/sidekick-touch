using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// Which item classes go into which slots.
/// </summary>
internal static class ItemSlots
{
    private static readonly HashSet<string> OneHandWeapons = new(StringComparer.OrdinalIgnoreCase)
    {
        "Claws", "Daggers", "One Hand Axes", "One Hand Maces", "One Hand Swords", "Flails", "Sceptres", "Wands", "Traps", "Spears",
    };

    private static readonly HashSet<string> TwoHandWeapons = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bows", "Crossbows", "Quarterstaves", "Staves", "Talismans", "Two Hand Axes", "Two Hand Maces", "Two Hand Swords",
    };

    private static readonly HashSet<string> OffHands = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shields", "Tower Shields", "Crest Shields", "Targes", "Bucklers", "Foci", "Quivers",
    };

    private static readonly GearSlot[] MainHandSlots = [GearSlot.Weapon1, GearSlot.Weapon2, GearSlot.Weapon3];

    private static readonly GearSlot[] OffHandSlots = [GearSlot.Offhand1, GearSlot.Offhand2, GearSlot.Offhand3];

    /// <summary>All slots an item class fits in, the usual ones first.</summary>
    /// <param name="itemClass">The item class in English.</param>
    public static IReadOnlyList<GearSlot> Get(string itemClass)
    {
        if (TwoHandWeapons.Contains(itemClass)) return MainHandSlots;
        if (OneHandWeapons.Contains(itemClass)) return [.. MainHandSlots, .. OffHandSlots];
        if (OffHands.Contains(itemClass)) return OffHandSlots;

        return itemClass switch
        {
            "Helmets" => [GearSlot.Helmet],
            "Body Armours" => [GearSlot.BodyArmour],
            "Gloves" => [GearSlot.Gloves],
            "Boots" => [GearSlot.Boots],
            "Belts" => [GearSlot.Belt],
            "Amulets" => [GearSlot.Amulet],
            "Rings" => [GearSlot.Ring1, GearSlot.Ring2, GearSlot.Ring3],
            "Life Flasks" => [GearSlot.LifeFlask],
            "Mana Flasks" => [GearSlot.ManaFlask],
            "Charms" => [GearSlot.Charm1, GearSlot.Charm2, GearSlot.Charm3],
            _ => [],
        };
    }

    /// <summary>True for weapons that need both hands.</summary>
    /// <param name="itemClass">The item class in English.</param>
    public static bool IsTwoHanded(string itemClass) => TwoHandWeapons.Contains(itemClass);

    /// <summary>True for slots only a few characters have.</summary>
    /// <param name="slot">The slot.</param>
    public static bool IsSpecial(GearSlot slot) => slot is GearSlot.Weapon3 or GearSlot.Offhand3 or GearSlot.Ring3;
}
