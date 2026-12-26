using Sidekick.Apis.Poe.Trade.Results;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// What items like the checked one cost.
/// </summary>
/// <param name="Cheapest">The lowest price, or null when nothing like it is on sale.</param>
/// <param name="Usual">What a few of the cheapest ones cost at most, or null when it is the same.</param>
/// <param name="Total">How many are on sale.</param>
/// <param name="IsLoose">Whether the search had to be made easier to find any.</param>
/// <param name="LookedFor">The stats it is about, in the words of the item. Empty when the item was searched by its name.</param>
public sealed record QuickPriceEstimate(Price? Cheapest, Price? Usual, int Total, bool IsLoose, IReadOnlyList<string> LookedFor);
