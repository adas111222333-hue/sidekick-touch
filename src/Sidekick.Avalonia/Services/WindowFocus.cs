using System.Diagnostics;
using Avalonia.Controls;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Services;

/// <summary>
/// Gives a window of Sidekick the keyboard while the game is in front.
/// </summary>
/// <param name="serviceProvider">Has the touch platform only on Linux.</param>
/// <param name="processProvider">Knows who has the focus.</param>
/// <param name="logger">The logger.</param>
public sealed class WindowFocus(IServiceProvider serviceProvider, IProcessProvider processProvider, ILogger<WindowFocus> logger)
{
    /// <summary>
    /// How long to try to bring a window in front of the game.
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(8);

    /// <summary>
    /// How long a window may take to show up.
    /// </summary>
    private static readonly TimeSpan OpeningTime = TimeSpan.FromSeconds(3);

    /// <summary>
    /// How often the window has to be seen with the focus. The game can take it back once, so one time isn't enough.
    /// </summary>
    private const int EnoughSuccesses = 3;

    private readonly ITouchPlatform? platform = serviceProvider.GetService<ITouchPlatform>();

    /// <summary>
    /// Gives a window the focus. Must be called on the UI thread.
    /// </summary>
    /// <param name="window">The window.</param>
    public async Task TakeAsync(Window window)
    {
        try
        {
            var start = Stopwatch.GetTimestamp();
            while (!window.IsVisible && Stopwatch.GetElapsedTime(start) < OpeningTime) await Task.Delay(20);

            if (platform == null)
            {
                window.Activate();
                return;
            }

            // The window manager ignores the request until it knows the new window, which takes a while on a busy computer. Without the
            // focus, the window stays behind a game in fullscreen.
            start = Stopwatch.GetTimestamp();
            var successes = 0;
            while (window.IsVisible && successes < EnoughSuccesses && Stopwatch.GetElapsedTime(start) is var elapsed && elapsed < Timeout)
            {
                if (processProvider.IsSidekickInFocus)
                {
                    successes++;
                }
                else if (window.TryGetPlatformHandle() is { } handle)
                {
                    successes = 0;
                    platform.Activate(handle.Handle, handle.HandleDescriptor);
                }

                await Task.Delay(elapsed < TimeSpan.FromSeconds(1) ? 40 : 200);
            }

            // Else the page only gets what is typed while the mouse is over it.
            if (window.IsVisible && window.TryGetPlatformHandle() is { } own) platform.FocusContent(own.Handle, own.HandleDescriptor);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Focus] Could not give the window the focus.");
        }
    }
}
