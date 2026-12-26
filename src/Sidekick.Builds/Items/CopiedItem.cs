using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// An item copied from the game with Ctrl+C, read as far as needed to compare it with a guide.
/// </summary>
public sealed record CopiedItem
{
    /// <summary>The text it was read from.</summary>
    public string Text { get; init; } = "";

    /// <summary>The item class as in the text, e.g. "Rings".</summary>
    public string ItemClass { get; init; } = "";

    /// <summary>The rarity in English, e.g. "Rare".</summary>
    public string Rarity { get; init; } = "";

    /// <summary>The name, or the base type for items without one.</summary>
    public string Name { get; init; } = "";

    /// <summary>The base type, or null when it isn't known.</summary>
    public string? BaseType { get; init; }

    /// <summary>True for uniques.</summary>
    public bool IsUnique { get; init; }

    /// <summary>True when the text was not identified yet.</summary>
    public bool IsUnidentified { get; init; }

    /// <summary>Character level needed, 0 when there is none.</summary>
    public int RequiredLevel { get; init; }

    /// <summary>Attributes needed.</summary>
    public AttributeValues RequiredAttributes { get; init; }

    /// <summary>The stat lines, implicit ones and runes included, without marks such as "(implicit)".</summary>
    public IReadOnlyList<string> Stats { get; init; } = [];

    /// <summary>Numbers of the item that can be compared.</summary>
    public ItemNumbers Numbers { get; init; } = new();

    /// <summary>Number of rune sockets.</summary>
    public int Sockets { get; init; }
}
