using System.Text.RegularExpressions;
using Sidekick.Game.Parser;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Stats;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Finds the ids the trade site uses for the stats of a guide.
/// </summary>
internal static partial class TradeStatIds
{
    /// <summary>
    /// Finds the ids of a stat a guide wants. Guides leave its numbers open, but only a stat with numbers is recognized.
    /// </summary>
    /// <param name="parser">Knows all stats.</param>
    /// <param name="text">The stat as the guide writes it.</param>
    public static List<string> Find(StatParser parser, string text)
    {
        const string AnyNumber = "10";
        var ids = GetExplicit(parser.ParseInvariant(StatCategory.Explicit, NumberExpression().Replace(text, AnyNumber))?.Definitions ?? []);
        return ids.Count > 0 ? ids : GetExplicit(parser.FindInvariant(OpenNumbers(text)));
    }

    /// <summary>
    /// Gets the ids of stats that an item has on its own, and not from a rune or its base.
    /// </summary>
    /// <param name="definitions">The stats.</param>
    public static List<string> GetExplicit(IEnumerable<StatDefinition> definitions) => definitions
        .SelectMany(x => x.TradeIds ?? [])
        .Where(x => x.GetStatCategory() == StatCategory.Explicit && !x.Contains('#'))
        .Distinct()
        .ToList();

    /// <summary>
    /// Replaces the numbers of a stat with the sign for any number.
    /// </summary>
    /// <param name="text">The stat.</param>
    public static string OpenNumbers(string text) => NumberExpression().Replace(text, "#");

    [GeneratedRegex(@"#|\([\d.]+\s*[-–]\s*[\d.]+\)|\d+(\.\d+)?")]
    private static partial Regex NumberExpression();
}
