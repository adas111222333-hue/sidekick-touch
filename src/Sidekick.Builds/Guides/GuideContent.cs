using System.Text.RegularExpressions;

namespace Sidekick.Builds.Guides;

/// <summary>
/// Finds the things in the texts of a guide that a player uses outside of it: loot filters, and texts to search in shops.
/// </summary>
public static partial class GuideContent
{
    /// <summary>What a text is about. Authors write much of it in plain boxes, and then only the title says it.</summary>
    /// <param name="note">The text.</param>
    public static GuideTopic GetTopic(GuideNote note) => note.Topic != GuideTopic.General ? note.Topic
        : GearTitleExpression().IsMatch(note.Title) ? GuideTopic.Gear
        : PassivesTitleExpression().IsMatch(note.Title) ? GuideTopic.Passives
        : SkillsTitleExpression().IsMatch(note.Title) ? GuideTopic.Skills
        : GuideTopic.General;

    /// <summary>The search box of the game takes no longer texts.</summary>
    private const int MaximumSearch = 250;

    /// <summary>Longer lines are sentences and no names for what follows.</summary>
    private const int MaximumLabel = 60;

    /// <summary>All texts, those of a stage first.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="stage">The stage, or null for the general texts only.</param>
    public static IEnumerable<GuideNote> GetNotes(BuildGuide guide, BuildStage? stage) => [.. stage?.Notes ?? [], .. guide.Notes];

    /// <summary>The links in texts, each address once.</summary>
    /// <param name="notes">The texts.</param>
    public static IReadOnlyList<GuideLink> GetLinks(IEnumerable<GuideNote> notes) => notes
        .SelectMany(note => note.Marks.Where(x => x is { Kind: TextMarkKind.Link, Url: not null } && x.Start >= 0 && x.Start + x.Length <= note.Text.Length)
            .Select(x => new GuideLink(ToLinkLabel(note.Text.Substring(x.Start, x.Length)), x.Url!)))
        .DistinctBy(x => x.Url)
        .ToList();

    /// <summary>The links that lead to loot filters.</summary>
    /// <param name="notes">The texts.</param>
    public static IReadOnlyList<GuideLink> GetLootFilters(IEnumerable<GuideNote> notes) => GetLinks(notes).Where(x => LootFilterExpression().IsMatch(x.Url)).ToList();

    /// <summary>The texts for the search box of the game.</summary>
    /// <param name="notes">The texts.</param>
    public static IReadOnlyList<GuideSearchString> GetSearchStrings(IEnumerable<GuideNote> notes) => notes.SelectMany(FindSearchStrings).DistinctBy(x => x.Text).ToList();

    private static IEnumerable<GuideSearchString> FindSearchStrings(GuideNote note)
    {
        var before = note.Title;
        foreach (var line in note.Text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            // Editors make nice quotes out of the straight ones, and the game doesn't understand those.
            var text = QuoteExpression().Replace(line, "\"");
            var found = QuotedExpression().Matches(text).Where(x => IsSearch(x.Value)).Select(x => (x.Index, Text: x.Value.Trim())).ToList();
            if (found.Count == 0 && GetWithoutQuotes(text) is { } bare) found.Add((text.IndexOf(bare, StringComparison.Ordinal), $"\"{bare}\""));

            foreach (var (index, search) in found.Where(x => x.Text.Length <= MaximumSearch))
            {
                var label = ToLabel(text[..index]);
                yield return new GuideSearchString(label.Length is > 2 and <= MaximumLabel ? label : before, search);
            }

            if (found.Count == 0 && ToLabel(text) is { Length: > 2 and <= MaximumLabel } heading) before = heading;
        }
    }

    private static string ToLabel(string text) => text.Trim().TrimStart('-', '◦', ' ').TrimEnd(':', '-', ' ');

    /// <summary>
    /// Authors decorate their links, like "////// LOOT FILTER //////".
    /// </summary>
    private static string ToLinkLabel(string text) => text.Trim().Trim('/', '-', '=', '*', '|', '>', '<', '~', '_', ' ');

    /// <summary>True for "a|b" and other patterns, but not for a name in quotes.</summary>
    private static bool IsSearch(string text) => HasChoices(text.Trim('"', '!', ' ')) || PatternExpression().IsMatch(text);

    /// <summary>Choices are written without spaces around the line between them. "Life | Mana" is only a list.</summary>
    private static bool HasChoices(string text) => text.Split('|') is { Length: > 1 } parts && parts.All(x => x.Length is > 0 and <= 60 && x == x.Trim());

    private static string? GetWithoutQuotes(string line)
    {
        if (line.Contains('"') || line.Contains("://", StringComparison.Ordinal)) return null;

        var first = line.IndexOf('|');
        if (first < 0) return null;

        // "Vendor search: adds|nt sp|lee sk"
        var start = line.LastIndexOf(": ", first, StringComparison.Ordinal);
        var text = (start < 0 ? line : line[(start + 2)..]).Trim().TrimStart('-', '◦', ' ');
        return text.Count(x => x == '|') > 1 && HasChoices(text) ? text : null;
    }

    [GeneratedRegex(@"pathofexile2?\.com/(?:[^\s]*/)?item-filter|filterblade\.xyz|\.filter(?:$|\?)", RegexOptions.IgnoreCase)]
    private static partial Regex LootFilterExpression();

    [GeneratedRegex("[“”„‟«»]")]
    private static partial Regex QuoteExpression();

    // Several texts in quotes one after the other are one search, for items that have all of them.
    [GeneratedRegex("!?\"[^\"\n]{3,}\"(?:\\s+!?\"[^\"\n]+\")*")]
    private static partial Regex QuotedExpression();

    [GeneratedRegex(@"\\d|\.\*|\.\+|\[[^\]]+\][+*]?|\(\?")]
    private static partial Regex PatternExpression();

    [GeneratedRegex(@"\b(?:gear\w*|item\w*|equip\w*|weapons?|armou?rs?|uniques?|craft\w*|flasks?|charms?|runes?|stat prio\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex GearTitleExpression();

    [GeneratedRegex(@"\b(?:passives?|tree|ascend\w*|jewels?|keystones?|anoint\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PassivesTitleExpression();

    [GeneratedRegex(@"\b(?:skills?|gems?|rotations?|combos?|supports?|spirit|how to play|gameplay|playstyle)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SkillsTitleExpression();
}
