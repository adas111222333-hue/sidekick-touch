using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// How a skill changes between two stages.
/// </summary>
/// <param name="Skill">The skill in the later stage.</param>
/// <param name="AddedSupports">Names of the supports to add.</param>
/// <param name="RemovedSupports">Names of the supports to take out.</param>
/// <param name="NewWeaponSets">The weapon sets it is used with from now on, or null when that stays the same.</param>
public sealed record SkillChange(StageSkill Skill, IReadOnlyList<string> AddedSupports, IReadOnlyList<string> RemovedSupports, WeaponSets? NewWeaponSets);
