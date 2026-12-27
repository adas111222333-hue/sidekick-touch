namespace Sidekick.Avalonia.Touch;

/// <summary>
/// What the touch button shows, and does when it is tapped.
/// </summary>
public enum TouchButtonState
{
    /// <summary>
    /// A tap starts a price check.
    /// </summary>
    Ready,

    /// <summary>
    /// Waits for a tap on an item. A tap on the button cancels.
    /// </summary>
    Picking,

    /// <summary>
    /// The item is being copied.
    /// </summary>
    Checking,

    /// <summary>
    /// The prices are shown. A tap closes them.
    /// </summary>
    Close,

    /// <summary>
    /// The small button for the followed build. A tap opens its page.
    /// </summary>
    Build,

    /// <summary>
    /// The small button next to the main one. A tap opens the keyboard.
    /// </summary>
    Keyboard,

    /// <summary>
    /// The small button while the keyboard is open. A tap closes it.
    /// </summary>
    KeyboardOpen,

    /// <summary>
    /// The small button that minimizes the game.
    /// </summary>
    Minimize,

    /// <summary>
    /// The small button for the tools, like the search helper and the chat. A tap opens their page.
    /// </summary>
    Tools,

    /// <summary>
    /// The game is minimized. A tap brings it back.
    /// </summary>
    Return,
}
