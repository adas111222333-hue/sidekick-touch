namespace Sidekick.Common.Notices;

/// <summary>
/// Plays the short sound of a message. Whether the player wants one is up to who calls it, since a button to try it out plays it anyway.
/// </summary>
public interface INoticeSound
{
    /// <summary>
    /// Gets a value indicating whether this computer can play one.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Plays the sound in the background, as loud as the settings say. Does nothing where that isn't possible.
    /// </summary>
    /// <param name="kind">What the message is about. Money has a sound of its own.</param>
    void Play(NoticeKind kind);
}
