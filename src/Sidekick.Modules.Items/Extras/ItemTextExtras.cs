using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// Writes runes and anoints into the text of an item, so that everything that reads items knows about them.
/// </summary>
public static class ItemTextExtras
{
    private const string Separator = "--------";

    /// <summary>
    /// Puts the picks of a plan on the gear.
    /// </summary>
    /// <param name="gear">The gear.</param>
    /// <param name="picks">What to use.</param>
    public static Dictionary<GearSlot, string> Apply(IReadOnlyDictionary<GearSlot, string> gear, IReadOnlyList<ExtraPick> picks) =>
        gear.ToDictionary(x => x.Key, x => Apply(x.Value, picks.Where(y => y.Slot == x.Key).ToList()));

    /// <summary>
    /// Puts them on one item.
    /// </summary>
    /// <param name="text">The item.</param>
    /// <param name="picks">What to use.</param>
    public static string Apply(string text, IReadOnlyList<ExtraPick> picks)
    {
        if (picks.Count == 0) return text;

        text = SocketRoom.Add(text, picks.Where(x => x.Kind == ExtraKind.Socket).Sum(x => x.Count));
        var lines = text.Split('\n').Select(x => x.TrimEnd('\r')).ToList();
        if (picks.FirstOrDefault(x => x.Kind == ExtraKind.Anoint) is { } anoint)
        {
            // A new one takes the place of the old one.
            lines.RemoveAll(x => x.StartsWith("Allocates ", StringComparison.Ordinal));
            lines.InsertRange(FindLevel(lines), [$"Allocates {anoint.Name} (enchant)", Separator]);
        }

        // The runes themselves say more than their stats: the damage engine knows them by name.
        var runes = picks.Where(x => x.Kind == ExtraKind.Rune).SelectMany(x => Enumerable.Repeat($"Rune: {x.Name}", x.Count)).ToList();
        if (runes.Count > 0 && lines.FindIndex(x => x.StartsWith("Sockets:", StringComparison.Ordinal)) is >= 0 and var sockets) lines.InsertRange(sockets + 1, runes);

        return string.Join('\n', lines).Replace($"{Separator}\n{Separator}", Separator, StringComparison.Ordinal);
    }

    /// <summary>
    /// The place of the first stats, after the item level.
    /// </summary>
    private static int FindLevel(List<string> lines)
    {
        var level = lines.FindIndex(x => x.StartsWith("Item Level:", StringComparison.Ordinal));
        return level >= 0 && level + 2 <= lines.Count ? level + 2 : lines.Count;
    }
}
