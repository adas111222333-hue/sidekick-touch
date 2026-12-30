namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What speaks against an item besides its numbers: its price, and the trouble to replace something the player has already.
/// </summary>
/// <param name="Budget">The money in Exalted Orbs.</param>
public sealed record SetCosts(double Budget)
{
    /// <summary>
    /// Of two sets that are about the same, the cheaper one is better.
    /// </summary>
    private const double PriceWeight = 0.03;

    /// <summary>
    /// The same for an item that replaces a good one. All of the money for a tenth more damage is a bad deal.
    /// </summary>
    private const double SwapPriceWeight = 0.1;

    /// <summary>
    /// What a swap has to bring at least, whatever it costs. Nobody goes shopping for less than this part of the damage or the toughness, and without it
    /// every look at the market would bring another set.
    /// </summary>
    private const double SwapWeight = 0.04;

    /// <summary>
    /// An empty slot is worse than the numbers say. The player can put anything in there.
    /// </summary>
    private const double EmptyWeight = 0.1;

    /// <summary>
    /// Gets what an item costs, in the points of <see cref="SetRating"/>.
    /// </summary>
    /// <param name="item">The item, or null for an empty slot.</param>
    /// <param name="hasOwn">Whether the player has something for this slot.</param>
    public double Get(SetItem? item, bool hasOwn)
    {
        var isSwap = hasOwn && item is not { IsMine: true };
        return ((isSwap ? SwapPriceWeight : PriceWeight) * (item?.Price ?? 0) / Math.Max(1, Budget)) + (isSwap ? SwapWeight : 0) + (item == null ? EmptyWeight : 0);
    }
}
