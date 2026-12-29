using System.Diagnostics;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Common.Notices;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;

namespace Sidekick.Avalonia.Notices;

/// <summary>
/// Shows what the app has to say above the game, one message after the other. They wait while the player is somewhere else, and go away by themselves.
/// </summary>
/// <param name="board">Gets the messages.</param>
/// <param name="settingsService">Knows which ones the player wants, and where.</param>
/// <param name="sound">Makes itself heard.</param>
/// <param name="logger">The logger.</param>
public sealed class NoticeOverlay(NoticeBoard board, ISettingsService settingsService, INoticeSound sound, ILogger<NoticeOverlay> logger)
{
    /// <summary>
    /// The place at the left edge of the screen.
    /// </summary>
    public const string Left = "left";

    /// <summary>
    /// The place at the right edge of the screen.
    /// </summary>
    public const string Right = "right";

    /// <summary>
    /// More than a few at once is something else going wrong, and nobody reads them all.
    /// </summary>
    private const int MostWaiting = 5;

    /// <summary>
    /// How long a message stays, and how much longer for each letter.
    /// </summary>
    private static readonly TimeSpan ShortestTime = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan TimePerLetter = TimeSpan.FromMilliseconds(35);

    private static readonly TimeSpan LongestTime = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan ChoiceTime = TimeSpan.FromSeconds(15);

    /// <summary>
    /// A message that was only there for a blink, because the player opened a window, comes back later.
    /// </summary>
    private static readonly TimeSpan SeenAfter = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How long a message waits for the player. What an area has is of no use in the next one.
    /// </summary>
    private static readonly TimeSpan AreaPatience = TimeSpan.FromSeconds(40);

    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(15);

    private readonly List<(Notice Notice, long At)> waiting = [];

    private NoticeWindow? window;

    private Notice? shown;

    private long shownAt;

    private long addedAt;

    private string? place;

    private string? key;

    private string? goKey;

    /// <summary>
    /// Raised on the UI thread when a tapped message wants a page.
    /// </summary>
    public event Action<string>? PageRequested;

    /// <summary>
    /// Raised on the UI thread when there is something to show.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Starts to make sounds. Those of deals don't need a window above the game: the player may be in another program, and a good one is gone in a minute.
    /// </summary>
    public void StartSounds() => board.Added += notice =>
    {
        if (notice is { Kind: NoticeKind.Money, IsAnswer: false }) PlaySound(notice);
    };

    /// <summary>
    /// Reads the settings again.
    /// </summary>
    public async Task LoadSettingsAsync()
    {
        place = await settingsService.GetStringAsync(NoticeSettingKeys.Place);
        key = await settingsService.GetStringAsync(DesktopSettingKeys.OpenSidekick);
        goKey = await settingsService.GetStringAsync(DesktopSettingKeys.GoToDeal);
    }

    /// <summary>
    /// Starts to listen. Must be called on the UI thread.
    /// </summary>
    /// <param name="platform">The platform.</param>
    public async Task StartAsync(ITouchPlatform platform)
    {
        await LoadSettingsAsync();
        window = new NoticeWindow(platform);
        window.CardTapped += isGoing =>
        {
            var (page, go) = (shown?.Page, shown?.Go);
            Dismiss();
            if (isGoing && go != null) _ = GoAsync(go);
            else if (page != null) PageRequested?.Invoke(page);
        };
        board.Added += notice => Dispatcher.UIThread.Post(() => Add(notice));
    }

    /// <summary>
    /// Shows the next message when it is time, and takes the last one away.
    /// </summary>
    /// <param name="screen">The screen with the game.</param>
    /// <param name="canShow">Whether the game is in front, with nothing of Sidekick over it.</param>
    /// <param name="buttons">Where the buttons for fingers are, or null without them.</param>
    public void Refresh(Screen screen, bool canShow, TouchArea? buttons)
    {
        if (window == null) return;

        if (shown != null)
        {
            var time = Stopwatch.GetElapsedTime(shownAt);
            if (!canShow)
            {
                // A window opened over it. That can be because of it, or for something else.
                if (time < SeenAfter && !shown.IsAnswer) waiting.Insert(0, (shown, addedAt));
                Dismiss();
            }
            else if (time > GetTime(shown))
            {
                Dismiss();
            }
        }

        waiting.RemoveAll(x => Stopwatch.GetElapsedTime(x.At) > (x.Notice.IsAnswer || x.Notice.Kind == NoticeKind.Area ? AreaPatience : Patience));
        if (shown != null || !canShow || waiting.Count == 0) return;

        (shown, addedAt) = waiting[0];
        waiting.RemoveAt(0);
        shownAt = Stopwatch.GetTimestamp();
        board.Shown = shown;
        window.Face.Update(shown, buttons != null ? "Show it" : GetKeyHint(key, "show"), buttons != null ? "Go to it" : GetKeyHint(goKey, "go to it"), buttons != null);
        window.IsTouchable = buttons != null && shown.Page != null;
        window.ShowAt(GetPlace(screen, window.GetSize(), buttons));

        // It only gets its font when it is on the screen, and then the text needs another size.
        window.ShowAt(GetPlace(screen, window.GetSize(), buttons));
        window.Raise();
        window.Face.Opacity = 1;
        if (shown is { Kind: not NoticeKind.Money, IsAnswer: false }) PlaySound(shown);
    }

