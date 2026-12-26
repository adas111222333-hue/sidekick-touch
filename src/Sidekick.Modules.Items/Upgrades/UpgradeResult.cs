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
    /// How many there are on the trade site.
    /// </summary>
    public int Total { get; init; }

    /// <summary>
    /// The search on the trade site, to open it there.
    /// </summary>
    public string? QueryId { get; init; }

    /// <summary>
    /// What was looked for, short enough to read.
    /// </summary>
    public IReadOnlyList<string> LookedFor { get; init; } = [];

    /// <summary>
    /// Whether the trade site sorted by the best stats, and not only by the price. It only does that for players who signed in.
    /// </summary>
    public bool IsBestFirst { get; init; }

    /// <summary>
    /// Why there is nothing, or null.
    /// </summary>
    public string? Problem { get; init; }
}
