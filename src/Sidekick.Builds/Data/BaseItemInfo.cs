using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// A base type of an item.
/// </summary>
public sealed record BaseItemInfo
{
    /// <summary>The name, e.g. "Withered Wand".</summary>
    public string Name { get; init; } = "";

    /// <summary>The item class as in the game's item text, e.g. "Wands".</summary>
    public string ItemClass { get; init; } = "";

    /// <summary>Character level needed to use it.</summary>
    public int Level { get; init; }

    /// <summary>Attributes needed to use it.</summary>
    public AttributeValues Requirements { get; init; }

    /// <summary>Spirit the base gives (sceptres and some others), 0 for most.</summary>
    public int Spirit { get; init; }

    /// <summary>The stats that come with it, with their numbers as a range, e.g. "Grants Skill: Level (1-20) Firebolt". Only for weapons and armour.</summary>
    public IReadOnlyList<string> Stats { get; init; } = [];

    /// <summary>The picture in the game's files without the ending, e.g. "Art/2DItems/Rings/Basetypes/RubyRing", or null.</summary>
    public string? Art { get; init; }
}
