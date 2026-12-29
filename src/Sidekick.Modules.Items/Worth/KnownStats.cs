namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// The best rolls of stats that the game data has no ranges for: tablets, and jewels that change the passives around them.
/// </summary>
internal static class KnownStats
{
    /// <summary>
    /// The item class of tablets.
    /// </summary>
    public const string Tablets = "Tablet";

    /// <summary>
    /// The start of the stats of jewels with a radius.
    /// </summary>
    public const string Radius = "Notable Passive Skills in Radius also grant ";

    private static readonly Dictionary<string, (string Text, double Top)[]> All = new(StringComparer.OrdinalIgnoreCase)
    {
        [Tablets] =
        [
            ("Map has # additional random Modifier", 1),
            ("Map has # additional random Modifiers", 2),
            ("Map has #% increased number of Rare Monsters", 35),
            ("Map has #% increased Monster Rarity", 20),
            ("Monsters have #% increased Effectiveness", 15),
            ("#% increased Rarity of Items found in Map", 12),
            ("#% increased Pack Size in Map", 7),
            ("Map is inhabited by # additional Rogue Exile", 1),
            ("#% increased Quantity of Waystones found in Map", 40),
            ("Ritual Altars in Map allow rerolling Favours an additional time", 1),
            ("Ritual Altars in Map allow rerolling Favours # additional times", 3),
            ("Ritual Favours in Map have #% increased chance to be Omens", 70),
            ("Monsters Sacrificed at Ritual Altars in Map grant #% increased Tribute", 30),
            ("Favours Rerolled at Ritual Altars in Map have #% chance to cost no Tribute", 6),
            ("Expeditions have #% Surpassing chance to contain an additional Verisium Remnant", 40),
            ("Verisium Remnants have #% chance to add an additional Runic Modifier in Map", 35),
            ("#% increased Quantity of Expedition Logbooks dropped by Runic Monsters in Map", 25),
            ("Map contains #% increased number of Runic Monster Markers", 25),
            ("Map has #% chance to contain four additional Abysses", 40),
            ("Map contains an additional Abyss", 1),
            ("Abysses in Map have #% increased chance to lead to an Abyssal Depths", 20),
            ("# additional Rare Monsters are spawned from Abysses in Map", 3),
            ("#% increased chance for Desecrated Currency from Abysses in Map", 30),
            ("Unstable Breaches in Map spawn an additional Rare Monster when Stabilised", 1),
            ("Unstable Breaches in Map spawn # additional Rare Monsters when Stabilised", 3),
            ("#% increased Quantity of Hiveblood found in Map", 60),
            ("#% increased Quantity of Wombgifts found in Map", 60),
            ("#% increased Effectiveness of Rare Breach Monsters in Map", 20),
            ("#% increased Stack size of Simulacrum Splinters found in Map", 30),
            ("Delirium Fog in Map spawns #% increased Fracturing Mirrors", 30),
            ("Delirium Encounters in Map are #% more likely to spawn Unique Bosses", 30),
            ("Delirium Monsters in Map have #% increased Pack Size", 30),
        ],
        ["Jewels"] =
        [
            (Radius + "#% increased Critical Damage Bonus", 9),
            (Radius + "#% increased Critical Damage Bonus for Attack Damage", 9),
            (Radius + "#% increased Critical Spell Damage Bonus", 9),
            (Radius + "#% increased Critical Hit Chance", 6),
            (Radius + "#% increased Critical Hit Chance for Attacks", 6),
            (Radius + "#% increased Critical Hit Chance for Spells", 6),
            (Radius + "#% increased Attack Speed", 2),
            (Radius + "#% increased Cast Speed", 2),
            (Radius + "Minions have #% increased Critical Damage Bonus", 12),
            (Radius + "Minions have #% increased Attack and Cast Speed", 2),
            (Radius + "#% faster start of Energy Shield Recharge", 7),
        ],
    };

    /// <summary>
    /// Gets the stats of a kind of item.
    /// </summary>
    /// <param name="itemClass">The item class.</param>
    public static IEnumerable<ClassStat> Get(string itemClass) => All.GetValueOrDefault(itemClass, []).Select(x => new ClassStat(x.Text, [], x.Top, x.Top));
}
