using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The differences between two stages of a guide: what to add, what to drop and what to respec.
/// </summary>
public sealed record StageChange
{
    /// <summary>The stage before.</summary>
    public required BuildStage From { get; init; }

    /// <summary>The stage after.</summary>
    public required BuildStage To { get; init; }

    /// <summary>Skills that are new.</summary>
    public IReadOnlyList<StageSkill> NewSkills { get; init; } = [];

    /// <summary>Skills that are not used any more.</summary>
    public IReadOnlyList<StageSkill> DroppedSkills { get; init; } = [];

    /// <summary>Skills that stay but get other supports or another weapon set.</summary>
    public IReadOnlyList<SkillChange> ChangedSkills { get; init; } = [];

    /// <summary>Passives to take.</summary>
    public IReadOnlyList<PassiveNode> NewPassives { get; init; } = [];

    /// <summary>Passives to give back. When the character's passives are known, only those it really has.</summary>
    public IReadOnlyList<PassiveNode> RefundedPassives { get; init; } = [];

    /// <summary>Items that are new or different.</summary>
    public IReadOnlyList<StageItem> NewGear { get; init; } = [];

    /// <summary>True when nothing changes.</summary>
    public bool IsEmpty => NewSkills.Count + DroppedSkills.Count + ChangedSkills.Count + NewPassives.Count + RefundedPassives.Count + NewGear.Count == 0;
}
