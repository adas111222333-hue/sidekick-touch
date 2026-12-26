using System.Text.RegularExpressions;

namespace Sidekick.Builds.Items;

/// <summary>
/// Makes the stats of a guide short enough to read while playing.
/// </summary>
public static partial class StatName
{
    /// <summary>
    /// Gets a stat of a guide without the signs for "any number": "+(80-99) to maximum Life" is only "Life" to look for.
    /// Exact numbers stay, since the author wrote them on purpose.
    /// </summary>
    /// <param name="text">The stat as the guide has it.</param>
    public static string Get(string text)
    {
        var name = PlaceholderExpression().Replace(text, string.Empty);
        name = FillerExpression().Replace(name.Trim(), string.Empty).Trim();
        return name.Length == 0 ? text : char.ToUpperInvariant(name[0]) + name[1..];
    }

    [GeneratedRegex(@"[+-]?(#|\([\d.]+\s*[-–]\s*[\d.]+\))%?")]
    private static partial Regex PlaceholderExpression();

    [GeneratedRegex(@"^(Adds\s+to\s+|(to\s+)?maximum\s+|to\s+|increased\s+)", RegexOptions.IgnoreCase)]
    private static partial Regex FillerExpression();
}
