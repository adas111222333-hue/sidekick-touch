namespace Sidekick.Builds.Data;

/// <summary>
/// Says if a skill can be used with the weapons of a set. The game data names the weapons in the words of the game, e.g. "Spear, Bow" or "Any Martial Weapon".
/// </summary>
internal static class WeaponFit
{
    private static readonly HashSet<string> Shields = ["Tower Shields", "Crest Shields", "Targes", "Bucklers"];

    private static readonly HashSet<string> NoMartialWeapons = ["Wands", "Staves", "Sceptres", "Foci", "Quivers", "Tower Shields", "Crest Shields", "Targes", "Bucklers", "Traps"];

    private static readonly HashSet<string> RangedWeapons = ["Bows", "Crossbows"];

    /// <summary>True when the skill works with these weapons, false when it doesn't, null when it can't be said.</summary>
    /// <param name="gem">The skill.</param>
    /// <param name="mainHand">Item class in the main hand, or null when it isn't known.</param>
    /// <param name="offHand">Item class in the off hand, or null when it is empty or isn't known.</param>
    public static bool? Fits(GemInfo gem, string? mainHand, string? offHand)
    {
        if (gem.Weapons.Count == 0) return true;
        if (mainHand == null && offHand == null) return null;

        var hands = new[] { mainHand, offHand }.OfType<string>().ToList();
        var results = gem.Weapons.Select(x => Fits(x, hands)).ToList();
        return results.Contains(true) ? true : results.Contains(null) ? null : false;
    }

    private static bool? Fits(string weapon, List<string> hands)
    {
        switch (weapon)
        {
            case "Any Martial Weapon":
            case "Any Martial Weapon or Unarmed":
                return hands.Any(IsMartial);
            case "Any Melee Martial Weapon":
            case "Any Melee Martial Weapon or Unarmed":
                return hands.Any(x => IsMartial(x) && !RangedWeapons.Contains(x));
            case "Any non-Talisman Martial Weapon":
                return hands.Any(x => IsMartial(x) && x != "Talismans");
            case "Any non-Talisman Melee Martial Weapon":
                return hands.Any(x => IsMartial(x) && x != "Talismans" && !RangedWeapons.Contains(x));
            case "Any Shield":
                return hands.Any(Shields.Contains);
            case "Armoured Shield":
                return hands.Any(x => x is "Tower Shields" or "Crest Shields" or "Targes");
            case "Unarmed":
                // Gloves can make a character fight without a weapon, that isn't visible here.
                return null;
            case "Dual Swords":
                return hands.Count == 2 ? hands.All(x => x == "One Hand Swords") : null;
        }

        var itemClass = weapon switch
        {
            "Quarterstaff" => "Quarterstaves",
            "Staff" => "Staves",
            "Focus" => "Foci",
            _ => weapon + "s",
        };
        if (hands.Contains(itemClass)) return true;

        // Rare combinations such as "Dagger & Parrying Shield" are not worth a wrong answer.
        return weapon.Contains('&') || weapon.StartsWith("Dual ", StringComparison.Ordinal) ? null : false;
    }

    private static bool IsMartial(string itemClass) => !NoMartialWeapons.Contains(itemClass);
}
