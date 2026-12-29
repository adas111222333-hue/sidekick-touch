using System.Text.Json.Serialization;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// Base types, uniques, runes and jewel stats of the game data with their look-ups.
/// </summary>
internal sealed class ItemData
{
    private const string ArtFolder = "Art/2DItems/";

    /// <summary>
    /// Jewels whose stats differ on each one. The data is made from the list of uniques with fixed stats, so they are not in it, but guides want them often.
    /// </summary>
    private static readonly (string Name, string BaseType)[] RandomJewels =
    [
        ("Against the Darkness", "Time-Lost Diamond"),
        ("From Nothing", "Diamond"),
        ("Heart of the Well", "Diamond"),
        ("Megalomaniac", "Diamond"),
        ("Prism of Belief", "Diamond"),
    ];

    private readonly Dictionary<string, BaseItemInfo> bases = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, UniqueItemInfo> uniques = new(StringComparer.Ordinal);

    private readonly Dictionary<string, string> renamed;

    private readonly Dictionary<string, string> runes;

    private readonly Dictionary<string, string[]> jewelStats;

    /// <summary>Reads the file.</summary>
    public ItemData()
    {
        var file = GameDataFile.Read<ItemFile>("items.json");
        renamed = new Dictionary<string, string>(file.Renamed, StringComparer.OrdinalIgnoreCase);
        runes = new Dictionary<string, string>(file.Runes, StringComparer.OrdinalIgnoreCase);
        jewelStats = new Dictionary<string, string[]>(file.JewelMods, StringComparer.OrdinalIgnoreCase);

        foreach (var row in file.Bases)
        {
            bases.TryAdd(row.Name, new BaseItemInfo
            {
                Name = row.Name,
                ItemClass = row.ItemClass,
                Level = Math.Max(1, row.Level),
                Requirements = row.Attributes is { Length: 3 } values ? new AttributeValues(values[0], values[1], values[2]) : default,
                Spirit = row.Spirit,
                Stats = row.Stats ?? [],
                Art = row.Art == null ? null : ArtFolder + row.Art,
            });
        }

        foreach (var row in file.Uniques)
        {
            uniques.TryAdd(NameKey.Of(row.Name), new UniqueItemInfo(row.Name, row.BaseType, bases.GetValueOrDefault(row.BaseType)?.ItemClass ?? "", Math.Max(1, row.Level), row.Art == null ? null : ArtFolder + row.Art));
        }

        foreach (var (name, baseType) in RandomJewels) uniques.TryAdd(NameKey.Of(name), new UniqueItemInfo(name, baseType, "Jewels", 1));
    }

    /// <summary>Finds a base type by its name, or inside the name of a magic item.</summary>
    /// <param name="name">The name.</param>
    public BaseItemInfo? FindBase(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        name = name.Trim();
        if (FindExactBase(name) is { } exact) return exact;

        // "Stout Withered Wand of Skill": the longest run of words that is a base type.
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var length = words.Length - 1; length > 0; length--)
        {
            for (var start = 0; start + length <= words.Length; start++)
            {
                if (FindExactBase(string.Join(' ', words, start, length)) is { } found) return found;
            }
        }

        return null;
    }

    /// <summary>Finds a unique by its name in any spelling.</summary>
    /// <param name="name">The name.</param>
    public UniqueItemInfo? FindUnique(string? name) => uniques.GetValueOrDefault(NameKey.Of(name));

    /// <summary>Finds the name of a rune by its short form.</summary>
    /// <param name="slug">The short form.</param>
    public string? FindRune(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;

        slug = slug.Trim();
        var key = slug[(slug.LastIndexOf('/') + 1)..];
        if (key.StartsWith("soulcore-", StringComparison.OrdinalIgnoreCase)) key = key[9..];
        return runes.GetValueOrDefault(key);
    }

    /// <summary>The lines of a jewel stat.</summary>
    /// <param name="id">The id of the stat.</param>
    public IReadOnlyList<string> FindJewelStat(string? id) => string.IsNullOrWhiteSpace(id) ? [] : jewelStats.GetValueOrDefault(id.Trim()) ?? [];

    private BaseItemInfo? FindExactBase(string name) => bases.GetValueOrDefault(name) ?? (renamed.TryGetValue(name, out var newName) ? bases.GetValueOrDefault(newName) : null);

    /// <summary>
    /// Finds the best base of a level with the same built-in stats. Their numbers don't matter, since they grow with the level.
    /// </summary>
    /// <param name="wanted">The base.</param>
    /// <param name="level">The level of the character.</param>
    public BaseItemInfo? FindWearableBase(BaseItemInfo wanted, int level)
    {
        if (wanted.Level <= level) return wanted;

        // Runeforged ones only come from crafting, so hardly anybody sells them.
        return bases.Values
            .Where(x => x.ItemClass == wanted.ItemClass && x.Level <= level && !x.Name.StartsWith("Rune", StringComparison.Ordinal) && Open(x).SequenceEqual(Open(wanted), StringComparer.OrdinalIgnoreCase))
            .MaxBy(x => x.Level);

        static IEnumerable<string> Open(BaseItemInfo item) => item.Stats.Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"\([\d.]+-[\d.]+\)|[\d.]+", "#"));
    }

    private sealed record ItemFile(Dictionary<string, string> Renamed, Dictionary<string, string[]> JewelMods, Dictionary<string, string> Runes, IReadOnlyList<UniqueRow> Uniques, IReadOnlyList<BaseRow> Bases);

    private sealed record BaseRow
    {
        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("c")]
        public string ItemClass { get; init; } = "";

        [JsonPropertyName("l")]
        public int Level { get; init; }

        [JsonPropertyName("a")]
        public int[]? Attributes { get; init; }

        [JsonPropertyName("s")]
        public int Spirit { get; init; }

        [JsonPropertyName("m")]
        public string[]? Stats { get; init; }

        [JsonPropertyName("p")]
        public string? Art { get; init; }
    }

    private sealed record UniqueRow
    {
        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("b")]
        public string BaseType { get; init; } = "";

        [JsonPropertyName("l")]
        public int Level { get; init; }

        [JsonPropertyName("p")]
        public string? Art { get; init; }
    }
}
