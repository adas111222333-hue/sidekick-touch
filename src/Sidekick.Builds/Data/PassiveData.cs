using System.Globalization;
using System.Text.Json.Serialization;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// The passive tree and the classes of the game data with their look-ups.
/// </summary>
internal sealed class PassiveData
{
    private readonly Dictionary<string, PassiveNode> byStringId = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, PassiveNode> notables = new(StringComparer.Ordinal);

    /// <summary>Reads the file.</summary>
    public PassiveData()
    {
        var file = GameDataFile.Read<PassiveFile>("passives.json");
        Version = file.Version;
        All = file.Passives.Select(ToNode).ToDictionary(x => x.Id);
        Classes = file.Classes.Select(row => new ClassInfo
        {
            Name = row.Name,
            StartNodeId = row.StartNodeId,
            BaseAttributes = new AttributeValues(row.Attributes[0], row.Attributes[1], row.Attributes[2]),
            Ascendancies = row.Ascendancies.Select(x => new AscendancyInfo(x.Id, x.Name, row.Name, x.StartNodeId)).ToList(),
        }).ToList();

        foreach (var node in All.Values)
        {
            byStringId.TryAdd(node.StringId, node);
            if (node.Kind is PassiveKind.Notable or PassiveKind.Keystone or PassiveKind.AscendancyNotable) notables.TryAdd(NameKey.Of(node.Name), node);
        }
    }

    /// <summary>The version of the tree.</summary>
    public string Version { get; }

    /// <summary>All passives by number.</summary>
    public IReadOnlyDictionary<int, PassiveNode> All { get; }

    /// <summary>All classes.</summary>
    public IReadOnlyList<ClassInfo> Classes { get; }

    /// <summary>Finds a passive by its text id or number.</summary>
    /// <param name="id">The id.</param>
    public PassiveNode? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        id = id.Trim();
        if (byStringId.TryGetValue(id, out var node)) return node;

        // The game's data has ids that end in "_" to tell them from an older one, some tools leave that out.
        if (byStringId.TryGetValue(id + "_", out node) || byStringId.TryGetValue(id.TrimEnd('_'), out node)) return node;

        var number = id.StartsWith("node-", StringComparison.OrdinalIgnoreCase) ? id[5..] : id;
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? All.GetValueOrDefault(value) : null;
    }

    /// <summary>Finds a notable or keystone by its name in any spelling.</summary>
    /// <param name="name">The name.</param>
    public PassiveNode? FindNotable(string? name) => notables.GetValueOrDefault(NameKey.Of(name));

    private static PassiveNode ToNode(PassiveRow row) => new()
    {
        Id = row.Id,
        StringId = row.StringId,
        Name = row.Name,
        Kind = row.Kind,
        X = row.X,
        Y = row.Y,
        Connections = row.Connections ?? [],
        Stats = row.Stats ?? [],
        Ascendancy = row.Ascendancy,
        IsFree = row.IsFree,
        UnlockedBy = row.UnlockedBy ?? [],
        OnlyForAscendancy = row.OnlyFor,
        Variants = row.Variants?.ToDictionary(x => x.Key, x => ToVariant(x.Value), StringComparer.OrdinalIgnoreCase) ?? NoVariants,
    };

    private static readonly IReadOnlyDictionary<string, PassiveVariant> NoVariants = new Dictionary<string, PassiveVariant>();

    private static PassiveVariant ToVariant(System.Text.Json.JsonElement value) => new(value[0].GetString() ?? "", value[1].EnumerateArray().Select(x => x.GetString() ?? "").ToList());

    private sealed record PassiveFile(string Version, IReadOnlyList<ClassRow> Classes, IReadOnlyList<PassiveRow> Passives);

    private sealed record ClassRow
    {
        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("s")]
        public int StartNodeId { get; init; }

        [JsonPropertyName("a")]
        public int[] Attributes { get; init; } = [0, 0, 0];

        [JsonPropertyName("c")]
        public AscendancyRow[] Ascendancies { get; init; } = [];
    }

    private sealed record AscendancyRow
    {
        [JsonPropertyName("i")]
        public string Id { get; init; } = "";

        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("s")]
        public int StartNodeId { get; init; }
    }

    private sealed record PassiveRow
    {
        [JsonPropertyName("i")]
        public int Id { get; init; }

        [JsonPropertyName("s")]
        public string StringId { get; init; } = "";

        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("k")]
        public PassiveKind Kind { get; init; }

        [JsonPropertyName("x")]
        public int X { get; init; }

        [JsonPropertyName("y")]
        public int Y { get; init; }

        [JsonPropertyName("c")]
        public int[]? Connections { get; init; }

        [JsonPropertyName("t")]
        public string[]? Stats { get; init; }

        [JsonPropertyName("a")]
        public string? Ascendancy { get; init; }

        [JsonPropertyName("f")]
        public bool IsFree { get; init; }

        [JsonPropertyName("u")]
        public int[]? UnlockedBy { get; init; }

        [JsonPropertyName("o")]
        public string? OnlyFor { get; init; }

        [JsonPropertyName("v")]
        public Dictionary<string, System.Text.Json.JsonElement>? Variants { get; init; }
    }
}
