using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Writes a range of prices the way a player says it: "15 to 20 ex".
/// </summary>
public static class PriceText
{
    /// <summary>
    /// Gets both ends of a range in the same currency.
    /// </summary>
    /// <param name="rates">What the currencies are worth.</param>
    /// <param name="low">The lower price in Exalted Orbs.</param>
    /// <param name="high">The higher price in Exalted Orbs, or null when there is only one.</param>
    /// <returns>The amounts, and the id of their currency. The second one is null when it reads the same as the first.</returns>
    public static (decimal Low, decimal? High, string Currency) Get(ShopRates rates, decimal low, decimal? high)
    {
        var (most, currency) = rates.GetUsual(high ?? low);
        var least = rates.Convert(low, ShopRates.Exalted, currency) ?? low;
        var (from, to) = (Round(least), Round(most));
        return (from, high == null || ShopRates.Format(from) == ShopRates.Format(to) ? null : to, currency);
    }

    /// <summary>
    /// Writes a range as text.
    /// </summary>
    /// <param name="rates">What the currencies are worth.</param>
    /// <param name="low">The lower price in Exalted Orbs.</param>
    /// <param name="high">The higher price in Exalted Orbs, or null when there is only one.</param>
    public static string Describe(ShopRates rates, decimal low, decimal? high)
    {
        var (from, to, currency) = Get(rates, low, high);
        return $"{ShopRates.Format(from)}{(to is { } most ? $" to {ShopRates.Format(most)}" : "")} {ShopRates.GetShortName(currency)}";
    }

    /// <summary>
    /// Nobody asks for 17.38 orbs, and an estimate isn't that exact anyway.
    /// </summary>
    private static decimal Round(decimal amount) => amount switch
    {
        >= 100 => Math.Round(amount / 5) * 5,
        >= 10 => Math.Round(amount),
        >= 1 => Math.Round(amount, 1),
        _ => amount,
    };
}
