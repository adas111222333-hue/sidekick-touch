using Sidekick.Modules.Items.Worth;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// What can be said about the price of an item before the trade site is asked, which only allows a few searches.
/// </summary>
public sealed record PriceOutlook
{
    /// <summary>
    /// The usual price of poe.ninja, or null when it has none.
    /// </summary>
    public PriceEstimate? Usual { get; init; }

    /// <summary>
    /// Whether the trade site can be asked for it at all.
    /// </summary>
    public bool CanSearch { get; init; }

    /// <summary>
    /// Whether a search is likely to find a price that is worth the trouble.
    /// </summary>
    public bool IsWorthSearch { get; init; }

    /// <summary>
    /// What makes it good or bad, or null when there is nothing to say.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    /// What it is worth to buyers, or null when that isn't known.
    /// </summary>
    public ItemJudgement? Judgement { get; init; }
}
