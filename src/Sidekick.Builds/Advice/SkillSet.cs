namespace Sidekick.Builds.Advice;

/// <summary>
/// The weapon set a skill has to be bound to in the game.
/// </summary>
/// <param name="Skill">The skill.</param>
/// <param name="WeaponSet">The number of the weapon set.</param>
/// <param name="IsFromWeapon">True when the guide doesn't say it, but only the weapon of this set fits the skill.</param>
/// <param name="IsDone">Whether the player said that it is bound like this. No page and no file of the game shows it.</param>
public sealed record SkillSet(SkillAdvice Skill, int WeaponSet, bool IsFromWeapon, bool IsDone);
