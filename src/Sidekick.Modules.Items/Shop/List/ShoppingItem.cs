using Sidekick.Builds.Advice;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// Something a build wants that can be bought.
/// </summary>
public sealed record ShoppingItem
{
    /// <summary>
    /// The same for the same thing in every list, to remember that the player has it.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// The part of the list it belongs to.
    /// </summary>
    public required ShoppingKind Kind { get; init; }

    /// <summary>
    /// What to buy: the name of a unique, gem or rune, or the base type.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The base type, or null when any will do.
    /// </summary>
    public string? BaseType { get; init; }

    /// <summary>
    /// The class of the item as in the game, e.g. "Rings".
    /// </summary>
    public string? ItemClass { get; init; }

    /// <summary>
    /// Whether it is a unique.
    /// </summary>
    public bool IsUnique { get; init; }

    /// <summary>
    /// The gear slot, or null for everything else.
    /// </summary>
    public GearSlot? Slot { get; init; }

    /// <summary>
    /// How many are needed.
    /// </summary>
    public int Count { get; init; } = 1;

    /// <summary>
    /// Where it goes: "Ring 1", "in Earthquake".
    /// </summary>
    public string Place { get; init; } = "";

    /// <summary>
    /// The stats to look for, as the guide writes them.
    /// </summary>
    public IReadOnlyList<string> Stats { get; init; } = [];

    /// <summary>
    /// What the guide would also be happy with.
    /// </summary>
    public IReadOnlyList<string> Alternatives { get; init; } = [];

    /// <summary>
    /// What the author says about it, or null.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// Whether the character has it already, as far as that is known.
    /// </summary>
    public bool IsOwned { get; init; }

    /// <summary>
    /// The step of the build to tick it, so the build pages know about it too. Null for small things that only the shop remembers.
    /// </summary>
    public NextStep? Step { get; init; }

    /// <summary>
    /// What the character wears there now, or null.
    /// </summary>
    public string? Worn { get; init; }

    /// <summary>
    /// How good the worn item is for the build in percent, or null when it isn't known.
    /// </summary>
    public int? WornScore { get; init; }

    /// <summary>
    /// Whether the author says when to get it. Otherwise it is only the usual order.
    /// </summary>
    public bool HasAuthorsPlace { get; init; }

    /// <summary>
    /// The level from which it can be used when the character isn't there yet, else null.
    /// </summary>
    public int? FromLevel { get; init; }

    /// <summary>
    /// Whether poe.ninja can know the price by the name. Rare items have no usual price, they need a search.
    /// </summary>
    public bool HasMarketPrice => IsUnique || Kind is ShoppingKind.Lineage or ShoppingKind.Rune or ShoppingKind.Emotion or ShoppingKind.Uncut;
}
