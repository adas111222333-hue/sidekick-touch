using System.Text.Json.Serialization;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// The gems of the game data with their look-ups.
/// </summary>
internal sealed class GemData
{
    private readonly Dictionary<string, GemInfo> byKey = new(StringComparer.Ordinal);

    /// <summary>Reads the file.</summary>
    public GemData()
    {
        var file = GameDataFile.Read<GemFile>("gems.json");
        SupportLevels = file.SupportLevels;
        All = file.Gems.Select(row => ToGem(row, file.Levels)).ToList();

        // Several gems share a name, because items grant an own version of them. The one that can be cut is the one guides mean.
        foreach (var gem in All.OrderByDescending(x => x.UncutLevel > 0).ThenBy(x => x.Id.Length))
        {
            byKey.TryAdd("id:" + gem.Id.ToLowerInvariant(), gem);
            byKey.TryAdd(NameKey.Of(gem.Name), gem);
            byKey.TryAdd(NameKey.Of(gem.EffectId), gem);
            byKey.TryAdd(NameKey.Of(gem.Id[(gem.Id.LastIndexOf('/') + 1)..]), gem);
        }

        // Gems that got a new name keep their id, so the id often holds the name an older guide still uses ("Concentrated Effect").
        foreach (var gem in All.Where(x => x.UncutLevel > 0))
        {
            var id = NameKey.Of(gem.Id[(gem.Id.LastIndexOf('/') + 1)..]);
            foreach (var prefix in (string[])["skillgem", "supportgem"])
            {
                if (id.StartsWith(prefix, StringComparison.Ordinal)) byKey.TryAdd(id[prefix.Length..], gem);
            }
        }
    }

    /// <summary>All gems.</summary>
    public IReadOnlyList<GemInfo> All { get; }

    /// <summary>Area level from which each tier of uncut support gems drops.</summary>
    public IReadOnlyList<int> SupportLevels { get; }

    /// <summary>Finds a gem by any of its names.</summary>
    /// <param name="idOrName">The id or name.</param>
    public GemInfo? Find(string? idOrName)
    {
        if (string.IsNullOrWhiteSpace(idOrName)) return null;
        if (byKey.TryGetValue("id:" + idOrName.Trim().ToLowerInvariant(), out var gem)) return gem;

        // The game moved ids between the folders "Gem" and "Gems", files made before that still have the old one. The last part is unique.
        var text = idOrName[(idOrName.LastIndexOf('/') + 1)..];
        var key = NameKey.Of(text);
        if (key.Length == 0) return null;
        if (byKey.TryGetValue(key, out gem)) return gem;

        // Supports have a tier in their name, guides often leave the first one out. Old names end in "Support".
        // "Remnant Potency II" is a tier already, one more letter would make the next one of it.
        if (!key.EndsWith("ii", StringComparison.Ordinal) && byKey.TryGetValue(key + "i", out gem) && gem.Kind == GemKind.Support) return gem;
        if (key.EndsWith("support", StringComparison.Ordinal) && byKey.TryGetValue(key[..^7], out gem)) return gem;
        if (byKey.TryGetValue(key + "player", out gem) || byKey.TryGetValue("support" + key + "player", out gem)) return gem;

        // Tiers as numbers, e.g. "Rapid Attacks 2".
        var tier = key[^1] switch
        {
            '1' => "i",
            '2' => "ii",
            '3' => "iii",
            '4' => "iv",
            '5' => "v",
            _ => null,
        };
        return tier != null && byKey.TryGetValue(key[..^1] + tier, out gem) ? gem : FindTier(key);
    }

    /// <summary>
    /// Finds "Remnant Potency II", which the data has under another name in the same family. The ids of the tiers end in "Two" and "Three" whatever they are called.
    /// </summary>
    private GemInfo? FindTier(string key)
    {
        var (family, word) = key.EndsWith("iii", StringComparison.Ordinal) ? (key[..^3], "Three") : key.EndsWith("ii", StringComparison.Ordinal) ? (key[..^2], "Two") : (key, "");
        return word.Length == 0 ? null : All.FirstOrDefault(x => x.Kind == GemKind.Support && NameKey.Of(x.Family) == family && x.Id.EndsWith(word, StringComparison.Ordinal));
    }

    private static GemInfo ToGem(GemRow row, IReadOnlyList<int[]> levels) => new()
    {
        Id = row.Id,
        EffectId = row.EffectId ?? "",
        Name = row.Name,
        Kind = row is { Kind: GemKind.Active, UncutLevel: 0 } ? GemKind.Granted : row.Kind,
        UncutGem = row.UncutGem,
        UncutLevel = row.UncutLevel,
        AttributeWeights = row.Attributes is { Length: 3 } weights ? new AttributeValues(weights[0], weights[1], weights[2]) : default,
        Tags = row.Tags ?? [],
        Weapons = row.Weapons ?? [],
        Family = row.Family,
        Description = row.Description,
        LevelRequirements = row.LevelCurve is { } curve ? levels[curve] : [],
        Spirit = row.Spirit ?? [],
        IsSpiritPerMinion = row.IsPerMinion,
        ReservationMorePercent = row.Reservation,
        Art = row.Art == null ? null : "Art/2DArt/SkillIcons/" + row.Art,
    };

    private sealed record GemFile(int[] SupportLevels, IReadOnlyList<int[]> Levels, IReadOnlyList<GemRow> Gems);

    private sealed record GemRow
    {
        [JsonPropertyName("i")]
        public string Id { get; init; } = "";

        [JsonPropertyName("e")]
        public string? EffectId { get; init; }

        [JsonPropertyName("n")]
        public string Name { get; init; } = "";

        [JsonPropertyName("k")]
        public GemKind Kind { get; init; }

        [JsonPropertyName("c")]
        public UncutGemKind UncutGem { get; init; }

        [JsonPropertyName("u")]
        public int UncutLevel { get; init; }

        [JsonPropertyName("a")]
        public int[]? Attributes { get; init; }

        [JsonPropertyName("t")]
        public string[]? Tags { get; init; }

        [JsonPropertyName("w")]
        public string[]? Weapons { get; init; }

        [JsonPropertyName("f")]
        public string? Family { get; init; }

        [JsonPropertyName("d")]
        public string? Description { get; init; }

        [JsonPropertyName("l")]
        public int? LevelCurve { get; init; }

        [JsonPropertyName("s")]
        public int[]? Spirit { get; init; }

        [JsonPropertyName("m")]
        public bool IsPerMinion { get; init; }

        [JsonPropertyName("r")]
        public int Reservation { get; init; }

        [JsonPropertyName("p")]
        public string? Art { get; init; }
    }
}
