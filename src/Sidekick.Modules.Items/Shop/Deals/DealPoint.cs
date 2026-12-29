namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// What an item this good sold for, or is on sale for.
/// </summary>
/// <param name="Score">How good it is for its buyer.</param>
/// <param name="Price">The price in Exalted Orbs.</param>
/// <param name="IsCompared">Whether others like it were looked for. Otherwise it is only what one seller asks for.</param>
public sealed record DealPoint(double Score, double Price, bool IsCompared);
