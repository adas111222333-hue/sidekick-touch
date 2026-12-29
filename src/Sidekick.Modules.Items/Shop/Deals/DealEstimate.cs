namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Works out what an item would sell for from the prices of others like it.
/// </summary>
internal static class DealEstimate
{
    /// <summary>
    /// With fewer others like an item, their prices are only luck.
    /// </summary>
    public const int FewestOthers = 3;

    /// <summary>
    /// The cheapest ones can be mistakes too, or have something wrong with them. So the price counts that a quarter of them is below.
    /// </summary>
    private const double Share = 0.25;

    /// <summary>
    /// How much more an item costs with every point of its score. Without this, others that are only just good enough make it look too cheap.
    /// </summary>
    private const double Slope = 0.04;

    /// <summary>
    /// The most that is added for being better.
    /// </summary>
    private const double MostAdded = 0.7;

    /// <summary>
    /// Up to this many points less, another item is as good.
    /// </summary>
    private const double AsGood = 2;

    /// <summary>
    /// How many of those that are as good can be a mistake. Nobody pays more than for the next one.
    /// </summary>
    private const int MostMistakes = 2;

    /// <summary>
    /// From this many times its price on, an item is most likely worth less than it seems.
    /// </summary>
    private const double Unlikely = 5;

    /// <summary>
    /// How much of the rest counts.
    /// </summary>
    private const double UnlikelyShare = 0.4;

    /// <summary>
    /// Lowers a price that is too good to be true. The bigger the profit looks, the more likely the others only hope for that much, or the item lacks something.
    /// </summary>
    /// <param name="price">What the item costs.</param>
    /// <param name="worth">What others like it cost.</param>
    /// <param name="guess">What it should be worth after everything that was seen before.</param>
    public static decimal BeCareful(decimal price, decimal worth, decimal guess)
    {
        var both = Math.Min((double)worth, Math.Sqrt((double)worth * (double)guess));
        var factor = both / (double)price;
        return price * (decimal)(factor > Unlikely ? Unlikely * Math.Pow(factor / Unlikely, UnlikelyShare) : factor);
    }

    /// <summary>
    /// Gets the price.
    /// </summary>
    /// <param name="others">The others: what each costs, and how many points the score of the item is above its own.</param>
    /// <returns>The price in the same currency, or null when there are too few others.</returns>
    public static double? Get(IReadOnlyCollection<(double Price, double Ahead)> others)
    {
        if (others.Count < FewestOthers) return null;

        var usual = others.Select(x => x.Price * Math.Exp(Math.Clamp(x.Ahead * Slope, -MostAdded, MostAdded))).Order().ElementAt((int)(others.Count * Share));
        var good = others.Where(x => x.Ahead <= AsGood).Select(x => x.Price).Order().ToList();
        return good.Count > MostMistakes ? Math.Min(usual, good[MostMistakes]) : usual;
    }
}
