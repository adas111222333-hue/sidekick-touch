using System.Globalization;
using System.Text.RegularExpressions;

namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// Makes the lines of items comparable, wherever they come from: the game writes "+45(41-45)% to Fire Resistance", the game data "+#% to Fire Resistance".
/// </summary>
internal static partial class StatKey
{
    /// <summary>
    /// Gets a line without its numbers.
    /// </summary>
    /// <param name="text">The line.</param>
    public static string Of(string text)
    {
        var key = NumberExpression().Replace(Clean(text).ToLowerInvariant(), "#").Replace("+#", "#").Replace("-#", "#").Trim();

        // Version 1.0 has new words for these. A guide or a copied text from before means the same.
        key = key.Replace("#% more spell damage", "#% increased spell damage");
        return SpellExpression().Replace(key, "$1 skills");
    }

    /// <summary>
    /// Gets the number that counts: the middle of "Adds 10 to 20", else the first one. Null when there is none.
    /// </summary>
    /// <param name="text">The line.</param>
    public static double? GetValue(string text)
    {
        var clean = Clean(text);
        var numbers = NumberExpression().Matches(clean).Select(x => double.Parse(x.Value, CultureInfo.InvariantCulture)).ToList();

        // "An additional Abyss" is the same stat as "2 additional Abysses".
        if (numbers.Count == 0) return clean.Contains(" an additional ", StringComparison.OrdinalIgnoreCase) ? 1 : null;

        return numbers.Count > 1 && RangeStatExpression().IsMatch(clean) ? (numbers[0] + numbers[1]) / 2 : numbers[0];
    }

    /// <summary>
    /// Takes the possible range and the marks of a line away.
    /// </summary>
    /// <param name="text">The line.</param>
    public static string Clean(string text) => MarkExpression().Replace(PossibleExpression().Replace(LinkExpression().Replace(text, "$1"), string.Empty), string.Empty).Replace("— Unscalable Value", string.Empty).Trim();

    [GeneratedRegex(@"\d+(\.\d+)?|#")]
    private static partial Regex NumberExpression();

    [GeneratedRegex(@"\((-?[\d.]+)[-–](-?[\d.]+)\)")]
    private static partial Regex PossibleExpression();

    [GeneratedRegex(@"\s*\((implicit|rune|enchant|crafted|fractured|desecrated|mutated|augmented)\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex MarkExpression();

    [GeneratedRegex(@"\[(?:[^\]|]*\|)?([^\]]*)\]")]
    private static partial Regex LinkExpression();

    [GeneratedRegex(@"\b\S+ to \S+ .*damage", RegexOptions.IgnoreCase)]
    private static partial Regex RangeStatExpression();

    [GeneratedRegex(@"\b(fire|cold|lightning|chaos|physical) spell skills")]
    private static partial Regex SpellExpression();
}
