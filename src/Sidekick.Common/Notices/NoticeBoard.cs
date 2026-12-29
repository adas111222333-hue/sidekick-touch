namespace Sidekick.Common.Notices;

/// <summary>
/// Where any part of the app puts something the player should know about right now. Whoever can show it over the game listens.
/// </summary>
public sealed class NoticeBoard
{
    /// <summary>
    /// Raised when there is something new.
    /// </summary>
    public event Action<Notice>? Added;

    /// <summary>
    /// Gets the last one, or null.
    /// </summary>
    public Notice? Last { get; private set; }

    /// <summary>
    /// Tells the player something. Only for what is worth a look in the middle of a fight.
    /// </summary>
    /// <param name="notice">The notice.</param>
    public void Add(Notice notice)
    {
        Last = notice;
        Added?.Invoke(notice);
    }
}
