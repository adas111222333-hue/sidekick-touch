using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Items;

/// <summary>
/// A wanted stat compared with an item.
/// </summary>
/// <param name="Wanted">The stat the guide wants.</param>
/// <param name="ItemText">The line of the item that fits, or null when it is missing.</param>
/// <param name="ItemValue">The number in that line.</param>
/// <param name="Share">How close the item's number is to the guide's, 0 to 1. 1 when the guide gives no number.</param>
public sealed record StatMatch(WantedStat Wanted, string? ItemText, double? ItemValue, double Share)
{
    /// <summary>True when the item has the stat.</summary>
    public bool IsMatch => ItemText != null;
}
