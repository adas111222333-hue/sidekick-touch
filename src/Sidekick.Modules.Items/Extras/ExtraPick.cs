using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// Something to put into or onto a worn item.
/// </summary>
/// <param name="Slot">The slot of the item.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Name">The name of the rune, or of the passive.</param>
/// <param name="Text">What it does, one line for each stat.</param>
/// <param name="Count">How many of it.</param>
/// <param name="Price">What all of them cost in Exalted Orbs, or null when that isn't known.</param>
/// <param name="Change">What one of it does for the character on its own.</param>
public sealed record ExtraPick(GearSlot Slot, ExtraKind Kind, string Name, string Text, int Count, double? Price, NumbersChange? Change)
{
    /// <summary>
    /// The emotions for an anoint, by the names they are traded with.
    /// </summary>
    public IReadOnlyList<string> Needs { get; init; } = [];

    /// <summary>
    /// Whether the guide names it.
    /// </summary>
    public bool IsFromGuide { get; init; }
}
