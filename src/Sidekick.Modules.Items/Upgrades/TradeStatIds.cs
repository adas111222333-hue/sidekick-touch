using System.Globalization;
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
    /// Finds the ids of a stat a guide wants on one kind of item. The trade site has several critical hit chances, attack speeds and so on that
    /// read almost the same, and a dagger has another one than an amulet. With the wrong one, a search finds nothing at all.
    /// </summary>
    /// <param name="parser">Knows all stats.</param>
    /// <param name="text">The stat as the guide writes it.</param>
    /// <param name="possible">The stats this kind of item can have, by their number.</param>
    /// <returns>The stat as it is on these items, its ids, and whether these items can have it at all.</returns>
    public static (string Text, List<string> Ids, bool IsPossible) FindOnItem(StatParser parser, string text, IReadOnlyDictionary<long, string> possible)
    {
        var ids = Find(parser, text);
        if (possible.Count == 0) return (text, ids, true);

        var found = GetPossible(ids);
        if (found.Count > 0) return (text, found, true);

        var words = GetWords(text);
        var core = GetCore(words);
        foreach (var other in possible.Values.Distinct().Where(x => core.SetEquals(GetCore(GetWords(x)))).OrderBy(x => GetWords(x).Except(words).Count()))
        {
            found = GetPossible(Find(parser, other));
            if (found.Count > 0) return (other, found, true);
        }

        return (text, ids, false);

        List<string> GetPossible(List<string> all) => all.Where(x => GetNumber(x) is { } number && possible.ContainsKey(number)).ToList();
    }

    /// <summary>
    /// Adds the ids for the same stats when they came onto the item in another way, by fracturing, from the Well of Souls or from an essence.
    /// </summary>
    /// <param name="parser">Knows all stats.</param>
    /// <param name="text">The stat.</param>
    /// <param name="ids">The ids it has as a regular stat.</param>
    public static List<string> AddOtherOrigins(StatParser parser, string text, IReadOnlyList<string> ids)
    {
        var numbers = ids.Select(GetNumber).ToHashSet();
        return ids.Concat(parser.FindInvariant(OpenNumbers(text))
            .SelectMany(x => x.TradeIds ?? [])
            .Where(x => x.GetStatCategory() is StatCategory.Fractured or StatCategory.Desecrated or StatCategory.Crafted && GetNumber(x) is { } number && numbers.Contains(number)))
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Gets the numbers of stats, which are the same for all ways a stat comes onto an item.
    /// </summary>
    /// <param name="ids">The ids.</param>
    public static IEnumerable<long> GetNumbers(IEnumerable<string> ids) => ids.Select(GetNumber).OfType<long>().Distinct();

    private static long? GetNumber(string id) => IdExpression().Match(id) is { Success: true } match ? long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    private static HashSet<string> GetWords(string text) => WordExpression().Matches(text.ToLowerInvariant()).Select(x => x.Value).ToHashSet();

    /// <summary>
    /// Leaves out the words that only tell such stats apart. For everything but critical hits, spells are something else than attacks.
    /// </summary>
    private static HashSet<string> GetCore(HashSet<string> words)
    {
        var core = words.Except(DetailWords);
        if (words.Contains("critical")) core = core.Except(CriticalDetailWords);
        return core.ToHashSet();
    }

    private static readonly string[] DetailWords = ["increased", "to", "for", "with", "global", "local", "attack", "attacks"];

    private static readonly string[] CriticalDetailWords = ["spell", "spells"];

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

    [GeneratedRegex(@"stat_(\d+)")]
    private static partial Regex IdExpression();

    [GeneratedRegex("[a-z]+")]
    private static partial Regex WordExpression();
}