    /// <summary>
    /// Takes the message away.
    /// </summary>
    public void Dismiss()
    {
        shown = null;
        board.Shown = null;
        if (window is not { IsVisible: true }) return;

        window.Face.Opacity = 0;
        window.Hide();
    }

    private void Add(Notice notice)
    {
        try
        {
            if (!notice.IsAnswer && !settingsService.GetBool(GetSetting(notice.Kind))) return;

            // The same thing again, only newer.
            waiting.RemoveAll(x => x.Notice.Title == notice.Title && x.Notice.Page == notice.Page);
            if (notice.IsAnswer)
            {
                // It is about what the player just did, so it doesn't wait for anything.
                if (shown is { IsAnswer: false } interrupted) waiting.Insert(0, (interrupted, addedAt));
                waiting.RemoveAll(x => x.Notice.IsAnswer);
                Dismiss();
                waiting.Insert(0, (notice, Stopwatch.GetTimestamp()));
            }
            else
            {
                waiting.Add((notice, Stopwatch.GetTimestamp()));
                while (waiting.Count > MostWaiting) waiting.RemoveAt(0);
            }

            Changed?.Invoke();
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Notices] A message could not be shown.");
        }
    }

    private void PlaySound(Notice notice)
    {
        if (settingsService.GetBool(GetSoundSetting(notice.Kind))) sound.Play(notice.Kind);
    }

    private static string GetSoundSetting(NoticeKind kind) => kind switch
    {
        NoticeKind.Build => SettingKeys.NoticeSoundBuild,
        NoticeKind.Area => SettingKeys.NoticeSoundArea,
        NoticeKind.Money => SettingKeys.NoticeSoundMoney,
        _ => SettingKeys.NoticeSoundDone,
    };

    private static TimeSpan GetTime(Notice notice)
    {
        // Two things to choose from take a moment longer, and a deal is worth it.
        if (notice.Go != null) return ChoiceTime;

        var time = ShortestTime + TimePerLetter * (notice.Title.Length + (notice.Text?.Length ?? 0));
        return time > LongestTime ? LongestTime : time;
    }

    private static string GetSetting(NoticeKind kind) => kind switch
    {
        NoticeKind.Build => NoticeSettingKeys.Build,
        NoticeKind.Area => NoticeSettingKeys.Area,
        NoticeKind.Money => NoticeSettingKeys.Money,
        _ => NoticeSettingKeys.Done,
    };

    private static string? GetKeyHint(string? key, string what) => string.IsNullOrEmpty(key) ? null : $"{key}  {what}";

    private async Task GoAsync(Func<Task> go)
    {
        try
        {
            await go();
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Notices] Could not go there.");
        }
    }

    /// <summary>
    /// Below the bar with the life of a boss. At the sides, it is in the middle, where the game has nothing on either side.
    /// </summary>
    private TouchArea GetPlace(Screen screen, global::Avalonia.Size size, TouchArea? buttons)
    {
        const double topPart = 0.1;
        const double sidePart = 0.5;
        const double margin = 14;

        var bounds = screen.Bounds;
        var width = (int)Math.Ceiling(size.Width * screen.Scaling);
        var height = (int)Math.Ceiling(size.Height * screen.Scaling);
        var gap = (int)(margin * screen.Scaling);
        var area = place switch
        {
            Left => new TouchArea(bounds.X + gap, bounds.Y + (int)(sidePart * bounds.Height), width, height),
            Right => new TouchArea(bounds.Right - width - gap, bounds.Y + (int)(sidePart * bounds.Height), width, height),
            _ => new TouchArea(bounds.X + (bounds.Width - width) / 2, bounds.Y + (int)(topPart * bounds.Height), width, height),
        };

        // The buttons are for every moment, the message only for this one. So it goes to the side of them that has more room.
        if (buttons is not { } taken || area.X > taken.Right || area.Right < taken.X || area.Y > taken.Bottom || area.Bottom < taken.Y) return area;

        var isLeft = taken.X - bounds.X > bounds.Right - taken.Right;
        return area with { X = isLeft ? Math.Max(bounds.X, taken.X - width - gap) : Math.Min(bounds.Right - width, taken.Right + gap) };
    }
}
