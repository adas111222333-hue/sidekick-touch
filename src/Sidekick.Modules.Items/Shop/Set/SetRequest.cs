using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What a full set is wanted for.
/// </summary>
/// <param name="Guide">The guide, which doesn't have to be for the character that is played.</param>
/// <param name="StageId">The stage, or null for the one that fits the level.</param>
/// <param name="Level">The level that wears it.</param>
/// <param name="Budget">The money in Exalted Orbs.</param>
/// <param name="Goal">What it is made for.</param>
/// <param name="Own">The gear the player has already and wants to use where it is good enough, or nothing.</param>
public sealed record SetRequest(BuildGuide Guide, string? StageId, int Level, double Budget, SetGoal Goal, IReadOnlyDictionary<GearSlot, string> Own)
{
    /// <summary>
    /// Gets the character that is played when it can play this build, or null.
    /// </summary>
    public CharacterState? Played { get; init; }

    /// <summary>
    /// Gets a value indicating whether the set is for the passives, gems and jewels of <see cref="Played"/>, and not for those of the guide.
    /// </summary>
    public bool IsPlayed { get; init; }

    /// <summary>
    /// Gets the skill whose damage counts, or null for the strongest one of the guide.
    /// </summary>
    public string? MainSkill { get; init; }

    /// <summary>
    /// Gets how much item rarity is wanted.
    /// </summary>
    public SetRarity Rarity { get; init; }

    /// <summary>
    /// Gets a value indicating whether uniques that the guide doesn't name may be in the set.
    /// </summary>
    public bool IsTryingUniques { get; init; } = true;

    /// <summary>
    /// Gets the money as the player typed it in. What it is worth in Exalted Orbs changes every day, and that alone is no reason to start again.
    /// </summary>
    public decimal? Money { get; init; }

    /// <summary>
    /// Gets the currency of the money.
    /// </summary>
    public string? Currency { get; init; }
}
