using System.Text.Json.Serialization;

namespace Sidekick.Builds.Data;

/// <summary>
/// Which stats rare items can have, by their class.
/// </summary>
internal sealed class RollData
{
    private readonly Dictionary<string, IReadOnlyDictionary<long, string>> classes;

    /// <summary>Reads the file.</summary>
    public RollData()
    {
        var file = GameDataFile.Read<RollFile>("rolls.json");
        classes = file.Classes.ToDictionary(x => x.ItemClass, x => (IReadOnlyDictionary<long, string>)x.Stats.ToDictionary(y => y, y => file.Texts[y]), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The stats of a class by their number on the trade site. Empty when the class isn't known.</summary>
    /// <param name="itemClass">The class, like "Daggers".</param>
    public IReadOnlyDictionary<long, string> Get(string? itemClass) => itemClass != null && classes.TryGetValue(itemClass, out var stats) ? stats : new Dictionary<long, string>();

    private sealed record RollFile(Dictionary<long, string> Texts, IReadOnlyList<ClassRow> Classes);

    private sealed record ClassRow
    {
        [JsonPropertyName("c")]
        public string ItemClass { get; init; } = "";

        [JsonPropertyName("s")]
        public long[] Stats { get; init; } = [];
    }
}
