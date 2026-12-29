namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Turns the prices of the cheapest offers into a range.
/// </summary>
internal static class PriceSpread
{
    /// <summary>
    /// An offer that costs less than this share of the ones after it is a mistake, a trap or gone in a second. Nobody gets that price for long.
    /// </summary>
    private const double Suspicious = 0.4;

    /// <summary>
    /// More than this many offers can't all be mistakes.
    /// </summary>
    private const int MostIgnored = 2;

    /// <summary>
    /// How many offers after a cheap one say whether it is too cheap.
    /// </summary>
    private const int Neighbours = 4;

    /// <summary>
    /// With fewer offers left, there is nothing to compare a cheap one with.
    /// </summary>
    private const int FewestLeft = 3;

    /// <summary>
    /// How many offers further the price is that one can ask for with some patience.
    /// </summary>
    private const int Patience = 4;

    /// <summary>
    /// Asking for more than this many times the cheapest is only hoping.
    /// </summary>
    private const decimal WidestRange = 3;

    /// <summary>
    /// Reads the prices.
    /// </summary>
    /// <param name="prices">The prices, the lowest first.</param>
    /// <returns>The range, and how many of the first prices don't count. Null when there are no prices.</returns>
    public static (decimal Low, decimal High, int Ignored)? Read(IReadOnlyList<decimal> prices)
    {
        if (prices.Count == 0) return null;

        var ignored = 0;
        for (var i = 0; i < MostIgnored && prices.Count - i - 1 >= FewestLeft; i++)
        {
            var next = prices.Skip(i + 1).Take(Neighbours).ToList();
            if ((double)prices[i] < Suspicious * (double)next[next.Count / 2]) ignored = i + 1;
        }

        var low = prices[ignored];
        var high = Math.Min(prices[Math.Min(prices.Count - 1, ignored + Patience)], low * WidestRange);
        return (low, high, ignored);
    }
}
