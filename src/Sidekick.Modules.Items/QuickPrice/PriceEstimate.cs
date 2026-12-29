using Sidekick.Apis.Poe.Trade.Results;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// What an item is worth, with what that is based on. All prices are in Exalted Orbs, for one item and not for the stack.
/// </summary>
public sealed record PriceEstimate
{
    /// <summary>
    /// Where the price comes from.
    /// </summary>
    public PriceSource Source { get; init; }

    /// <summary>
    /// The price it sells for fast, or null when there is nothing to compare with.
    /// </summary>
    public decimal? Low { get; init; }

    /// <summary>
    /// The price to ask for with some patience. The same as <see cref="Low"/> when there is only one price.
    /// </summary>
    public decimal? High { get; init; }

    /// <summary>
    /// How much it can be trusted.
    /// </summary>
    public PriceConfidence Confidence { get; init; }

    /// <summary>
    /// Why it can be trusted or not, in a few words for the player.
    /// </summary>
    public string Note { get; init; } = "";

    /// <summary>
    /// How many items like it are on sale.
    /// </summary>
    public int Total { get; init; }

    /// <summary>
    /// Whether the search had to ask for less than the item has. Then it can be worth more.
    /// </summary>
    public bool IsLoose { get; init; }

    /// <summary>
    /// What the items on sale have in common with it, in the words of the item. Empty when it was looked for by its name.
    /// </summary>
    public IReadOnlyList<string> LookedFor { get; init; } = [];

    /// <summary>
    /// The search on the trade site, or null.
    /// </summary>
    public TradeSearchResult? Search { get; init; }

    /// <summary>
    /// The cheapest items like it.
    /// </summary>
    public IReadOnlyList<TradeResult> Offers { get; init; } = [];

    /// <summary>
    /// The ids of offers that are too cheap to be meant seriously, so they don't count.
    /// </summary>
    public IReadOnlySet<string> Ignored { get; init; } = new HashSet<string>();

    /// <summary>
    /// How many searches it took.
    /// </summary>
    public int Searches { get; init; }

    /// <summary>
    /// The one number to use when a range is too much, for example to sort by it.
    /// </summary>
    public decimal? Middle => Low is { } low && High is { } high ? (decimal)Math.Sqrt((double)low * (double)high) : Low;
}
