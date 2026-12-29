namespace Sidekick.Common.Platform;

/// <summary>
/// What the touch button needs from the desktop: windows that float above the game without ever taking the focus from it,
/// and a mouse pointer that Sidekick can move. Only registered on Linux, so services that need it ask for it optionally.
/// </summary>
public interface ITouchPlatform
{
    /// <summary>
    /// Gets a value indicating whether Sidekick can have its own virtual mouse and keyboard. Without them, the pointer and the
    /// copy keys go through the desktop, which may ask the user for a permission first.
    /// </summary>
    bool HasVirtualInput { get; }

    /// <summary>
    /// Gets a value indicating whether the computer has a touchscreen. It can be plugged in later.
    /// </summary>
    bool HasTouchscreen { get; }

    /// <summary>
    /// Raised on a background thread for the fingers on the areas of <see cref="CatchTouches"/>.
    /// </summary>
    event Action<TouchContact>? Touched;

    /// <summary>
    /// Raised on a background thread when the mouse wheel turns above a caught area: where, in screen pixels, and how many steps.
    /// </summary>
    event Action<double, double, double>? Scrolled;

    /// <summary>
    /// Catches the touches on a page. Its window stays a regular one, which also gets touches in the regular way where nothing is caught.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">What kind of handle it is.</param>
    /// <param name="area">The area in screen pixels, or null to stop.</param>
    /// <param name="allScreens">All screens together, in the same pixels.</param>
    void CatchPageTouches(nint handle, string? handleDescriptor, TouchArea? area, TouchArea allScreens);

    /// <summary>
    /// Catches the touches on a floating window before a game gets them. Games lock the mouse to themselves, and X11 hands
    /// them every touch then. Where the desktop doesn't support this, touches reach the window the regular way instead.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">The native handle descriptor as Avalonia reports it.</param>
    /// <param name="area">Where the window is in screen pixels, or null when it is hidden.</param>
    /// <param name="allScreens">The area of all screens together, in the same pixels.</param>
    void CatchTouches(nint handle, string? handleDescriptor, TouchArea? area, TouchArea allScreens);

    /// <summary>
    /// Gets a value indicating whether <see cref="CatchTouches"/> and <see cref="OpenHole"/> work on this desktop.
    /// </summary>
    bool CanCatchTouches { get; }

    /// <summary>
    /// Lets the mouse and touches go through a window, until it catches them again. For something that is only there to be seen.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">The native handle descriptor as Avalonia reports it.</param>
    void LetThrough(nint handle, string? handleDescriptor);

    /// <summary>
    /// Lets the mouse through one spot of a window that catches touches, so the game sees the mouse there. Fingers that are
    /// already down stay with the window.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="hole">The spot in screen pixels, or null to close it.</param>
    void OpenHole(nint handle, TouchArea? hole);

    /// <summary>
    /// Moves the mouse pointer once, without waiting for the desktop to notice.
    /// </summary>
    /// <param name="x">The target in screen pixels.</param>
    /// <param name="y">The target in screen pixels.</param>
    /// <param name="desktop">The area of all screens together, in the same pixels.</param>
    void MovePointer(int x, int y, TouchArea desktop);

    /// <summary>
    /// Gets where the game sees the mouse pointer, in screen pixels, or null when that is unknown.
    /// </summary>
    (int X, int Y)? GetPointer();

    /// <summary>
    /// Plugs the virtual mouse and keyboard in. Called early, since the desktop needs a moment before it listens to them.
    /// </summary>
    void Prepare();

    /// <summary>
    /// Plugs the virtual mouse and keyboard in, and waits until the desktop listens to them.
    /// </summary>
    Task PrepareAsync();

    /// <summary>
    /// Pulls the virtual mouse and keyboard out when they weren't used for a moment. While a keyboard is plugged in, the
    /// desktop, Steam and the game have no reason to show their own on-screen keyboard. Does nothing while they are in use.
    /// </summary>
    void Rest();

