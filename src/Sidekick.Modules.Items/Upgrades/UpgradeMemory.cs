using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Keeps what was found for a while. The trade site only allows a few searches in a short time, and the player goes back and forth between the list, an item
/// and the game.
/// </summary>
public sealed class UpgradeMemory
{
    private static readonly TimeSpan Age = TimeSpan.FromMinutes(10);

    private readonly Dictionary<GearSlot, (string Search, UpgradeResult Result, DateTime Time)> results = [];

    private readonly Lock padlock = new();

    /// <summary>
    /// Gets what was found by the same search, or null when there was none lately.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="search">Everything the search depends on.</param>
    public UpgradeResult? Find(GearSlot slot, string search)
    {
        lock (padlock)
        {
            return results.TryGetValue(slot, out var last) && last.Search == search && DateTime.UtcNow - last.Time < Age ? last.Result : null;
        }
    }

    /// <summary>
    /// Keeps what was found.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="search">Everything the search depends on.</param>
    /// <param name="result">What was found.</param>
    public void Keep(GearSlot slot, string search, UpgradeResult result)
    {
        if (result.Problem != null)
        {
            return;
        }

        lock (padlock)
        {
            results[slot] = (search, result, DateTime.UtcNow);
        }
    }
}
