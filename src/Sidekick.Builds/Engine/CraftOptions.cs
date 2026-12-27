using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// What crafting can make of an item.
/// </summary>
public sealed record CraftOptions
{
    /// <summary>The slot where the item is worth the most for the character, or null when that isn't known.</summary>
    public GearSlot? Slot { get; init; }

    /// <summary>What the item does as it is, instead of the worn one. Null without a character.</summary>
    public NumbersChange? AsItIs { get; init; }

    /// <summary>How many prefixes it has.</summary>
    public int Prefixes { get; init; }

    /// <summary>How many suffixes it has.</summary>
    public int Suffixes { get; init; }

    /// <summary>How many of each it can have when it is rare.</summary>
    public int Most { get; init; } = 3;

    /// <summary>True when not every line of the item is known, so the number of prefixes and suffixes can be wrong.</summary>
    public bool IsGuess { get; init; }

    /// <summary>Every tier of everything that can be added.</summary>
    public IReadOnlyList<CraftModifier> Modifiers { get; init; } = [];

    /// <summary>How many prefixes can be added.</summary>
    public int OpenPrefixes => Math.Max(0, Most - Prefixes);

    /// <summary>How many suffixes can be added.</summary>
    public int OpenSuffixes => Math.Max(0, Most - Suffixes);
}
