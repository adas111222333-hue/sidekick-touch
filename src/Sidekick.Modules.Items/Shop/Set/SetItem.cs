using Sidekick.Builds.Items;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Something that can go into a slot of a full set.
/// </summary>
/// <param name="Id">Says which one it is. Each item is on sale only once.</param>
/// <param name="Text">The item as the game copies it.</param>
/// <param name="Item">The item.</param>
/// <param name="Price">What it costs in Exalted Orbs. Nothing for what the player has already.</param>
/// <param name="Score">How much of what the guide wants it has, 100 is a good item with everything.</param>
/// <param name="Offer">The offer, or null for an item of the player.</param>
public sealed record SetItem(string Id, string Text, CopiedItem Item, double Price, double Score, UpgradeOffer? Offer)
{
    /// <summary>
    /// Gets when it was on sale for sure.
    /// </summary>
    public DateTimeOffset SeenAt { get; init; } = DateTimeOffset.Now;
}