    /// <summary>
    /// Takes a window out of the window manager's hands: it stays above everything, exactly where it is placed, and never
    /// gets the focus. Must be called before the window is shown.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">The native handle descriptor as Avalonia reports it.</param>
    void Float(nint handle, string? handleDescriptor);

    /// <summary>
    /// Puts a floating window above the other floating windows.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">The native handle descriptor as Avalonia reports it.</param>
    void Raise(nint handle, string? handleDescriptor);

    /// <summary>
    /// Moves the mouse pointer, so the game sees it hovering there.
    /// </summary>
    /// <param name="x">The target in screen pixels.</param>
    /// <param name="y">The target in screen pixels.</param>
    /// <param name="desktop">The area of all screens together, in the same pixels.</param>
    Task MovePointerAsync(int x, int y, TouchArea desktop);

    /// <summary>
    /// While the returned object is alive, <see cref="TryPressKeys"/> uses the virtual keyboard. Hotkeys pressed on a real
    /// keyboard keep using the regular input path, which takes the keys the user still holds into account.
    /// </summary>
    IDisposable BeginTouchCopy();

    /// <summary>
    /// Presses keys on the virtual keyboard.
    /// </summary>
    /// <param name="stroke">The keys, like "Ctrl+C".</param>
    /// <returns>False when the keys have to be sent the regular way.</returns>
    bool TryPressKeys(string stroke);

    /// <summary>
    /// Presses or releases one key, for the on-screen keyboard. It goes to the window that has the focus.
    /// </summary>
    /// <param name="keyCode">The key, as a Linux key code (linux/input-event-codes.h).</param>
    /// <param name="isDown">Whether the key goes down or up.</param>
    void SetKey(ushort keyCode, bool isDown);

    /// <summary>
    /// Lets keys that are Sidekick's hotkeys through to the game, for a moment in which Sidekick types something there.
    /// </summary>
    /// <param name="isPaused">Whether the hotkeys are off.</param>
    Task PauseHotkeysAsync(bool isPaused);

    /// <summary>
    /// Gives a window the focus, so the game lets go of the mouse and touches reach the window.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">The native handle descriptor as Avalonia reports it.</param>
    void Activate(nint handle, string? handleDescriptor);

    /// <summary>
    /// Puts the game away in a way that no other window can end, where the desktop can do that. The game has to have the focus.
    /// </summary>
    /// <returns>False when the desktop can't do it.</returns>
    Task<bool> HideGameAsync();

    /// <summary>
    /// Brings back a game from <see cref="HideGameAsync"/>.
    /// </summary>
    Task ReturnGameAsync();

    /// <summary>
    /// Puts the desktop in order when the game came back in another way, or Sidekick ended while it was away.
    /// </summary>
    Task TidyAfterGameAsync();

    /// <summary>
    /// Minimizes the window that has the focus.
    /// </summary>
    /// <returns>The window for <see cref="Activate"/>, or 0 when the desktop doesn't say which window has the focus.</returns>
    nint MinimizeFocusedWindow();

    /// <summary>
    /// Shows the desktop in front of all windows, or puts the windows back.
    /// </summary>
    /// <param name="isShown">Whether the desktop is shown.</param>
    void ShowDesktop(bool isShown);

    /// <summary>
    /// Gets the window that has the focus, or 0 when the desktop doesn't say it.
    /// </summary>
    nint FocusedWindow { get; }

    /// <summary>
    /// Gets whether a window from <see cref="MinimizeFocusedWindow"/> is still there.
    /// </summary>
    /// <param name="window">The window.</param>
    bool HasWindow(nint window);

    /// <summary>
    /// Makes sure that keys reach the page in a window that has the focus, and not only the window around it.
    /// </summary>
    /// <param name="handle">The native window handle.</param>
    /// <param name="handleDescriptor">The native handle descriptor as Avalonia reports it.</param>
    void FocusContent(nint handle, string? handleDescriptor);

    /// <summary>
    /// Gets a value indicating whether a copy started from the touch button is using the virtual keyboard right now.
    /// </summary>
    bool IsTouchCopyActive { get; }
}
