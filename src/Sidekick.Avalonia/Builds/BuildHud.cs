using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Avalonia.Touch;
using Sidekick.Builds;
using Sidekick.Builds.Advice;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Modules.Builds;
using Sidekick.Modules.Builds.Parts;

namespace Sidekick.Avalonia.Builds;

/// <summary>
/// Shows the next steps of the followed build above the game, and keeps them up to date.
/// </summary>
public class BuildHud(IBuildSession session, BuildHudIcons icons, ISettingsService settingsService, ILogger<BuildHud> logger)
{
    /// <summary>
    /// After a tick the next step moves up below the finger, so a second tap right after it would tick that one too.
    /// </summary>
    private static readonly TimeSpan TickPause = TimeSpan.FromMilliseconds(500);

    private BuildHudWindow? window;

    private TouchSheetWindow? sheet;

    private BuildAdvice? shown;

    private UndoableTick? shownTick;

    private volatile bool hasNewIcons;

    private long tickedAt;

    private bool isFolded;

    private bool wasFolded;

    private bool isEnabled = true;

    private double fractionX;

    private double fractionY = 0.22;

    /// <summary>
    /// Raised when a step is tapped, with the page that says more about it.
    /// </summary>
    public event Action<string>? PageRequested;

    /// <summary>
    /// Raised on the UI thread when the panel has to be placed again.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Creates the panel and starts to follow the game.
    /// </summary>
    public async Task StartAsync(ITouchPlatform platform)
    {
        await LoadSettingsAsync();
        sheet = new TouchSheetWindow(platform);
        window = new BuildHudWindow(platform);
        window.Face.GetIcon = icons.Get;
        icons.Loaded += () =>
        {
            hasNewIcons = true;
            Dispatcher.UIThread.Post(() => Changed?.Invoke());
        };
        window.Face.Opened += step => PageRequested?.Invoke(BuildStyles.GetPage(step));
        window.Face.Undone += () => _ = RunAsync(session.UndoAsync);
        window.Face.Ticked += step =>
        {
            if (Stopwatch.GetElapsedTime(tickedAt) < TickPause)
            {
                return;
            }

            tickedAt = Stopwatch.GetTimestamp();
            _ = RunAsync(() => session.TickAsync(step, true));
        };
        window.Face.Folded += () =>
        {
            isFolded = !isFolded;
            _ = RunAsync(() => settingsService.SetAsync(TouchSettingKeys.BuildPanelFolded, isFolded));
            Changed?.Invoke();
        };
        window.Dragging += moved =>
        {
            if (window.Screens.Primary is { Bounds: var bounds })
            {
                var target = window.Area with { X = window.Area.X + moved.X, Y = window.Area.Y + moved.Y };
                sheet.ShowDropTarget(new TouchArea(bounds.X, bounds.Y, bounds.Width, bounds.Height), target, isRound: false);
            }
        };
        window.Dropped += OnDropped;
        session.Changed += (_, _) => Dispatcher.UIThread.Post(() => Changed?.Invoke());
        await RunAsync(() => session.StartAsync());
    }

    /// <summary>
    /// Reads the settings again.
    /// </summary>
    public async Task LoadSettingsAsync()
    {
        isEnabled = await settingsService.GetBoolAsync(TouchSettingKeys.BuildPanel);
        isFolded = await settingsService.GetBoolAsync(TouchSettingKeys.BuildPanelFolded);
        fractionX = Parse(await settingsService.GetStringAsync(TouchSettingKeys.BuildPanelX), fractionX);
        fractionY = Parse(await settingsService.GetStringAsync(TouchSettingKeys.BuildPanelY), fractionY);

        static double Parse(string? text, double fallback) => double.TryParse(text, CultureInfo.InvariantCulture, out var number) ? Math.Clamp(number, 0, 1) : fallback;
    }

    /// <summary>
    /// Shows or hides the panel, and brings it up to date.
    /// </summary>
    public void Refresh(Screen screen, bool isPlaying)
    {
        if (window == null)
        {
            return;
        }

        if (!isPlaying || !isEnabled || session.Advice is not { } advice)
        {
            if (window is { IsVisible: true, IsTouched: false })
            {
                window.Hide();
            }

            return;
        }

        if (window.IsTouched)
        {
            return;
        }

        var tick = session.LastTick is { } last && DateTimeOffset.Now - last.At < UndoBar.Time ? last : null;
        if (!ReferenceEquals(advice, shown) || isFolded != wasFolded || tick != shownTick || hasNewIcons)
        {
            hasNewIcons = false;
            window.Face.Update(advice, isFolded, tick);
            shown = advice;
            shownTick = tick;
            wasFolded = isFolded;
        }

        var size = window.GetSize();
        var width = (int)Math.Ceiling(size.Width * screen.Scaling);
        var height = (int)Math.Ceiling(size.Height * screen.Scaling);
        var bounds = screen.Bounds;
        var wasVisible = window.IsVisible;
        window.ShowAt(new TouchArea(
            bounds.X + (int)(fractionX * Math.Max(0, bounds.Width - width)),
            Math.Clamp(bounds.Y + (int)(fractionY * bounds.Height), bounds.Y, Math.Max(bounds.Y, bounds.Bottom - height)),
            width,
            height));
        if (!wasVisible)
        {
            window.Raise();
        }
    }

    private void OnDropped(PixelPoint? moved)
    {
        sheet?.Hide();
        if (moved is not { } distance || window == null || (window.Screens.Primary ?? window.Screens.All.FirstOrDefault()) is not { } screen)
        {
            return;
        }

        var area = window.Area;
        fractionX = Math.Clamp((double)(area.X + distance.X - screen.Bounds.X) / Math.Max(1, screen.Bounds.Width - area.Width), 0, 1);
        fractionY = Math.Clamp((double)(area.Y + distance.Y - screen.Bounds.Y) / Math.Max(1, screen.Bounds.Height), 0, 1);
        Changed?.Invoke();
        _ = RunAsync(async () =>
        {
            await settingsService.SetAsync(TouchSettingKeys.BuildPanelX, fractionX.ToString("0.####", CultureInfo.InvariantCulture));
            await settingsService.SetAsync(TouchSettingKeys.BuildPanelY, fractionY.ToString("0.####", CultureInfo.InvariantCulture));
        });
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Builds] Something went wrong in the panel above the game.");
        }
    }
}
