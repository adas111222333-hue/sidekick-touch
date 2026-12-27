using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Craft;

/// <summary>
/// Knows whether something can be added to an item at all.
/// </summary>
internal static class CraftableItem
{
    private static readonly string[] Final = ["Corrupted", "Twice Corrupted", "Mirrored", "Sanctified", "Unidentified"];

    /// <summary>
    /// Whether it is a kind of item that players craft: gear and jewels, but not flasks, charms and waystones.
    /// </summary>
    /// <param name="items">Knows where items are worn.</param>
    /// <param name="item">The item.</param>
    public static bool IsKnown(IItemAdvisor items, CopiedItem item) => item.ItemClass == "Jewels" || items.GetSlots(item).Any(x => !x.IsFlaskOrCharm());

    /// <summary>
    /// Gets what keeps an item from being changed, like "Corrupted", or null.
    /// </summary>
    /// <param name="item">The item.</param>
    public static string? GetObstacle(CopiedItem item) => item.Text.Split('\n').Select(x => x.Trim()).FirstOrDefault(Final.Contains);
}
