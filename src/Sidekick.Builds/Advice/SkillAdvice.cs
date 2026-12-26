using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// A skill of the stage with what the character can do with it now.
/// </summary>
public sealed record SkillAdvice
{
    /// <summary>The skill in the guide.</summary>
    public required StageSkill Skill { get; init; }

    /// <summary>The gem in the game data, or null when it isn't known.</summary>
    public GemInfo? Gem { get; init; }

    /// <summary>Where it stands.</summary>
    public AdviceState State { get; init; }

    /// <summary>Character level from which it can and should be used.</summary>
    public int FromLevel { get; init; }

    /// <summary>The gem level the character has, or null when it isn't known.</summary>
    public int? GemLevel { get; init; }

    /// <summary>The highest gem level the character can use now, without bonuses.</summary>
    public int UsableGemLevel { get; init; }

    /// <summary>Character level at which the next gem level can be used, or null at the highest one.</summary>
    public int? NextGemLevelAt { get; init; }

    /// <summary>Attributes needed for <see cref="UsableGemLevel"/>.</summary>
    public AttributeValues Requirement { get; init; }

    /// <summary>Spirit it uses at <see cref="UsableGemLevel"/> with its supports, 0 for none.</summary>
    public int Spirit { get; init; }

    /// <summary>The support gems, the most important first.</summary>
    public IReadOnlyList<SupportAdvice> Supports { get; init; } = [];

    /// <summary>A problem in simple words, e.g. that the weapon of this set doesn't fit the skill. Null when fine.</summary>
    public string? Warning { get; init; }
}
