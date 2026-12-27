using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Something a stage wants the character to have, with everything that is needed to look for it in a shop.
/// See <see cref="IBuildAdvisor.GetWantedItems"/>.
/// </summary>
public sealed record WantedItem
{
    /// <summary>Id that stays the same, so it can be ticked with <see cref="IBuildSession.TickAsync"/> (see <see cref="ToStep"/>) and used as a key in lists.</summary>
    public string Id { get; init; } = "";

    /// <summary>1 for what the author says to get first. Things the author's list doesn't have come after it.</summary>
    public int Place { get; init; }

    /// <summary>True when the place comes from the author's list, false when it is only the usual order.</summary>
    public bool HasAuthorsPlace { get; init; }

    /// <summary>What kind of thing it is.</summary>
    public WantedKind Kind { get; init; }

    /// <summary>The slot, or null for jewels and gems.</summary>
    public GearSlot? Slot { get; init; }

    /// <summary>The name to show: the unique, the gem, or else the base type or the item class.</summary>
    public string Name { get; init; } = "";

    /// <summary>True for uniques. Look for <see cref="Name"/> then, their stats are always the same.</summary>
    public bool IsUnique { get; init; }

    /// <summary>The base type. Null when the guide doesn't say. For normal gear it's a hint, another base of the same class with the stats is fine too.</summary>
    public string? BaseType { get; init; }

    /// <summary>The item class as in the game's item text, e.g. "Rings". Null when it can't be derived.</summary>
    public string? ItemClass { get; init; }

    /// <summary>The wanted stats, the most important first. Empty for uniques.</summary>
    public IReadOnlyList<WantedStat> Stats { get; init; } = [];

    /// <summary>What a unique does, as the guide shows it.</summary>
    public IReadOnlyList<string> UniqueStats { get; init; } = [];

    /// <summary>What goes into its sockets.</summary>
    public IReadOnlyList<WantedRune> Runes { get; init; } = [];

    /// <summary>The notable to anoint, or null.</summary>
    public string? Anointment { get; init; }

    /// <summary>The emotions for the anointment, when the guide says them.</summary>
    public IReadOnlyList<string> Emotions { get; init; } = [];

    /// <summary>How many of it. More than 1 only for jewels that are the same.</summary>
    public int Count { get; init; } = 1;

    /// <summary>True for another choice for a slot that has a better one in the list.</summary>
    public bool IsAlternative { get; init; }

    /// <summary>Character level needed to use it, 1 when it isn't known.</summary>
    public int RequiredLevel { get; init; } = 1;

    /// <summary>The first jewel socket in the tree for it, or null.</summary>
    public int? NodeId { get; init; }

    /// <summary>The gem, for <see cref="WantedKind.Gem"/>.</summary>
    public string? GemId { get; init; }

    /// <summary>The skill the gem goes into.</summary>
    public string? ForSkill { get; init; }

    /// <summary>The author's note, or what the texts of the guide say about it.</summary>
    public string? Note { get; init; }

    /// <summary>The author's own search on the trade site, or null.</summary>
    public string? TradeUrl { get; init; }

    /// <summary>What the character wears in the slot, or null when it isn't known. Always null for jewels and gems.</summary>
    public CopiedItem? Equipped { get; init; }

    /// <summary>How good the worn item is for this wish, 0 to 100. Null when nothing is known.</summary>
    public int? Score { get; init; }

    /// <summary>Wanted stats that the worn item doesn't have.</summary>
    public IReadOnlyList<string> Missing { get; init; } = [];

    /// <summary>True when the character has it: it wears it or something as good, or the player ticked it.</summary>
    public bool IsOwned { get; init; }

    /// <summary>A step to tick it, e.g. right after it was bought. An item that is worn needs none, the app sees it.</summary>
    public NextStep ToStep() => new()
    {
        Id = Id,
        Kind = Kind == WantedKind.Gem ? StepKind.SupportGem : StepKind.Gear,
        Title = Name,
        CanTick = true,
        IsDone = IsOwned,
        GemId = GemId,
        Slot = Slot,
    };
}
