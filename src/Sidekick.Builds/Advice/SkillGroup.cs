using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The skills used with the same weapon set.
/// </summary>
/// <param name="WeaponSets">The weapon set, <see cref="WeaponSets.None"/> for persistent skills or when the guide doesn't say.</param>
/// <param name="Title">The heading, e.g. "Weapon set 1".</param>
/// <param name="Weapons">The weapons the guide wants in this set, e.g. "Two Hand Mace", or null.</param>
/// <param name="Skills">The skills.</param>
public sealed record SkillGroup(WeaponSets WeaponSets, string Title, string? Weapons, IReadOnlyList<SkillAdvice> Skills);
