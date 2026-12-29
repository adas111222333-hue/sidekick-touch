using System.Globalization;
using System.Text.RegularExpressions;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// About what a good item has of a stat. Rough on purpose: it only makes stats comparable, and says from where on a stat is worth looking for.
/// </summary>
internal static partial class UsualStatValues
{
    private const double Unknown = 25;

    /// <summary>
    /// The first match counts.
    /// </summary>
    private static readonly (Regex Text, double Value)[] Values =
    [
        (Create("to level of"), 2),
        (Create("chaos resistance"), 18),
        (Create("maximum .*resistance"), 2),
        (Create("resistance"), 32),
        (Create("to maximum life"), 90),
        (Create("to maximum mana"), 100),
        (Create("to maximum energy shield"), 50),
        (Create("to spirit"), 40),
        (Create("movement speed"), 28),
        (Create("(attack|cast) speed"), 15),
        (Create("rarity of items"), 16),
        (Create("to critical hit chance"), 3),
        (Create("critical hit chance"), 28),
        (Create("to critical damage bonus"), 20),
        (Create("critical"), 28),
        (Create("accuracy rating$"), 250),
        (Create("to (strength|dexterity|intelligence)"), 28),
        (Create("to all attributes"), 15),
        (Create("adds .* to attacks"), 18),
        (Create("^adds"), 45),
        (Create("as extra"), 20),
        (Create("maximum (life|mana|energy shield)"), 7),
        (Create("spell damage|physical damage|elemental damage"), 80),
        (Create("armour|evasion|energy shield"), 70),
    ];

    /// <summary>
    /// Gets what a good item has.
    /// </summary>
    /// <param name="text">The stat in English.</param>
    public static double Get(string text) => Values.Where(x => x.Text.IsMatch(text)).Select(x => (double?)x.Value).FirstOrDefault() ?? Unknown;

    /// <summary>
    /// Gets what a good item has, but not more than the item of the guide. That one is good enough, and asking for more finds nothing.
    /// </summary>
    /// <param name="text">The stat in English.</param>
    /// <param name="ofGuide">The stat with the numbers of the guide.</param>
    /// <param name="usual">What a good item has.</param>
    public static double Limit(string text, string ofGuide, double usual)
    {
        var numbers = NumberExpression().Matches(ofGuide).Select(x => double.Parse(x.Value, CultureInfo.InvariantCulture)).ToList();
        if (numbers.Count == 0 || numbers.Average() <= 0) return usual;

        // "Adds 16 to 28 Physical Damage" is 22 for the trade site.
        var value = numbers.Average();
        return usual != Unknown || Values.Any(x => x.Text.IsMatch(text)) ? Math.Min(value, usual) : value;
    }

    [GeneratedRegex(@"\d+(?:\.\d+)?")]
    private static partial Regex NumberExpression();

    private static Regex Create(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
