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
    /// Finds the ids of the stats or the skill that come with a base type.
    /// </summary>
    /// <param name="parser">Knows all stats.</param>
    /// <param name="lines">The lines on the item. A long stat can have two.</param>
    /// <returns>The ids for each stat, or null when the trade site doesn't know one of them.</returns>
    public static List<List<string>>? FindOnBase(StatParser parser, IReadOnlyList<string> lines)
    {
        var result = new List<List<string>>();
        for (var i = 0; i < lines.Count; i++)
        {
            var ids = Get(lines[i]);
            if (ids.Count == 0 && i + 1 < lines.Count)
            {
                ids = Get($"{lines[i]}\n{lines[i + 1]}");
                i++;
            }

            if (ids.Count == 0) return null;

            result.Add(ids);
        }

        return result;

        // "Fires 1 additional Arrow" is "Fires an additional Arrow" for some, so the pattern is asked when the text isn't found.
        List<string> Get(string text)
        {
            var found = GetIds(parser.FindInvariant(OpenNumbers(text)));
            return found.Count > 0 ? found : GetIds(parser.ParseInvariant(StatCategory.Implicit, NumberExpression().Replace(text, "10"))?.Definitions ?? []);
        }

        static List<string> GetIds(IEnumerable<StatDefinition> definitions) => definitions
            .SelectMany(x => x.TradeIds ?? [])
            .Where(x => x.GetStatCategory() is StatCategory.Implicit or StatCategory.Skill && !x.Contains('#'))
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Finds the ids of a stat, no matter if it comes with the base or not.
    /// </summary>
    /// <param name="parser">Knows all stats.</param>
    /// <param name="text">The stat with # for its numbers.</param>
    public static List<string> FindAnywhere(StatParser parser, string text) => parser.FindInvariant(text)
        .SelectMany(x => x.TradeIds ?? [])
        .Where(x => x.GetStatCategory() is StatCategory.Implicit or StatCategory.Explicit)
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
