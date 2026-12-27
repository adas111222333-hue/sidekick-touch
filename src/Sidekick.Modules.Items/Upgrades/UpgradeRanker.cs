namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Puts offers in order.
/// </summary>
internal static class UpgradeRanker
{
    /// <summary>
    /// How many more points an item needs to be worth ten times the price.
    /// </summary>
    private const double PointsForTenfoldPrice = 25;

    /// <summary>
    /// Below this price in Exalted Orbs, nobody has to think about the difference.
    /// </summary>
    private const double SmallChange = 1;

    /// <summary>
    /// Sorts offers.
    /// </summary>
    /// <param name="offers">The offers in the order of the trade site.</param>
    /// <param name="sort">What comes first.</param>
    public static List<UpgradeOffer> Sort(IReadOnlyList<UpgradeOffer> offers, UpgradeSort sort) => sort switch
    {
        UpgradeSort.Best => offers.OrderByDescending(x => Math.Round(x.Score)).ThenBy(x => x.Price ?? double.MaxValue).ToList(),
        UpgradeSort.Cheapest => offers.OrderBy(x => x.Price ?? double.MaxValue).ThenByDescending(x => x.Score).ToList(),
        _ => offers.OrderBy(x => x.Price == null).ThenByDescending(GetValue).ToList(),
    };

    /// <summary>
    /// The points, less what the price has to bring. Prices grow much faster than stats, so it is the number of digits that counts.
    /// </summary>
    private static double GetValue(UpgradeOffer offer) => GetValue(offer.Score, offer.Price ?? 0);

    /// <summary>
    /// How much something is worth its price, to compare different slots.
    /// </summary>
    /// <param name="points">What it brings.</param>
    /// <param name="price">The price in Exalted Orbs.</param>
    public static double GetValue(double points, double price) => points - (PointsForTenfoldPrice * Math.Log10(Math.Max(SmallChange, price)));
}
