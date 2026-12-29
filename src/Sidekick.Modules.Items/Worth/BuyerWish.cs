namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// Something buyers look for on an item.
/// </summary>
/// <param name="Name">Its name in a sentence, like "cast speed".</param>
/// <param name="Weight">How much they care, 1 for what they look at first. The damage of a weapon counts for several other stats.</param>
/// <param name="Sum">What to do when the item has more than one of the stats.</param>
/// <param name="Stats">The stats in the words of the game with # for the numbers.</param>
internal sealed record BuyerWish(string Name, double Weight, WishSum Sum, IReadOnlyList<string> Stats);
