using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// What the guide wants in a slot, and what the character wears there.
/// </summary>
public sealed record GearSlotAdvice
{
    /// <summary>The slot.</summary>
    public GearSlot Slot { get; init; }

    /// <summary>What the guide wants, the first choice first. Empty when the guide has nothing for this slot.</summary>
    public IReadOnlyList<StageItem> Wanted { get; init; } = [];

    /// <summary>The item the character wears, or null when it isn't known.</summary>
    public CopiedItem? Equipped { get; init; }

    /// <summary>How good the worn item is for the guide, 0 to 100. Null when nothing is worn or the guide wants nothing.</summary>
    public int? Score { get; init; }

    /// <summary>Wanted stats the worn item doesn't have. All of them when nothing is worn.</summary>
    public IReadOnlyList<string> Missing { get; init; } = [];

    /// <summary>One short sentence, e.g. "Missing: cold resistance, life".</summary>
    public string Summary { get; init; } = "";
}
