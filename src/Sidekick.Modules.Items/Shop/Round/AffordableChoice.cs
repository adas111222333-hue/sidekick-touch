using Sidekick.Builds.Advice;
using Sidekick.Builds.Models;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// Looks for a rare item where the unique of the guide costs more than the player has. Without that, the slot would stay as weak as it is.
/// </summary>
/// <param name="finder">Knows what the guide has for a slot.</param>
/// <param name="market">Knows what uniques cost.</param>
public sealed class AffordableChoice(UpgradeFinder finder, MarketPrices market)
{
    /// <summary>
    /// Some sell below the usual price, so a unique that costs a bit more is still worth a search.
    /// </summary>
    private const double Hope = 1.25;

    /// <summary>
    /// Gets the choice that fits the money.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="options">What the player chose. A choice of the player always counts.</param>
    /// <param name="advice">The character and its build.</param>
    /// <param name="budget">The money in Exalted Orbs, or null for any price.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>The choice for the options, and the name of the unique that is too expensive. Both are null when nothing changes.</returns>
    public async Task<(string? Choice, string? TooExpensive)> GetAsync(GearSlot slot, UpgradeOptions options, BuildAdvice advice, int? budget, CancellationToken cancellationToken)
    {
        if (budget is not { } money || options.Choice != null) return (null, null);

        var choices = finder.GetChoices(slot, advice);
        if (choices.Count == 0 || !choices[0].IsUnique || choices.FirstOrDefault(x => !x.IsUnique) is not { Id: { } rare }) return (null, null);

        var unique = choices[0].Id;
        var price = (await market.FindAsync([unique], cancellationToken)).GetValueOrDefault(unique)?.Price;
        return price > (decimal)(money * Hope) ? (rare, unique) : (null, null);
    }
}
