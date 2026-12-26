using Microsoft.Extensions.Logging;
using Sidekick.Common.Platform;

namespace Sidekick.Modules.Builds.Characters;

/// <summary>
/// Opens links in the player's own browser, and makes sure that it can be seen.
/// </summary>
/// <param name="screens">Makes room on the screen, only in the desktop app.</param>
/// <param name="browser">Opens links.</param>
/// <param name="logger">The logger.</param>
public sealed class OutsideBrowser(IEnumerable<IPlayerScreen> screens, IBrowserProvider browser, ILogger<OutsideBrowser> logger)
{
    /// <summary>
    /// Opens a link. This doesn't belong to the page it was tapped on, because that page closes to make room.
    /// </summary>
    /// <param name="uri">The link.</param>
    public Task OpenAsync(Uri uri) => Task.Run(async () =>
    {
        try
        {
            if (screens.FirstOrDefault() is { } screen)
            {
                await screen.MakeRoomAsync().WaitAsync(TimeSpan.FromSeconds(6));
            }
        }
        catch (Exception e)
        {
            // The link is what the player wants. If there is no room, it is at least in the browser.
            logger.LogError(e, "[Browser] Could not make room for the browser.");
        }

        browser.OpenUri(uri);
    });
}
