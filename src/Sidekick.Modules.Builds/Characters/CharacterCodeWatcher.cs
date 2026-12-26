using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Import;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;

namespace Sidekick.Modules.Builds.Characters;

/// <summary>
/// Gets the player's character from poe.ninja, which only takes one tap on a copy button there. The site opens in the player's own
/// browser, and the character is loaded as soon as its code is in the clipboard.
/// <para>
/// This is as close as an app can get: the makers of the game only give characters to registered apps, and poe.ninja asks other apps
/// not to read its characters or to let players sign in to it in a browser inside the app. So nothing here talks to the site.
/// </para>
/// </summary>
/// <param name="clipboard">The clipboard.</param>
/// <param name="browser">Opens the player's browser.</param>
/// <param name="importer">Knows what a text is.</param>
/// <param name="follower">Loads the character.</param>
/// <param name="tracker">Knows which character is played.</param>
/// <param name="settings">The settings.</param>
/// <param name="screens">Makes room for the browser, where that is possible.</param>
/// <param name="logger">The logger.</param>
public sealed class CharacterCodeWatcher
(
    IClipboardProvider clipboard,
    IBrowserProvider browser,
    IGuideImporter importer,
    GuideFollower follower,
    ICharacterTracker tracker,
    ISettingsService settings,
    IEnumerable<IPlayerScreen> screens,
    ILogger<CharacterCodeWatcher> logger
) : IDisposable
{
    /// <summary>
    /// The page to connect an account. It also leads to the player's characters afterwards.
    /// </summary>
    public const string Site = "https://poe.ninja/account";

    /// <summary>
    /// The page that shows what came out of it.
    /// </summary>
    private const string ResultPage = "/build/builds";

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Long enough to sign in and connect an account for the first time.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(20);

    private readonly IPlayerScreen? screen = screens.FirstOrDefault();

    private CancellationTokenSource? waiting;

    /// <summary>
    /// Raised when waiting starts or ends.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets a value indicating whether a code is awaited.
    /// </summary>
    public bool IsWaiting => waiting != null;

    /// <summary>
    /// Gets what happened with the last code, or null.
    /// </summary>
    public FollowResult? Result { get; private set; }

    /// <summary>
    /// Gets the last code that was used, so that it isn't offered again.
    /// </summary>
    public string? UsedCode { get; private set; }

    /// <summary>
    /// Opens the player's browser and waits for the code.
    /// </summary>
    /// <param name="page">The page to open, or null for the one to connect an account.</param>
    public async Task StartAsync(string? page = null)
    {
        Stop();
        var cancellation = new CancellationTokenSource();
        waiting = cancellation;
        Result = null;
        Changed?.Invoke();

        // The same code copied again would look like nothing was copied, so an old one has to go first.
        var before = await clipboard.GetText();
        if (IsCode(before))
        {
            before = Site;
            await clipboard.SetText(before);
        }

        await LearnAccountAsync(before);
        await OpenAsync(page);
        _ = WaitAsync(before, cancellation);
    }

    /// <summary>
    /// Opens the page again, like after the browser was closed.
    /// </summary>
    /// <param name="page">The page to open, or null for the one to connect an account.</param>
    public async Task OpenAsync(string? page = null)
    {
        if (screen != null)
        {
            await screen.MakeRoomAsync();
        }

        // Links are often copied without the start.
        page = page?.Trim();
        await LearnAccountAsync(page);
        page ??= NinjaPage.Get(await settings.GetStringAsync(TouchSettingKeys.NinjaAccount), tracker.Current?.Name, await settings.GetStringAsync(SettingKeys.LeagueId));
        page = page == null || page.Contains("://", StringComparison.Ordinal) ? page : $"https://{page}";
        browser.OpenUri(Uri.TryCreate(page, UriKind.Absolute, out var uri) && importer.Detect(page) == PastedTextKind.NinjaUrl ? uri : new Uri(Site));
    }

    /// <summary>
    /// Stops waiting.
    /// </summary>
    public void Stop()
    {
        if (waiting is not { } cancellation)
        {
            return;
        }

        waiting = null;
        cancellation.Cancel();
        Changed?.Invoke();
    }

    /// <inheritdoc/>
    public void Dispose() => waiting?.Cancel();

    private bool IsCode(string? text) => importer.Detect(text) == PastedTextKind.PathOfBuildingCode;

    /// <summary>
    /// Remembers whose page a link leads to, so that the next time it opens right there.
    /// </summary>
    private async Task LearnAccountAsync(string? link)
    {
        if (importer.Detect(link) == PastedTextKind.NinjaUrl && NinjaPage.Normalize(link) is { } account)
        {
            await settings.SetAsync(TouchSettingKeys.NinjaAccount, account);
        }
    }

    private async Task WaitAsync(string? before, CancellationTokenSource cancellation)
    {
        try
        {
            var start = Stopwatch.GetTimestamp();
            while (Stopwatch.GetElapsedTime(start) < Patience)
            {
                await Task.Delay(CheckInterval, cancellation.Token);
                var text = await clipboard.GetText();
                if (string.IsNullOrEmpty(text) || text == before)
                {
                    continue;
                }

                before = text;
                if (!IsCode(text))
                {
                    await LearnAccountAsync(text);
                    continue;
                }

                var result = await follower.LoadCharacterAsync(text);
                if (cancellation.IsCancellationRequested)
                {
                    return;
                }

                UsedCode = text.Trim();
                Result = result;
                logger.LogInformation("[Builds] A copied character was loaded: {IsSuccess}.", result?.IsSuccess);
                Stop();
                screen?.ComeBack(ResultPage);
                return;
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Builds] Could not wait for the code of a character.");
        }

        if (waiting == cancellation)
        {
            Stop();
        }
    }
}
