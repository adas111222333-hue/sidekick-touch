using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Offers;

/// <summary>
/// Keeps the offers of the last searches for a while, because the player goes back and forth between them, an item and the game.
/// </summary>
/// <param name="memory">Keeps them together with those for gear.</param>
public sealed class OfferMemory(UpgradeMemory memory)
{
    /// <summary>
    /// Gets what was found by the same search, or null when there was none lately.
    /// </summary>
    /// <param name="search">The search.</param>
    public UpgradeResult? Find(OfferSearch search) => memory.Find(search.GetPage());

    /// <summary>
    /// Keeps what was found.
    /// </summary>
    /// <param name="search">The search.</param>
    /// <param name="result">What was found.</param>
    public void Keep(OfferSearch search, UpgradeResult result) => memory.Keep(search.GetPage(), result);
}
