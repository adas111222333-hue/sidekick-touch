using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A skill of a planned character.
/// </summary>
/// <param name="WeaponSets">The weapon sets it is used with, none when it doesn't matter.</param>
/// <param name="IsGranted">True when it comes with an item or a passive.</param>
/// <param name="Gems">The skill itself, then what supports it.</param>
internal sealed record PlannedSkill(WeaponSets WeaponSets, bool IsGranted, IReadOnlyList<PlannedGem> Gems);
