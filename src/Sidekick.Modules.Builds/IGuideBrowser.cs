using Sidekick.Builds.Import;

namespace Sidekick.Modules.Builds;

/// <summary>
/// The in-app browser to look for a build guide. Only the desktop app has one, so pages ask for it optionally.
/// </summary>
public interface IGuideBrowser
{
    /// <summary>
    /// Opens the browser. The player looks around and picks a guide with a button above the page.
    /// </summary>
    /// <param name="url">The page to start with, or null for the list of builds.</param>
    /// <returns>The import, or null when the browser was closed without picking one.</returns>
    Task<GuideImportResult?> BrowseAsync(string? url = null);
}
