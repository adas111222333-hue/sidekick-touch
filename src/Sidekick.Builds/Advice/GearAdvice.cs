using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The gear of the stage.
/// </summary>
public sealed record GearAdvice
{
    /// <summary>All slots that the guide uses or where the character wears something, in the usual order.</summary>
    public IReadOnlyList<GearSlotAdvice> Slots { get; init; } = [];

    /// <summary>The slots that are furthest behind, the worst first.</summary>
    public IReadOnlyList<GearSlot> FurthestBehind { get; init; } = [];

    /// <summary>True when no gear of the character is known yet, so the UI can explain how to add it (copy each item with Ctrl+C).</summary>
    public bool NoGearKnown { get; init; }
}
