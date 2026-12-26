namespace Sidekick.Builds.Import;

/// <summary>
/// How an import ended, so the UI knows what to offer next.
/// </summary>
public enum ImportStatus
{
    /// <summary>It worked. There can still be warnings.</summary>
    Success,

    /// <summary>
    /// The site doesn't answer apps directly (or shows a check for humans). Open the link in the in-app browser and give the loaded page to
    /// <see cref="IGuideImporter.ImportPage"/>.
    /// </summary>
    NeedsBrowser,

    /// <summary>The page in the in-app browser still holds the data of the page before. Reload it, then try again.</summary>
    NeedsReload,

    /// <summary>The page is still loading, or it is not a build guide. Try again when the player opened one.</summary>
    NoGuideOnPage,

    /// <summary>The guide or code doesn't exist (any more).</summary>
    NotFound,

    /// <summary>No connection to the internet or the site is down.</summary>
    Offline,

    /// <summary>The text, link or file is not something that can be imported.</summary>
    NotSupported,

    /// <summary>It should have worked, but the data could not be read.</summary>
    Failed,
}
