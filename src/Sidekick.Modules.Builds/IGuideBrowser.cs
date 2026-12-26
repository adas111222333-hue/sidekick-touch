namespace Sidekick.Modules.Builds;

/// <summary>
/// The in-app browser to look for a build guide or the player's character. Only the desktop app has one, so pages ask for it optionally.
/// </summary>
public interface IGuideBrowser
{
    /// <summary>
    /// Opens the browser. The player looks around and picks a build or a character with a button above the page.
    /// </summary>
    /// <param name="url">The page to start with.</param>
    /// <param name="readAtOnce">True to read the page as soon as it is loaded, for a page the player already picked.</param>
    /// <returns>What was picked, or null when the browser was closed without picking anything.</returns>
    Task<BrowsedPage?> BrowseAsync(string url, bool readAtOnce = false);
}
