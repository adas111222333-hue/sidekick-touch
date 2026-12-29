using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// One thing to do next.
/// </summary>
public sealed record NextStep
{
    /// <summary>Id that stays the same while the step is the same, so it can be ticked and lists don't jump.</summary>
    public string Id { get; init; } = "";

    /// <summary>What it is about.</summary>
    public StepKind Kind { get; init; }

    /// <summary>The thing to do in a few words, e.g. "Cut Earthquake".</summary>
    public string Title { get; init; } = "";

    /// <summary>One short sentence more, or null.</summary>
    public string? Detail { get; init; }

    /// <summary>When or why, in a few words for a badge, e.g. "Level 12" or "In this area".</summary>
    public string? When { get; init; }

    /// <summary>How soon.</summary>
    public StepUrgency Urgency { get; init; }

    /// <summary>True when the player can tick it, see <see cref="IBuildSession.TickAsync"/>. Steps that aren't ticked go away on their own.</summary>
    public bool CanTick { get; init; }

    /// <summary>True when it is done. Only in <see cref="BuildAdvice.AllSteps"/>, done steps are not in the short list.</summary>
    public bool IsDone { get; init; }

    /// <summary>Character level at which it can be done, when it has one.</summary>
    public int? Level { get; init; }

    /// <summary>The gem to cut.</summary>
    public string? GemId { get; init; }

    /// <summary>The gem level to cut, or to use, when it matters.</summary>
    public int? GemLevel { get; init; }

    /// <summary>The passives to take, in order.</summary>
    public IReadOnlyList<int> NodeIds { get; init; } = [];

    /// <summary>The weapon set of each passive in <see cref="NodeIds"/>, or empty when they are all in <see cref="WeaponSet"/>.</summary>
    public IReadOnlyList<int> NodeSets { get; init; } = [];

    /// <summary>0 for passives that count for both weapon sets, or the weapon set.</summary>
    public int WeaponSet { get; init; }

    /// <summary>The campaign reward.</summary>
    public string? RewardId { get; init; }

    /// <summary>The option of the reward to pick, when there is a choice and the guide says which.</summary>
    public int? RewardOptionIndex { get; init; }

    /// <summary>The gear slot.</summary>
    public GearSlot? Slot { get; init; }

    /// <summary>The stage to move to.</summary>
    public string? StageId { get; init; }
}
