namespace Sidekick.Builds.Characters;

/// <summary>
/// A gem of an imported character.
/// </summary>
/// <param name="GemId">The gem id, or null when it isn't a known gem.</param>
/// <param name="Name">The name.</param>
/// <param name="Level">The gem level.</param>
/// <param name="Quality">The quality.</param>
/// <param name="SkillName">For a support, the skill it supports. Null for a skill.</param>
public sealed record SnapshotGem(string? GemId, string Name, int Level, int Quality, string? SkillName);
