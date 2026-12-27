namespace Sidekick.Builds.Guides;

/// <summary>
/// A gem in the author's list of what to level or get first.
/// </summary>
/// <param name="GemId">The gem, or null when it isn't a known one.</param>
/// <param name="Name">The name.</param>
/// <param name="ForSkill">The skill a support belongs to, by name. Null for skills, or when the guide doesn't say it.</param>
public sealed record PriorityGem(string? GemId, string Name, string? ForSkill);
