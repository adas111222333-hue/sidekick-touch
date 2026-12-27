using Sidekick.Apis.PoeNinja.Exchange.Models;
using Sidekick.Apis.PoeNinja.Stash.Models;

namespace Sidekick.Apis.PoeNinja.Overviews;

/// <summary>
/// Gets the prices of a whole kind of items at once, like all runes or all unique jewels. The other providers of poe.ninja only answer for one item.
/// </summary>
public interface INinjaOverviewProvider
{
    /// <summary>
    /// Gets what is traded at the Currency Exchange of the game.
    /// </summary>
    /// <param name="type">The type of poe.ninja, e.g. "Runes".</param>
    /// <param name="cancellationToken">Stops waiting for it.</param>
    /// <returns>The prices, or null when there are none for this league or poe.ninja can't be reached. They can be old, see their time.</returns>
    Task<ApiExchangeOverview?> GetExchangeAsync(string type, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets what is sold as single items, like uniques.
    /// </summary>
    /// <param name="type">The type of poe.ninja, e.g. "UniqueJewels".</param>
    /// <param name="cancellationToken">Stops waiting for it.</param>
    /// <returns>The prices, or null when there are none for this league or poe.ninja can't be reached. They can be old, see their time.</returns>
    Task<ApiStashOverview?> GetStashAsync(string type, CancellationToken cancellationToken = default);
}
