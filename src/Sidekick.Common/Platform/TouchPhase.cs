namespace Sidekick.Common.Platform;

/// <summary>
/// What a finger just did.
/// </summary>
public enum TouchPhase
{
    /// <summary>
    /// The finger landed on the screen.
    /// </summary>
    Down,

    /// <summary>
    /// The finger moved while it stayed on the screen.
    /// </summary>
    Move,

    /// <summary>
    /// The finger was lifted.
    /// </summary>
    Up,

    /// <summary>
    /// The desktop took the finger over, like for one of its own gestures. It should do nothing.
    /// </summary>
    Cancel,
}
