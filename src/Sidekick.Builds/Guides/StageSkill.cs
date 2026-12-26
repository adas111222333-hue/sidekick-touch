using Sidekick.Builds.Models;

namespace Sidekick.Builds.Guides;

/// <summary>
/// A skill of a stage with its support gems.
/// </summary>
public sealed record StageSkill
{
    /// <summary>The gem id as used in .build files (e.g. "Metadata/Items/Gems/SkillGemEarthquake"), or null when it isn't a known gem.</summary>
    public string? GemId { get; init; }

    /// <summary>The skill's name.</summary>
    public string Name { get; init; } = "";

    /// <summary>What kind of gem it is.</summary>
    public GemKind Kind { get; init; } = GemKind.Unknown;

    /// <summary>The weapon sets it is used with. <see cref="WeaponSets.None"/> when the guide doesn't say.</summary>
    public WeaponSets WeaponSets { get; init; }

    /// <summary>The gem level the guide shows, when it does.</summary>
    public int? GemLevel { get; init; }

    /// <summary>Character level from which it is used. At least the level the gem itself needs.</summary>
    public int? FromLevel { get; init; }

    /// <summary>Last character level it is used, for skills that are replaced.</summary>
    public int? ToLevel { get; init; }

    /// <summary>Spirit it uses according to the guide. Null when the guide doesn't say, use the game data then.</summary>
    public int? Spirit { get; init; }

    /// <summary>The author's note.</summary>
    public string? Note { get; init; }

    /// <summary>The support gems, the most important first.</summary>
    public IReadOnlyList<StageSupport> Supports { get; init; } = [];
}
