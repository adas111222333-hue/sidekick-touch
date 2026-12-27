using Sidekick.Builds.Models;

namespace Sidekick.Builds.Characters;

/// <summary>
/// A character as imported from a Path of Building code or a profile link: what it wears and has right now.
/// </summary>
public sealed record CharacterSnapshot
{
    /// <summary>The name, or null when the code has none (Path of Building codes don't).</summary>
    public string? Name { get; init; }

    /// <summary>The page it is from, to read it again later, or null.</summary>
    public string? Url { get; init; }

    /// <summary>How old it is in the words of the site, e.g. "3 days ago", or null.</summary>
    public string? Updated { get; init; }

    /// <summary>The class.</summary>
    public string? ClassName { get; init; }

    /// <summary>The ascendancy.</summary>
    public string? Ascendancy { get; init; }

    /// <summary>The level.</summary>
    public int Level { get; init; } = 1;

    /// <summary>Item text per slot, in the same form as an item copied in the game.</summary>
    public IReadOnlyDictionary<GearSlot, string> Equipment { get; init; } = new Dictionary<GearSlot, string>();

    /// <summary>Passives: node number to weapon set (0 for both sets).</summary>
    public IReadOnlyDictionary<int, int> Passives { get; init; } = new Dictionary<int, int>();

    /// <summary>Gems in use.</summary>
    public IReadOnlyList<SnapshotGem> Gems { get; init; } = [];

    /// <summary>Attributes, when the code has them.</summary>
    public AttributeValues? Attributes { get; init; }

    /// <summary>Total spirit, when the code has it.</summary>
    public int? Spirit { get; init; }

    /// <summary>Campaign rewards it surely has: reward id to the picked option. Codes only have those with a choice.</summary>
    public IReadOnlyDictionary<string, int?> Rewards { get; init; } = new Dictionary<string, int?>();

    /// <summary>The Path of Building code it is from, for the damage engine. Null when it is from somewhere else.</summary>
    public string? Code { get; init; }

    /// <summary>Things that could not be read.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
