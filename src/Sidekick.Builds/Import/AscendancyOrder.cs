using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads the order of the ascendancy out of the author's words. Many only write "Ascendancy order: Expert Planning, Stolen Sight" next to the tree.
/// </summary>
internal static partial class AscendancyOrder
{
    /// <summary>How many lines after the heading can belong to the list.</summary>
    private const int MostLines = 10;

    /// <summary>Puts the named passives first and marks them as goals. The way to each one is added later, when all passives get their order.</summary>
    /// <param name="passives">The ascendancy passives.</param>
    /// <param name="notes">The texts of the stage.</param>
    /// <param name="gameData">The game data, for the names.</param>
    /// <returns>The passives, unchanged when the texts say nothing or the guide has an order already.</returns>
    public static IReadOnlyList<StagePassive> Apply(IReadOnlyList<StagePassive> passives, IReadOnlyList<GuideNote> notes, IBuildGameData gameData)
    {
        if (passives.Count == 0 || passives.Any(x => x.IsPriority)) return passives;

        var goals = passives.Select(x => (Passive: x, Node: gameData.FindPassive(x.NodeId))).Where(x => x.Node?.Kind == PassiveKind.AscendancyNotable).Select(x => (x.Passive, Key: NameKey.Of(x.Node!.Name))).ToList();
        foreach (var note in notes)
        {
            var found = new List<StagePassive>();
            foreach (var part in GetParts(note.Text))
            {
                // The game writes "Target: Maligaro's Workshop", and people leave the first word out.
                var key = NameKey.Of(part);
                if (key.Length < 5) continue;

                var goal = goals.Where(x => !found.Contains(x.Passive)).OrderBy(x => x.Key.Length).FirstOrDefault(x => x.Key.EndsWith(key, StringComparison.Ordinal));
                if (goal.Passive != null) found.Add(goal.Passive);
            }

            // One name alone is no order.
            if (found.Count > 1) return [.. found.Select(x => x with { IsPriority = true }), .. passives.Except(found)];
        }

        return passives;
    }

    /// <summary>The entries of the list, without what the author adds to each one.</summary>
    private static IEnumerable<string> GetParts(string text)
    {
        var lines = text.Split('\n');
        var start = Array.FindIndex(lines, x => HeadingExpression().IsMatch(x));
        if (start < 0) yield break;

        var first = lines[start][(HeadingExpression().Match(lines[start]).Length)..];
        foreach (var line in lines.Skip(start + 1).Take(MostLines).Prepend(first))
        {
            foreach (var part in SeparatorExpression().Split(line))
            {
                // "Cadigan's Forge - for the remnants"
                yield return NumberExpression().Replace(part.Split(" - ")[0].Split(" (")[0].Split(':')[0], "").Trim();
            }
        }
    }

    [GeneratedRegex(@"^.{0,12}\bascendancy\b[^:\n]{0,30}\b(?:order|priority|path(?:ing)?|points?)\b[^:\n]{0,20}:?", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingExpression();

    [GeneratedRegex(@"[,;>→]|->|\bthen\b", RegexOptions.IgnoreCase)]
    private static partial Regex SeparatorExpression();

    [GeneratedRegex(@"^\s*(?:[-◦•]\s*)?(?:\d+[.)]\s*)?")]
    private static partial Regex NumberExpression();
}
