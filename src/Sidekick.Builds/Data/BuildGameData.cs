using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// Game data from the files inside the library. Each part is only read when it is needed.
/// </summary>
internal sealed class BuildGameData : IBuildGameData
{
    /// <summary>The highest level an uncut gem can have. Higher gem levels only come from corruption and gear.</summary>
    private const int MaxGemLevel = 20;

    /// <summary>Attribute points each support gem adds to what is needed, as the game explains at "Support Gem Requirements".</summary>
    private const int AttributePerSupport = 5;

    private readonly Lazy<GemData> gems = new(() => new GemData());

    private readonly Lazy<PassiveData> passives = new(() => new PassiveData());

    private readonly Lazy<ItemData> items = new(() => new ItemData());

    private readonly Lazy<RollData> rolls = new(() => new RollData());

    private readonly Lazy<LanguageData> languages = new(() => new LanguageData());

    /// <inheritdoc/>
    public string TreeVersion => passives.Value.Version;

    /// <inheritdoc/>
    public IReadOnlyList<GemInfo> Gems => gems.Value.All;

    /// <inheritdoc/>
    public IReadOnlyDictionary<int, PassiveNode> Passives => passives.Value.All;

    /// <inheritdoc/>
    public IReadOnlyList<ClassInfo> Classes => passives.Value.Classes;

    /// <inheritdoc/>
    public Task PreloadAsync() => Task.Run(() =>
    {
        _ = gems.Value;
        _ = passives.Value;
        _ = items.Value;
        _ = languages.Value;
    });

    /// <inheritdoc/>
    public GemInfo? FindGem(string? idOrName) => gems.Value.Find(idOrName);

    /// <inheritdoc/>
    public PassiveNode? FindPassive(int id) => Passives.GetValueOrDefault(id);

    /// <inheritdoc/>
    public PassiveNode? FindPassive(string? id) => passives.Value.Find(id);

    /// <summary>Finds a notable or keystone by its name in any spelling, e.g. for anointments.</summary>
    /// <param name="name">The name.</param>
    public PassiveNode? FindNotable(string? name) => passives.Value.FindNotable(name);

    /// <inheritdoc/>
    public PassiveNode GetPassiveFor(PassiveNode node, string? className)
    {
        if (className == null || node.Variants.Count == 0) return node;
        if (!node.Variants.TryGetValue(className, out var variant) && (FindAscendancy(className) is not { } ascendancy || !node.Variants.TryGetValue(ascendancy.ClassName, out variant))) return node;

        return node with
        {
            Name = variant.Name,
            Stats = variant.Stats,
        };
    }

    /// <inheritdoc/>
    public ClassInfo? FindClass(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        return Find(name.Trim()) ?? Find(languages.Value.GetClass(name));

        ClassInfo? Find(string text) => Classes.FirstOrDefault(x => string.Equals(x.Name, text, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    public AscendancyInfo? FindAscendancy(string? nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId)) return null;

        return Find(NameKey.Of(nameOrId)) ?? Find(NameKey.Of(languages.Value.GetClass(nameOrId)));

        AscendancyInfo? Find(string key) => Classes.SelectMany(x => x.Ascendancies).FirstOrDefault(x => NameKey.Of(x.Name) == key || NameKey.Of(x.Id) == key);
    }

    /// <summary>The English name of an item class in any language of the game.</summary>
    /// <param name="name">The name.</param>
    public string GetItemClass(string name) => languages.Value.GetItemClass(name);

    /// <inheritdoc/>
    public BaseItemInfo? FindBase(string? name) => items.Value.FindBase(name);

    /// <inheritdoc/>
    public UniqueItemInfo? FindUnique(string? name) => items.Value.FindUnique(name);

    /// <inheritdoc/>
    public string? FindRuneName(string? slug) => items.Value.FindRune(slug);

    /// <inheritdoc/>
    public IReadOnlyList<string> FindJewelStat(string? id) => items.Value.FindJewelStat(id);

    /// <inheritdoc/>
    public BaseItemInfo? FindWearableBase(string? name, int level) => FindBase(name) is { } wanted ? items.Value.FindWearableBase(wanted, level) : null;

    /// <inheritdoc/>
    public IReadOnlyDictionary<long, string> GetRareStats(string? itemClass) => rolls.Value.Get(itemClass);

    /// <inheritdoc/>
    public StatRange? GetStatRange(string? itemClass, IEnumerable<long> stats, int characterLevel) => rolls.Value.GetRange(itemClass, stats, characterLevel);

    /// <inheritdoc/>
    public int GetRequiredLevel(GemInfo gem, int gemLevel) => gem.LevelRequirements.Count == 0 ? 1 : gem.LevelRequirements[Math.Clamp(gemLevel - 1, 0, gem.LevelRequirements.Count - 1)];

    /// <inheritdoc/>
    public int GetUsableGemLevel(GemInfo gem, int characterLevel)
    {
        if (characterLevel < GetFirstLevel(gem)) return 0;

        var result = Math.Max(1, gem.UncutLevel);
        if (gem.Kind == GemKind.Support || gem.LevelRequirements.Count <= 1) return gem.Kind == GemKind.Support ? result : 1;

        for (var level = result; level <= MaxGemLevel; level++)
        {
            if (GetRequiredLevel(gem, level) <= characterLevel) result = level;
        }

        return result;
    }

    /// <inheritdoc/>
    public int GetFirstLevel(GemInfo gem)
    {
        if (gem.UncutLevel == 0) return 1;
        if (gem.Kind != GemKind.Support) return GetRequiredLevel(gem, gem.UncutLevel);

        var levels = gems.Value.SupportLevels;
        return levels[Math.Clamp(gem.UncutLevel - 1, 0, levels.Count - 1)];
    }

    /// <inheritdoc/>
    public AttributeValues GetAttributeRequirement(GemInfo gem, int gemLevel)
    {
        if (gem.Kind == GemKind.Support) return default;

        var level = GetRequiredLevel(gem, gemLevel);
        return new AttributeValues(Get(gem.AttributeWeights.Strength), Get(gem.AttributeWeights.Dexterity), Get(gem.AttributeWeights.Intelligence));

        // The game's formula, as worked out by Path of Building.
        int Get(int weight)
        {
            if (weight == 0) return 0;

            var value = (int)Math.Floor((5 + (level - 3) * 1.7) * Math.Pow(weight / 100d, 0.9) + 0.5) + 4;
            return value < 8 ? 0 : value;
        }
    }

    /// <inheritdoc/>
    public AttributeValues GetSupportRequirement(IEnumerable<GemInfo> supports)
    {
        var result = default(AttributeValues);
        foreach (var gem in supports.Where(x => x.Kind == GemKind.Support))
        {
            result = result.Add(new AttributeValues(Get(gem.AttributeWeights.Strength), Get(gem.AttributeWeights.Dexterity), Get(gem.AttributeWeights.Intelligence)));
        }

        return result;

        static int Get(int weight) => (int)Math.Ceiling(AttributePerSupport * weight / 100d);
    }
}
