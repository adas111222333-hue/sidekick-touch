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
    /// The same for damage and toughness together, in percent.
    /// </summary>
    private const double PercentForTenfoldPrice = 10;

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
        UpgradeSort.Damage => offers.OrderByDescending(x => x.Effect?.Damage ?? double.MinValue).ThenBy(x => x.Price ?? double.MaxValue).ToList(),
        UpgradeSort.Toughness => offers.OrderByDescending(x => x.Effect?.Toughness ?? double.MinValue).ThenBy(x => x.Price ?? double.MaxValue).ToList(),
        UpgradeSort.Cheapest => offers.OrderBy(x => x.Price ?? double.MaxValue).ThenByDescending(x => x.Score).ToList(),
        _ when offers.Any(x => x.Effect != null) => offers.OrderBy(x => x.Price == null).ThenByDescending(x => GetValue(x, x.Effect?.Worth ?? 0)).ToList(),
        _ => offers.OrderBy(x => x.Price == null).ThenByDescending(x => GetValue(x, x.Score)).ToList(),
    };

    /// <summary>
    /// The points, less what the price has to bring. Prices grow much faster than stats, so it is the number of digits that counts.
    /// </summary>
    /// <param name="offer">The offer.</param>
    /// <param name="gain">What it brings, in percent when that was worked out for the character, else in points.</param>
    public static double GetValue(UpgradeOffer offer, double gain) => gain - ((offer.Effect == null ? PointsForTenfoldPrice : PercentForTenfoldPrice) * GetDigits(offer.Price ?? 0));

    private static double GetDigits(double price) => Math.Log10(Math.Max(SmallChange, price));
}
