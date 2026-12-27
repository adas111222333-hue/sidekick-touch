using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// An item compared with what the guide wants in one slot, and with what is worn there.
/// </summary>
public sealed record SlotVerdict
{
    /// <summary>The slot.</summary>
    public GearSlot Slot { get; init; }

    /// <summary>The short answer for this slot.</summary>
    public VerdictKind Kind { get; init; }

    /// <summary>0 to 100: how much of what the guide wants the item has.</summary>
    public int Score { get; init; }

    /// <summary>What the guide wants here, or null when it says nothing about this slot.</summary>
    public StageItem? Wanted { get; init; }

    /// <summary>True when it is the unique the guide names.</summary>
    public bool IsBuildUnique { get; init; }

    /// <summary>True when it has the base type the guide names. Null when the guide names none.</summary>
    public bool? IsBuildBase { get; init; }

    /// <summary>The wanted stats, with those the item has first.</summary>
    public IReadOnlyList<StatMatch> Stats { get; init; } = [];

    /// <summary>The item worn there now, or null when it isn't known.</summary>
    public CopiedItem? Equipped { get; init; }

    /// <summary>Score of the worn item, or null when it isn't known.</summary>
    public int? EquippedScore { get; init; }

    /// <summary>True when it is better than the worn item, false when it is worse, null when they are about the same or nothing is known.</summary>
    public bool? IsUpgrade { get; init; }

    /// <summary>Why a part of the build stops working with it, or null. Good stats don't help then.</summary>
    public string? Misfit { get; init; }

    /// <summary>The differences to the worn item that matter, e.g. "+24 life", "-12% fire resistance".</summary>
    public IReadOnlyList<string> Differences { get; init; } = [];
}
