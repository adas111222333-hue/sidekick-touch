using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// The names Path of Building has for the slots.
/// </summary>
internal static class PlaceNames
{
    /// <summary>
    /// All of them.
    /// </summary>
    public static IReadOnlyDictionary<string, GearSlot> All { get; } = new Dictionary<string, GearSlot>(StringComparer.OrdinalIgnoreCase)
    {
        ["Weapon 1"] = GearSlot.Weapon1,
        ["Weapon 2"] = GearSlot.Offhand1,
        ["Weapon 1 Swap"] = GearSlot.Weapon2,
        ["Weapon 2 Swap"] = GearSlot.Offhand2,
        ["Weapon 1 Set 3"] = GearSlot.Weapon3,
        ["Weapon 2 Set 3"] = GearSlot.Offhand3,
        ["Helmet"] = GearSlot.Helmet,
        ["Body Armour"] = GearSlot.BodyArmour,
        ["Gloves"] = GearSlot.Gloves,
        ["Boots"] = GearSlot.Boots,
        ["Amulet"] = GearSlot.Amulet,
        ["Ring 1"] = GearSlot.Ring1,
        ["Ring 2"] = GearSlot.Ring2,
        ["Ring 3"] = GearSlot.Ring3,
        ["Belt"] = GearSlot.Belt,
        ["Flask 1"] = GearSlot.LifeFlask,
        ["Flask 2"] = GearSlot.ManaFlask,
        ["Charm 1"] = GearSlot.Charm1,
        ["Charm 2"] = GearSlot.Charm2,
        ["Charm 3"] = GearSlot.Charm3,
    };

    /// <summary>Gets the slot of a place, or null.</summary>
    /// <param name="place">The name.</param>
    public static GearSlot? Find(string place) => All.TryGetValue(place, out var slot) ? slot : null;

    /// <summary>Gets the name of a slot.</summary>
    /// <param name="slot">The slot.</param>
    public static string Get(GearSlot slot) => All.First(x => x.Value == slot).Key;
}
