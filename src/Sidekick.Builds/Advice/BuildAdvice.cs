using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Everything the UI shows for a character that follows a guide, worked out in one go. Never changes, ask for a new one after a change.
/// </summary>
public sealed record BuildAdvice
{
    /// <summary>The guide.</summary>
    public required BuildGuide Guide { get; init; }

    /// <summary>The character.</summary>
    public required CharacterState Character { get; init; }

    /// <summary>The stage the character is in.</summary>
    public required BuildStage Stage { get; init; }

    /// <summary>Why it is this stage.</summary>
    public StageReason StageReason { get; init; }

    /// <summary>The stage after it, or null for the last one.</summary>
    public BuildStage? NextStage { get; init; }

    /// <summary>The short list of what to do next, the most important first. See <see cref="AdviceOptions.MaxSteps"/>.</summary>
    public IReadOnlyList<NextStep> NextSteps { get; init; } = [];

    /// <summary>All steps, done ones included.</summary>
    public IReadOnlyList<NextStep> AllSteps { get; init; } = [];

    /// <summary>The skills per weapon set.</summary>
    public required SkillsAdvice Skills { get; init; }

    /// <summary>The spirit budget.</summary>
    public required SpiritAdvice Spirit { get; init; }

    /// <summary>The passives.</summary>
    public required PassivesAdvice Passives { get; init; }

    /// <summary>Whether everything is in the right weapon set.</summary>
    public required WeaponSetsAdvice WeaponSets { get; init; }

    /// <summary>The gear per slot.</summary>
    public required GearAdvice Gear { get; init; }

    /// <summary>Everything the stage wants that comes from drops or shops, in the order to get it.</summary>
    public IReadOnlyList<WantedItem> WantedItems { get; init; } = [];

    /// <summary>What an item for each slot must have, so that the build keeps working.</summary>
    public IReadOnlyDictionary<Models.GearSlot, GearNeed> Needs { get; init; } = new Dictionary<Models.GearSlot, GearNeed>();

    /// <summary>The attributes that gems and gear need.</summary>
    public required AttributesAdvice Attributes { get; init; }

    /// <summary>The resistances.</summary>
    public required ResistancesAdvice Resistances { get; init; }

    /// <summary>The campaign checklist.</summary>
    public required CampaignAdvice Campaign { get; init; }

    /// <summary>What changes when moving to the next stage, or null for the last one.</summary>
    public StageChange? NextStageChange { get; init; }
}
