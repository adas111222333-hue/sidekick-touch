namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// What a search on the trade site found out about the price of something on a shopping list.
/// </summary>
/// <param name="Price">The price in Exalted Orbs of the one that is best for its money, or null when nothing was on sale.</param>
/// <param name="Total">How many there were.</param>
/// <param name="At">When that was.</param>
public sealed record FoundPrice(decimal? Price, int Total, DateTimeOffset At);
