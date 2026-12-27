namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Keeps what was found for a while. The trade site only allows a few searches in a short time, and the player goes back and forth between the list, an item
/// and the game.
/// </summary>
public sealed class UpgradeMemory
{
    private static readonly TimeSpan Age = TimeSpan.FromMinutes(10);

    private readonly Dictionary<string, (UpgradeResult Result, DateTime Time)> results = [];

    private readonly Lock padlock = new();

    /// <summary>
    /// Gets what was found by the same search, or null when there was none lately.
    /// </summary>
    /// <param name="search">Everything the search depends on.</param>
    public UpgradeResult? Find(string search)
    {
        lock (padlock)
        {
            return results.TryGetValue(search, out var last) && DateTime.UtcNow - last.Time < Age ? last.Result : null;
        }
    }

    /// <summary>
    /// Keeps what was found.
    /// </summary>
    /// <param name="search">Everything the search depends on.</param>
    /// <param name="result">What was found.</param>
    public void Keep(string search, UpgradeResult result)
    {
        if (result.Problem != null)
        {
            return;
        }

        lock (padlock)
        {
            foreach (var old in results.Where(x => DateTime.UtcNow - x.Value.Time >= Age).Select(x => x.Key).ToList()) results.Remove(old);
            results[search] = (result, DateTime.UtcNow);
        }
    }
}
