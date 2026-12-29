namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// Knows how many sockets an item can get with Artificer's Orbs. Most items are sold without any, and a socket with a rune is the cheapest upgrade there is.
/// </summary>
public static class SocketRoom
{
    /// <summary>
    /// What adds a socket.
    /// </summary>
    public const string Orb = "Artificer's Orb";

    private static readonly Dictionary<string, int> Most = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Helmets"] = 1,
        ["Gloves"] = 1,
        ["Boots"] = 1,
        ["Body Armours"] = 2,
        ["Bucklers"] = 1,
        ["Targes"] = 1,
        ["Tower Shields"] = 1,
        ["Crest Shields"] = 1,
    };

    /// <summary>
    /// Gets how many sockets can still be added.
    /// </summary>
    /// <param name="itemClass">The item class.</param>
    /// <param name="sockets">The sockets it has.</param>
    /// <param name="text">The item. Nothing works on a corrupted one.</param>
    public static int Get(string itemClass, int sockets, string text) =>
        text.Contains("\nCorrupted", StringComparison.Ordinal) || text.Contains("\nMirrored", StringComparison.Ordinal) || text.Contains("\nTwice Corrupted", StringComparison.Ordinal) ? 0 : Math.Max(0, Most.GetValueOrDefault(itemClass) - sockets);

    /// <summary>
    /// Writes more sockets into the text of an item.
    /// </summary>
    /// <param name="text">The item.</param>
    /// <param name="count">How many more.</param>
    public static string Add(string text, int count)
    {
        if (count <= 0) return text;

        var more = string.Join(' ', Enumerable.Repeat("S", count));
        var lines = text.Split('\n').Select(x => x.TrimEnd('\r')).ToList();
        var sockets = lines.FindIndex(x => x.StartsWith("Sockets:", StringComparison.Ordinal));
        if (sockets >= 0)
        {
            lines[sockets] = $"{lines[sockets].TrimEnd()} {more}";
        }
        else
        {
            var level = lines.FindIndex(x => x.StartsWith("Item Level:", StringComparison.Ordinal));
            if (level < 0) return text;

            lines.InsertRange(level, [$"Sockets: {more}", "--------"]);
        }

        return string.Join('\n', lines);
    }
}
