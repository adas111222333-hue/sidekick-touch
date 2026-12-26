using Sidekick.Builds.Models;

namespace Sidekick.Builds.Guides;

/// <summary>
/// What the stage wants in a gear slot.
/// </summary>
public sealed record StageItem
{
    /// <summary>The slot. Weapon sets are slots of their own.</summary>
    public GearSlot Slot { get; init; }

    /// <summary>Name of the unique, or null when any item with the right stats is fine.</summary>
    public string? UniqueName { get; init; }

    /// <summary>The base type, e.g. "Withered Wand". Null when the guide doesn't say.</summary>
    public string? BaseType { get; init; }

    /// <summary>The item class, e.g. "Wands". Null when it can't be derived.</summary>
    public string? ItemClass { get; init; }

    /// <summary>Wanted stats, the most important first.</summary>
    public IReadOnlyList<WantedStat> Stats { get; init; } = [];

    /// <summary>Runes and soul cores to put in, by name.</summary>
    public IReadOnlyList<string> Runes { get; init; } = [];

    /// <summary>The notable to anoint (amulets).</summary>
    public string? Anointment { get; init; }

    /// <summary>Character level from which it is used, when the guide says so.</summary>
    public int? FromLevel { get; init; }

    /// <summary>The author's note.</summary>
    public string? Note { get; init; }

    /// <summary>The name to show: the unique, else the base type, else the item class.</summary>
    public string GetTitle() => UniqueName ?? BaseType ?? ItemClass ?? Slot.GetName();
}
