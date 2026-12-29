namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// What was found for a slot.
/// </summary>
public sealed record UpgradeResult
{
    /// <summary>
    /// The items, the best first.
    /// </summary>
    public IReadOnlyList<UpgradeOffer> Offers { get; init; } = [];

    /// <summary>
    /// How good the worn item is, on the same scale as the offers. Null when nothing is worn or known.
    /// </summary>
    public double? WornScore { get; init; }

    /// <summary>
    /// Whether the worn weapon can't be compared, because the character was loaded from a page that doesn't say its damage.
    /// </summary>
    public bool IsWornDamageUnknown { get; init; }

    /// <summary>
    /// How many there are on the trade site.
    /// </summary>
    public int Total { get; init; }

    /// <summary>
    /// The ids of all items of the search, to load more of them. Empty when there is nothing more to load.
    /// </summary>
    public IReadOnlyList<string> ListingIds { get; init; } = [];

    /// <summary>
    /// How many of them were loaded so far.
    /// </summary>
    public int Loaded { get; init; } = 10;

    /// <summary>
    /// The search on the trade site, to open it there.
    /// </summary>
    public string? QueryId { get; init; }

    /// <summary>
    /// What had to give so that there is something to find, or null.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// The base of the guide and its level, when the character can't wear it yet. Else null.
    /// </summary>
    public (string Name, int Level)? LaterBase { get; init; }

    /// <summary>
    /// What was looked for, short enough to read.
    /// </summary>
    public IReadOnlyList<string> LookedFor { get; init; } = [];

    /// <summary>
    /// Why there is nothing, or null.
    /// </summary>
    public string? Problem { get; init; }
}
