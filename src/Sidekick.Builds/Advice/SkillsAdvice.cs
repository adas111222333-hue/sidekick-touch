namespace Sidekick.Builds.Advice;

/// <summary>
/// The skills of the stage.
/// </summary>
public sealed record SkillsAdvice
{
    /// <summary>All skills in the guide's order.</summary>
    public IReadOnlyList<SkillAdvice> All { get; init; } = [];

    /// <summary>The skills sorted by where they are used: weapon set 1, weapon set 2, both sets, and persistent skills.</summary>
    public IReadOnlyList<SkillGroup> Groups { get; init; } = [];

    /// <summary>Gems the character has that the stage doesn't use (any more), by name.</summary>
    public IReadOnlyList<string> NotNeeded { get; init; } = [];
}
