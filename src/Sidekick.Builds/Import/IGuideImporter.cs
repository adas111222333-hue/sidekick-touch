namespace Sidekick.Builds.Import;

/// <summary>
/// Turns links, pages, files and codes into a <see cref="Guides.BuildGuide"/> or a <see cref="Characters.CharacterSnapshot"/>.
/// It loads one page for each call and never gets around a site's protection: when a site says no, the result tells the UI to open the in-app browser.
/// Nothing throws for bad input, the result has a message for the player.
/// </summary>
public interface IGuideImporter
{
    /// <summary>
    /// JavaScript to run in the in-app browser on a Mobalytics page. It returns a string for <see cref="ImportPage"/> with the page's data and the names
    /// of the build's tabs. Much smaller than the HTML, and it also works after the page changed itself.
    /// </summary>
    string PageScript { get; }

    /// <summary>
    /// JavaScript to run in the in-app browser on the page of a character on Mobalytics. It returns a promise of a string for <see cref="ImportCharacterPage"/>,
    /// and takes some seconds, since it points at each item to read it.
    /// </summary>
    string CharacterScript { get; }

    /// <summary>The page to open first in the in-app browser, to look for a build.</summary>
    string BrowseUrl { get; }

    /// <summary>The page to open first in the in-app browser, to look for the player's own character.</summary>
    string BrowseCharactersUrl { get; }

    /// <summary>Says what a pasted text is, without loading anything.</summary>
    /// <param name="text">The pasted text.</param>
    PastedTextKind Detect(string? text);

    /// <summary>True when the link is a build guide that can be imported, to enable an import button in the in-app browser.</summary>
    /// <param name="url">The link.</param>
    bool IsGuideUrl(string? url);

    /// <summary>True when the link is the page of a character that can be imported.</summary>
    /// <param name="url">The link.</param>
    bool IsCharacterUrl(string? url);

    /// <summary>Imports a guide from anything <see cref="Detect"/> knows: a link, a code, the content of a file or a path.</summary>
    /// <param name="text">The pasted text.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    Task<GuideImportResult> ImportAsync(string text, CancellationToken cancellationToken = default);

    /// <summary>Imports a guide from a page that was loaded in the in-app browser.</summary>
    /// <param name="url">The address of the page.</param>
    /// <param name="content">What <see cref="PageScript"/> returned, or the page's HTML.</param>
    GuideImportResult ImportPage(string url, string content);

    /// <summary>
    /// Imports a guide from files: .build files (each is a stage), a zip with .build files, a saved page, or a text file with a Path of Building code.
    /// </summary>
    /// <param name="paths">The files, in any order.</param>
    /// <param name="cancellationToken">Cancels reading.</param>
    Task<GuideImportResult> ImportFilesAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken = default);

    /// <summary>Imports the player's own character from a page that was loaded in the in-app browser.</summary>
    /// <param name="url">The address of the page.</param>
    /// <param name="content">What <see cref="CharacterScript"/> returned, or the page's HTML.</param>
    CharacterImportResult ImportCharacterPage(string url, string content);

    /// <summary>Imports the player's own character from its page on Mobalytics, from a Path of Building code or from a link to one.</summary>
    /// <param name="text">The pasted code or link.</param>
    /// <param name="cancellationToken">Cancels loading.</param>
    Task<CharacterImportResult> ImportCharacterAsync(string text, CancellationToken cancellationToken = default);
}
