using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What others like an item cost.
/// </summary>
/// <param name="Worth">What a buyer has to pay instead, in Exalted Orbs.</param>
/// <param name="Total">How many others there are.</param>
/// <param name="UsualAge">How long the cheap ones of them are on sale, half of them for less.</param>
internal sealed record DealComparison(decimal Worth, int Total, TimeSpan UsualAge)
{
    /// <summary>
    /// With fewer others, a price is only what somebody hopes for.
    /// </summary>
    private const int FewestOthers = 3;

    /// <summary>
    /// How many of the cheapest can be mistakes or finds themselves. They are gone soon, so they don't make the price.
    /// </summary>
    private const int MostOutliers = 2;

    /// <summary>
    /// An offer below this part of the price two places later is such a mistake.
    /// </summary>
    private const decimal OutlierShare = 0.5m;

    /// <summary>
    /// Compares an item with others.
    /// </summary>
    /// <param name="others">The cheapest others, without the item and without what its seller has too.</param>
    /// <param name="total">How many others there are.</param>
    /// <param name="rates">What the currencies are worth.</param>
    /// <param name="now">The time.</param>
    /// <returns>Null when there is too little to compare with.</returns>
    public static DealComparison? Create(IReadOnlyList<TradeResult> others, int total, ShopRates rates, DateTimeOffset now)
    {
        var prices = others
            .Select(x => (Price: x.Listing.Price is { Amount: > 0 } price ? rates.Convert(price.Amount, price.Currency, ShopRates.Exalted) : null, x.Listing.Indexed))
            .Where(x => x.Price != null)
            .OrderBy(x => x.Price)
            .ToList();
        if (prices.Count < FewestOthers) return null;

        var first = 0;
        while (first < MostOutliers && first + 2 < prices.Count && prices[first].Price < prices[first + 2].Price * OutlierShare) first++;
        return new DealComparison(prices[first].Price!.Value, total, GetUsualAge(others, now));
    }

    /// <summary>
    /// Gets how long items are on sale, half of them for less.
    /// </summary>
    /// <param name="others">The items, at least one.</param>
    /// <param name="now">The time.</param>
    public static TimeSpan GetUsualAge(IEnumerable<TradeResult> others, DateTimeOffset now)
    {
        var ages = others.Select(x => now - x.Listing.Indexed).Order().ToList();
        return ages[ages.Count / 2];
    }
}
