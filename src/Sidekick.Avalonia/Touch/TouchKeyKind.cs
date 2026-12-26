namespace Sidekick.Avalonia.Touch;

/// <summary>
/// What a key of the on-screen keyboard does.
/// </summary>
public enum TouchKeyKind
{
    /// <summary>
    /// Types a character.
    /// </summary>
    Character,

    /// <summary>
    /// Presses a key that types nothing, like Backspace.
    /// </summary>
    Action,

    /// <summary>
    /// Changes the next key. A second tap keeps it on.
    /// </summary>
    Shift,

    /// <summary>
    /// Is pressed together with the next key.
    /// </summary>
    Control,

    /// <summary>
    /// Empties the field.
    /// </summary>
    Clear,

    /// <summary>
    /// Types what was copied last.
    /// </summary>
    Paste,

    /// <summary>
    /// Switches between the letters and the number pad.
    /// </summary>
    Switch,

    /// <summary>
    /// Closes the keyboard.
    /// </summary>
    Close,
}
