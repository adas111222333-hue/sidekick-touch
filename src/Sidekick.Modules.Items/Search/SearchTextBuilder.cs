namespace Sidekick.Modules.Items.Search;

/// <summary>
/// Turns choices into an expression for the search box of the game.
/// </summary>
/// <remarks>
/// The box takes several parts in quotes. An item needs all of them, and a part that starts with "!" must not be there. Within a part, "|" means or.
/// </remarks>
public static class SearchTextBuilder
{
    /// <summary>
    /// The game cuts off everything after this many characters.
    /// </summary>
    public const int MostCharacters = 250;

    /// <summary>
    /// Makes the expression.
    /// </summary>
    /// <param name="sections">The sections the choices are from.</param>
    /// <param name="choices">What was picked.</param>
    /// <returns>The expression, or an empty text when nothing was picked.</returns>
    public static string Build(IReadOnlyList<SearchSection> sections, SearchChoices choices)
    {
        var parts = new List<string>();
        foreach (var section in sections.Where(x => x.Mode == SearchMode.OneOf))
        {
            Add(parts, string.Empty, Pick([section], choices));
        }

        foreach (var term in Pick(sections.Where(x => x.Mode == SearchMode.All), choices))
        {
            Add(parts, string.Empty, [term]);
        }

        var stats = Pick(sections.Where(x => x.Mode == SearchMode.AnyOrAll), choices);
        foreach (var group in choices.NeedsAll ? stats.Select(term => new List<SearchTerm> { term }) : [stats])
        {
            Add(parts, string.Empty, group);
        }

        Add(parts, "!", Pick(sections.Where(x => x.Mode == SearchMode.None), choices));
        return string.Join(' ', parts);
    }

    /// <summary>
    /// Joins terms with "or" and lets those that start in the same way share that start where it is shorter.
    /// </summary>
    /// <param name="terms">The terms.</param>
    public static string Join(IReadOnlyList<SearchTerm> terms) =>
        string.Join('|', terms.GroupBy(x => x.Start).Select(group => group.Key + JoinEnds([.. group.SelectMany(x => SplitAlternatives(x.End)).Distinct()], hasStart: group.Key.Length > 0)));

    private static List<SearchTerm> Pick(IEnumerable<SearchSection> sections, SearchChoices choices) =>
        [.. sections.SelectMany(x => x.Options).Where(x => choices.Options.ContainsKey(x.Id)).Select(x => x.GetTerm(choices.Options[x.Id]))];

    private static void Add(List<string> parts, string prefix, IReadOnlyList<SearchTerm> terms)
    {
        if (terms.Count > 0)
        {
            parts.Add($"\"{prefix}{Join(terms)}\"");
        }
    }

    private static string JoinEnds(List<string> ends, bool hasStart)
    {
        // A longer text is already found by one that it starts with.
        ends = [.. ends.Where(end => !ends.Any(other => other.Length < end.Length && end.StartsWith(other, StringComparison.OrdinalIgnoreCase)))];
        if (ends.Count == 1)
        {
            return ends[0];
        }

        var best = hasStart ? $"({string.Join('|', ends)})" : string.Join('|', ends);
        if (GetSharedEnd(ends) is { Length: > 0 } sharedEnd)
        {
            var beginnings = JoinEnds([.. ends.Select(end => end[..^sharedEnd.Length])], hasStart: false);
            var text = (SplitAlternatives(beginnings).Count() == 1 ? beginnings : $"({beginnings})") + sharedEnd;
            best = text.Length < best.Length ? text : best;
        }

        // Trying every way to group them takes forever with many texts, so the start that saves the most is taken first.
        var (start, sharing) = ends.SelectMany(GetStarts).Distinct()
            .Select(candidate => (Start: candidate, Sharing: ends.Where(end => end.StartsWith(candidate, StringComparison.Ordinal)).ToList()))
            .Where(x => x.Sharing.Count > 1)
            .OrderByDescending(x => (x.Sharing.Count - 1) * x.Start.Length)
            .FirstOrDefault();
        if (start != null)
        {
            var rests = JoinEnds([.. sharing.Select(end => end[start.Length..])], hasStart: true);
            var others = ends.Except(sharing).ToList();
            var text = others.Count == 0 ? start + rests : $"{start}{rests}|{JoinEnds(others, hasStart: false)}";
            if (hasStart && others.Count > 0)
            {
                text = $"({text})";
            }

            best = text.Length < best.Length ? text : best;
        }

        return best;
    }

    /// <summary>
    /// Gets the longest end that all patterns have in common, or an empty text. Only plain text and whole groups, so nothing breaks.
    /// </summary>
    private static string GetSharedEnd(List<string> ends)
    {
        var shared = ends[0];
        while (shared.Length > 0 && !ends.All(end => end.Length > shared.Length && end.EndsWith(shared, StringComparison.Ordinal) && IsWhole(end[..^shared.Length]) && IsWhole(shared)))
        {
            shared = shared[1..];
        }

        return shared;

        static bool IsWhole(string pattern) => !pattern.EndsWith('\\') && !pattern.StartsWith('?') && !pattern.StartsWith('+') && !pattern.StartsWith('*') && !pattern.StartsWith('{')
                                               && pattern.Count(x => x is '(' or '[' or '{') == pattern.Count(x => x is ')' or ']' or '}')
                                               && (pattern.IndexOfAny([')', ']', '}']) is var close && (close < 0 || pattern.IndexOfAny(['(', '[', '{']) < close));
    }

    /// <summary>
    /// Splits a pattern at each "or" outside of its groups.
    /// </summary>
    private static IEnumerable<string> SplitAlternatives(string pattern)
    {
        var depth = 0;
        var start = 0;
        for (var index = 0; index < pattern.Length; index++)
        {
            switch (pattern[index])
            {
                case '\\':
                    index++;
                    break;
                case '(' or '[':
                    depth++;
                    break;
                case ')' or ']':
                    depth--;
                    break;
                case '|' when depth == 0:
                    yield return pattern[start..index];
                    start = index + 1;
                    break;
            }
        }

        yield return pattern[start..];
    }

    /// <summary>
    /// Gets the starts of a pattern that can be cut off without breaking it.
    /// </summary>
    private static IEnumerable<string> GetStarts(string pattern)
    {
        var depth = 0;
        for (var index = 0; index < pattern.Length - 1; index++)
        {
            switch (pattern[index])
            {
                case '\\':
                    index++;
                    break;
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ')' or ']' or '}':
                    depth--;
                    break;
            }

            if (depth == 0 && index < pattern.Length - 1 && pattern[index + 1] is not ('+' or '*' or '?' or '{'))
            {
                yield return pattern[..(index + 1)];
            }
        }
    }
}
