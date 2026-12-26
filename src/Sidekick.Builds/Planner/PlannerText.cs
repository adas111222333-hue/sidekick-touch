using System.Text;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Planner;

/// <summary>
/// The texts the game shows in its build planner. It knows colours and fonts in the form <c>&lt;gold&gt;{text}</c>.
/// </summary>
internal static class PlannerText
{
    /// <summary>Longer notes cover too much of the screen in the game.</summary>
    private const int MaximumNoteLength = 400;

    /// <summary>What an item should be, for the hint on a gear slot.</summary>
    /// <param name="items">The wanted items, the first choice first.</param>
    public static string ForItems(IReadOnlyList<StageItem> items)
    {
        var text = new StringBuilder();
        foreach (var item in items)
        {
            if (text.Length > 0) text.Append("\n\n<grey>{Or}\n");

            text.Append(item.UniqueName != null ? $"<unique>{{<b>{{{Clean(item.GetTitle())}}}}}" : $"<b>{{{Clean(item.GetTitle())}}}");
            foreach (var stat in item.Stats) text.Append(stat.IsRequired ? $"\n<gold>{{{Clean(stat.Text)}}}" : $"\n{Clean(stat.Text)}");
            if (item.Runes.Count > 0) text.Append($"\n<blue>{{Runes: {Clean(string.Join(", ", item.Runes))}}}");
            if (item.Anointment != null) text.Append($"\n<blue>{{Anoint: {Clean(item.Anointment)}}}");
            if (item.FromLevel > 1) text.Append($"\n<grey>{{From level {item.FromLevel}}}");
            if (Shorten(item.Note) is { } note) text.Append($"\n<i>{{{note}}}");
        }

        return text.ToString();
    }

    /// <summary>A note of the author, ready for the game, or null when there is none.</summary>
    /// <param name="note">The note.</param>
    public static string? Shorten(string? note)
    {
        var text = Clean(note);
        return text.Length switch
        {
            0 => null,
            > MaximumNoteLength => text[..MaximumNoteLength].TrimEnd() + "...",
            _ => text,
        };
    }

    /// <summary>Takes out the signs that have a meaning in the game's texts, so that a guide can't break them.</summary>
    private static string Clean(string? text) => string.Concat((text ?? string.Empty).Where(x => x is not ('{' or '}' or '<' or '>') && (!char.IsControl(x) || x == '\n'))).Trim();
}
