using Sidekick.Common.Ui.Views;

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
    /// <param name="field">The field.</param>
    /// <param name="view">The window the field is in.</param>
    void OnFieldTapped(TouchField field, SidekickViewType view);

    /// <summary>
    /// Closes a keyboard that opened by itself, since the user left the field.
    /// </summary>
    void OnFieldLeft();
}
