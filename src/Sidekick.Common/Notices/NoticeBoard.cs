namespace Sidekick.Common.Notices;

/// <summary>
/// Where any part of the app puts something the player should know about right now. Whoever can show it over the game listens.
/// </summary>
public sealed class NoticeBoard
{
    /// <summary>
    /// How long the key for "Go to it" works after the message. Later, somebody else has it.
    /// </summary>
    private static readonly TimeSpan GoTime = TimeSpan.FromMinutes(5);

    private (Func<Task> Go, DateTimeOffset At)? lastGo;

    /// <summary>
    /// Raised when there is something new.
    /// </summary>
    public event Action<Notice>? Added;

    /// <summary>
    /// Gets the last one, or null.
    /// </summary>
    public Notice? Last { get; private set; }

    /// <summary>
    /// Gets or sets the one that is above the game right now, or null. The hotkey that opens Sidekick leads to its page.
    /// </summary>
    public Notice? Shown { get; set; }

    /// <summary>
    /// Gets the way to the last thing that had one, or null when that was too long ago.
    /// </summary>
    public Func<Task>? GetGo() => lastGo is { } last && DateTimeOffset.Now - last.At < GoTime ? last.Go : null;

    /// <summary>
    /// Tells the player something. Only for what is worth a look in the middle of a fight.
    /// </summary>
    /// <param name="notice">The notice.</param>
    public void Add(Notice notice)
    {
        Last = notice;
        if (notice.Go != null) lastGo = (notice.Go, DateTimeOffset.Now);
        Added?.Invoke(notice);
    }
}
