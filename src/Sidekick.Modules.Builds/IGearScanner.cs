namespace Sidekick.Modules.Builds;

/// <summary>
/// Reads the items the player wears, one tap for each, without a price check in between. Only the desktop app can do this.
/// </summary>
public interface IGearScanner
{
    /// <summary>
    /// Closes the prices and lets the player tap items until they stop.
    /// </summary>
    void Start();
}
