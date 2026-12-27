namespace Sidekick.Builds.Guides;

/// <summary>
/// A line of a text, ready to be drawn.
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Runs">Its words. Never empty.</param>
public sealed record GuideBlock(GuideBlockKind Kind, IReadOnlyList<GuideRun> Runs)
{
    private const string ItemSign = "- ";

    private const string SubItemSign = "◦ ";

    /// <summary>Splits a text of a guide into its lines.</summary>
    /// <param name="note">The text.</param>
    public static IReadOnlyList<GuideBlock> Read(GuideNote note)
    {
        var result = new List<GuideBlock>();

        // Marks come out of a file that could be damaged.
        var marks = note.Marks.Where(x => x is { Start: >= 0, Length: > 0 } && x.Start + x.Length <= note.Text.Length).ToList();
        for (var start = 0; start < note.Text.Length;)
        {
            var end = note.Text.IndexOf('\n', start) is >= 0 and var next ? next : note.Text.Length;
            var kind = note.Text.AsSpan(start, end - start).StartsWith(ItemSign) ? GuideBlockKind.Item
                : note.Text.AsSpan(start, end - start).StartsWith(SubItemSign) ? GuideBlockKind.SubItem
                : marks.Any(x => x.Kind == TextMarkKind.Heading && x.Start <= start && x.Start + x.Length >= end) ? GuideBlockKind.Heading
                : GuideBlockKind.Paragraph;
            var from = kind is GuideBlockKind.Item or GuideBlockKind.SubItem ? start + ItemSign.Length : start;
            if (note.Text[from..end].Trim().Length > 0) result.Add(new GuideBlock(kind, GetRuns(note.Text, marks, from, end)));

            start = end + 1;
        }

        return result;
    }

    private static List<GuideRun> GetRuns(string text, List<TextMark> marks, int start, int end)
    {
        var inside = marks.Where(x => x.Kind != TextMarkKind.Heading && x.Start < end && x.Start + x.Length > start).ToList();
        var cuts = inside.SelectMany(x => new[] { Math.Max(start, x.Start), Math.Min(end, x.Start + x.Length) }).Append(start).Append(end).Distinct().Order().ToList();
        var result = new List<GuideRun>();
        foreach (var (from, to) in cuts.Zip(cuts.Skip(1)))
        {
            var own = inside.Where(x => x.Start <= from && x.Start + x.Length >= to).ToList();
            var run = new GuideRun(text[from..to], own.Any(x => x.Kind == TextMarkKind.Bold), own.FirstOrDefault(x => x.Kind == TextMarkKind.Link)?.Url);

            // A link with a bold word in it is still one link.
            if (run.Url != null && result.Count > 0 && result[^1].Url == run.Url) result[^1] = result[^1] with { Text = result[^1].Text + run.Text };
            else result.Add(run);
        }

        return result;
    }
}
