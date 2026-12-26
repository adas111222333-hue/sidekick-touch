namespace Sidekick.Common.Ui.Touch;

/// <summary>
/// The on-screen keyboard. Only registered by the desktop app, so pages ask for it optionally.
/// </summary>
public interface ITouchKeyboard
{
    /// <summary>
    /// Gets a value indicating whether a finger was on the keyboard just now, so input arriving at this moment comes from it.
    /// </summary>
    bool WasJustTouched { get; }

    /// <summary>
    /// Opens the keyboard for a field that was tapped with a finger.
    /// </summary>
    /// <param name="page">The page the field is in.</param>
    /// <param name="field">The field.</param>
    void OnFieldTapped(ITouchPage page, TouchField field);

    /// <summary>
    /// Types in a page from now on, since one of its fields got the focus.
    /// </summary>
    /// <param name="page">The page the field is in.</param>
    void OnFieldEntered(ITouchPage page);

    /// <summary>
    /// Closes a keyboard that opened by itself, since the user left the field.
    /// </summary>
    /// <param name="page">The page the field is in.</param>
    void OnFieldLeft(ITouchPage page);
}
