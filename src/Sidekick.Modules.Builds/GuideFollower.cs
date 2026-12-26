using Sidekick.Builds;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Sidekick.Builds.Planner;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Gets a build or the player's character from a link, a page or files, and starts using it. This is everything that happens
/// behind the "Follow" and "My character" buttons.
/// </summary>
/// <param name="session">The followed build.</param>
/// <param name="importer">Reads builds.</param>
/// <param name="tracker">Keeps the player's characters.</param>
/// <param name="planner">Puts builds into the game's own build planner.</param>
/// <param name="browsers">The browser in the app, where there is one.</param>
public class GuideFollower
(
    IBuildSession session,
    IGuideImporter importer,
    ICharacterTracker tracker,
    IGamePlanner planner,
    IEnumerable<IGuideBrowser> browsers
)
{
    private readonly IGuideBrowser? browser = browsers.FirstOrDefault();

    /// <summary>
    /// Gets a value indicating whether builds can be looked up in the app.
    /// </summary>
    public bool CanBrowse => browser != null;

    /// <summary>
    /// Opens the browser in the app, and uses the build or the character the player picks there.
    /// </summary>
    /// <returns>What happened, or null when the player closed the browser.</returns>
    public async Task<FollowResult?> BrowseAsync() => browser == null ? null : await UseAsync(await browser.BrowseAsync(importer.BrowseUrl));

    /// <summary>
    /// Opens the browser in the app to look for the player's own character.
    /// </summary>
    /// <returns>What happened, or null when the player closed the browser.</returns>
    public async Task<FollowResult?> BrowseCharacterAsync() => browser == null ? null : await UseAsync(await browser.BrowseAsync(importer.BrowseCharactersUrl));

    /// <summary>
    /// Follows the build of a link or a code.
    /// </summary>
    /// <param name="text">What the player pasted or copied.</param>
    /// <returns>What happened, or null when the player closed the browser.</returns>
    public async Task<FollowResult?> FollowTextAsync(string text)
    {
        // Nobody follows a character, so the link of one can only mean that it is the player's.
        if (importer.Detect(text) == PastedTextKind.MobalyticsCharacterUrl)
        {
            return await LoadCharacterAsync(text);
        }

        var result = await importer.ImportAsync(text);

        // Some sites only answer real browsers. The one in the app is a real one, and the player sees the page there.
        if (result.Status is ImportStatus.NeedsBrowser or ImportStatus.NeedsReload && browser != null)
        {
            return await UseAsync(await browser.BrowseAsync(result.Url ?? text, readAtOnce: true));
        }

        return await FollowAsync(result);
    }

    /// <summary>
    /// Loads the player's own character from a link or a code.
    /// </summary>
    /// <param name="text">What the player pasted or copied, or the page it was loaded from before.</param>
    /// <returns>What happened, or null when the player closed the browser.</returns>
    public async Task<FollowResult?> LoadCharacterAsync(string text)
    {
        var result = await importer.ImportCharacterAsync(text);
        if (result.Status is ImportStatus.NeedsBrowser or ImportStatus.NeedsReload && browser != null)
        {
            return await UseAsync(await browser.BrowseAsync(result.Url ?? text, readAtOnce: true));
        }

        return await LoadAsync(result);
    }

    /// <summary>
    /// Follows the build of downloaded files.
    /// </summary>
    /// <param name="paths">The files.</param>
    /// <returns>What happened.</returns>
    public async Task<FollowResult?> FollowFilesAsync(IReadOnlyList<string> paths) => await FollowAsync(await importer.ImportFilesAsync(paths));

    /// <summary>
    /// Follows a build that was imported before.
    /// </summary>
    /// <param name="guide">The build.</param>
    public async Task FollowAsync(BuildGuide guide)
    {
        await session.FollowAsync(guide.Id);
        await planner.WriteAsync(guide);
    }

    private async Task<FollowResult?> UseAsync(BrowsedPage? page) => page switch
    {
        { Character: { } character } => await LoadAsync(character),
        { Guide: { } guide } => await FollowAsync(guide),
        _ => null,
    };

    private async Task<FollowResult> FollowAsync(GuideImportResult result)
    {
        if (result is { IsSuccess: true, Guide: { } guide })
        {
            await session.FollowAsync(guide);

            // The game marks the build in its own passive tree and gem window. Following works without that, so a game that
            // isn't installed here is no problem.
            await planner.WriteAsync(guide);
        }

        return new FollowResult(result.IsSuccess, result.Message, IsCharacter: false);
    }

    private async Task<FollowResult> LoadAsync(CharacterImportResult result)
    {
        if (result is { IsSuccess: true, Character: { } snapshot })
        {
            // Codes don't say whose they are, so the character that is played is meant.
            await tracker.ApplySnapshotAsync(snapshot.Name == null ? tracker.Current?.Id : null, snapshot);
        }

        return new FollowResult(result.IsSuccess, result.Message, IsCharacter: true);
    }
}
