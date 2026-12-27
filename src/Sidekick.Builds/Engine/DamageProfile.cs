namespace Sidekick.Builds.Engine;

/// <summary>
/// A character with its numbers.
/// </summary>
/// <param name="Numbers">What it has.</param>
/// <param name="Skills">The skills with damage, the strongest first.</param>
/// <param name="Skill">The one whose damage counts, or null when there is none.</param>
/// <param name="IsOutdated">True when its passive tree is from an older version of the game, so the numbers are only rough.</param>
public sealed record DamageProfile(CharacterNumbers Numbers, IReadOnlyList<EngineSkill> Skills, EngineSkill? Skill, bool IsOutdated);
