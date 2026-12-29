namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// Guesses what an item is worth from the prices of all the others that were seen so far. A guess costs no search, so it decides which items are worth one.
/// </summary>
/// <param name="points">The prices by what was looked for.</param>
internal sealed class DealPrices(IReadOnlyDictionary<string, IReadOnlyList<DealPoint>> points)
{
    /// <summary>
    /// How many prices are kept for one search. The market moves, so the oldest ones go first.
    /// </summary>
    private const int MostPoints = 60;

    /// <summary>
    /// With fewer it is no use to guess.
    /// </summary>
    private const int FewestPoints = 5;

    /// <summary>
    /// How much a price rises with every point of the score, as long as there is little to go by: it doubles about every 11 points.
    /// </summary>
    private const double UsualSlope = 0.06;

    /// <summary>
    /// How many points it takes to believe something else.
    /// </summary>
    private const double SlopeTrust = 1500;

    /// <summary>
    /// How much a real comparison counts against what a single seller asks for.
    /// </summary>
    private const double ComparedWeight = 4;

    /// <summary>
    /// Prices of items that are much better or worse say little.
    /// </summary>
    private const double Near = 14;

    /// <summary>
    /// Gets the prices to keep them.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<DealPoint>> Points { get; private set; } = points;

    /// <summary>
    /// Learns from prices.
    /// </summary>
    /// <param name="huntId">What was looked for.</param>
    /// <param name="found">The prices.</param>
    public void Add(string huntId, IEnumerable<DealPoint> found) => Points = new Dictionary<string, IReadOnlyList<DealPoint>>(Points)
    {
        [huntId] = found.Concat(Points.GetValueOrDefault(huntId) ?? []).Take(MostPoints).ToList(),
    };

    /// <summary>
    /// Guesses a price.
    /// </summary>
    /// <param name="huntId">What was looked for.</param>
    /// <param name="score">How good the item is.</param>
    /// <returns>The price in Exalted Orbs, or null when too little is known.</returns>
    public double? Guess(string huntId, double score)
    {
        if (Points.GetValueOrDefault(huntId) is not { Count: >= FewestPoints } known) return null;

        // Prices grow by factors, so this is a line through their logarithms. Those of items about as good count the most.
        var all = known.Select(x => (x.Score, Price: Math.Log(Math.Max(0.1, x.Price)), Weight: (x.IsCompared ? ComparedWeight : 1) * (0.02 + Math.Exp(-Math.Pow((x.Score - score) / Near, 2) / 2)))).ToList();
        var weight = all.Sum(x => x.Weight);
        var middle = all.Sum(x => x.Weight * x.Score) / weight;
        var price = all.Sum(x => x.Weight * x.Price) / weight;
        var spread = all.Sum(x => x.Weight * Math.Pow(x.Score - middle, 2));
        var slope = (all.Sum(x => x.Weight * (x.Score - middle) * (x.Price - price)) + (UsualSlope * SlopeTrust)) / (spread + SlopeTrust);
        return Math.Exp(price + (Math.Max(0, slope) * (score - middle)));
    }
}
