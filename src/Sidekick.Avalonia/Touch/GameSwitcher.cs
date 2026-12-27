using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Minimizes the game and brings it back. A game in fullscreen covers the taskbar, so without a keyboard there is no other way out
/// of it.
/// </summary>
/// <param name="platform">Talks to the desktop.</param>
/// <param name="processProvider">Knows whether the game has the focus.</param>
/// <param name="logger">The logger.</param>
public sealed class GameSwitcher(ITouchPlatform platform, IProcessProvider processProvider, ILogger logger)
{
    /// <summary>
    /// How long the desktop gets for one try. Games take a moment to leave fullscreen.
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1.2);

    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// How often the game is asked for. It can miss the first request while it is still minimizing.
    /// </summary>
    private const int ReturnAttempts = 3;

    private nint window;

    private bool isSwitching;

    /// <summary>
    /// Whether the desktop put the game away itself, so that it also has to bring it back.
    /// </summary>
    private bool isHidden;

    /// <summary>
    /// Gets a value indicating whether the game was minimized here and is still open.
    /// </summary>
    public bool IsAway { get; private set; }

    /// <summary>
    /// Raised when the game was minimized or came back.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Notices when the game came back in another way, like through the taskbar, or was closed.
    /// </summary>
    public void Refresh()
    {
        if (IsAway && !isSwitching && (processProvider.IsPathOfExileInFocus || (window != 0 && !platform.HasWindow(window))))
        {
            IsAway = false;
            if (isHidden)
            {
                isHidden = false;
                _ = platform.TidyAfterGameAsync();
            }
        }
    }

    /// <summary>
    /// Minimizes the game.
    /// </summary>
    public Task MinimizeAsync() => SwitchAsync(async () =>
    {
        if (!processProvider.IsPathOfExileInFocus)
        {
            return;
        }

        window = platform.FocusedWindow;
        isHidden = await platform.HideGameAsync() && await WaitForFocusAsync(isGame: false);
        if (isHidden)
        {
            IsAway = true;
            return;
        }

        window = platform.MinimizeFocusedWindow();
        IsAway = window != 0 && await WaitForFocusAsync(isGame: false);
        if (!IsAway)
        {
            // Some windows can't be minimized, and a game in Proton's Wayland mode isn't known to X11. The desktop can still come in front of
            // them. KDE hides the buttons too then, but shows its taskbar, which also brings the game back.
            logger.LogInformation("[Touch] The game doesn't minimize, showing the desktop instead.");
            platform.ShowDesktop(isShown: true);
            IsAway = await WaitForFocusAsync(isGame: false);
            if (!IsAway)
            {
                platform.ShowDesktop(isShown: false);
            }
        }
    });

    /// <summary>
    /// Brings the game back.
    /// </summary>
    public Task ReturnAsync() => SwitchAsync(async () =>
    {
        if (isHidden)
        {
            isHidden = false;
            await platform.ReturnGameAsync();
            await WaitForFocusAsync(isGame: true);
            IsAway = false;
            return;
        }

        if (window == 0)
        {
            // Nothing more is known about a game without an X11 window, so there is only one try.
            platform.ShowDesktop(isShown: false);
            IsAway = false;
            return;
        }

        for (var attempt = 0; attempt < ReturnAttempts && IsAway; attempt++)
        {
            platform.Activate(window, "XID");
            IsAway = !await WaitForFocusAsync(isGame: true);
        }
    });

    private async Task SwitchAsync(Func<Task> action)
    {
        if (isSwitching)
        {
            return;
        }

        isSwitching = true;
        try
        {
            await action();
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Touch] Could not minimize the game or bring it back.");
        }
        finally
        {
            isSwitching = false;
            Changed?.Invoke();
        }
    }

    private async Task<bool> WaitForFocusAsync(bool isGame)
    {
        var start = Stopwatch.GetTimestamp();
        while (processProvider.IsPathOfExileInFocus != isGame)
        {
            if (Stopwatch.GetElapsedTime(start) > Timeout)
            {
                return false;
            }

            await Task.Delay(CheckInterval);
        }

        return true;
    }
}
