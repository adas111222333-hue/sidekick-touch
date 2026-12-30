namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// Something buyers look for on an item.
/// </summary>
/// <param name="Name">Its name in a sentence, like "cast speed".</param>
/// <param name="Weight">How much they care, 1 for what they look at first. The damage of a weapon counts for several other stats.</param>
/// <param name="Sum">What to do when the item has more than one of the stats.</param>
/// <param name="Stats">The stats in the words of the game with # for the numbers.</param>
internal sealed record BuyerWish(string Name, double Weight, WishSum Sum, IReadOnlyList<string> Stats)
{
    /// <summary>
    /// Gets a value indicating whether a top roll sells an item, whatever else is on it. Gloves with +2 to melee skills and nothing else that is special
    /// still cost more than a Divine Orb.
    /// </summary>
    public bool SellsAlone { get; init; }
}
