using System.Globalization;
using System.Text.RegularExpressions;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Takes the line of a stat apart, to find the same stat on another item.
/// </summary>
internal static partial class StatLine
{
    /// <summary>
    /// Gets a stat without its numbers: "+94(85-99) to maximum Life" and "+74 to maximum Life" are both "# to maximum Life".
    /// </summary>
    /// <param name="line">The line on an item.</param>
    public static string GetPlain(string line) => SpaceExpression().Replace(NumberExpression().Replace(MarkExpression().Replace(RangeExpression().Replace(line, string.Empty), string.Empty), "#"), " ").Trim();

    /// <summary>
    /// Gets the number of a stat, the average when there are two, or null when there is none.
    /// </summary>
    /// <param name="line">The line on an item.</param>
    public static double? GetValue(string line)
    {
        var numbers = NumberExpression().Matches(MarkExpression().Replace(RangeExpression().Replace(line, string.Empty), string.Empty))
            .Select(x => double.Parse(x.Value, NumberStyles.Float, CultureInfo.InvariantCulture))
            .ToList();
        return numbers.Count == 0 ? null : numbers.Average();
    }

    [GeneratedRegex(@"[+-]?\d+(\.\d+)?")]
    private static partial Regex NumberExpression();

    /// <summary>
    /// The range after a number in the detailed text: "41(36-42)% increased".
    /// </summary>
    [GeneratedRegex(@"(?<=\d)\(-?[\d.]+[-–]-?[\d.]+\)")]
    private static partial Regex RangeExpression();

    /// <summary>
    /// Marks at the end of a line: "(implicit)", "(rune)", "(crafted)".
    /// </summary>
    [GeneratedRegex(@"\s*\([a-zA-Z ]+\)\s*$")]
    private static partial Regex MarkExpression();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceExpression();
}
