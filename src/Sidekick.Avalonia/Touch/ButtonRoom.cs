using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Keeps Sidekick's windows and the floating buttons apart. The buttons stay where the player put them, so the windows open next to them.
/// </summary>
internal static class ButtonRoom
{
    /// <summary>
    /// The space between a window and the buttons, in device independent units.
    /// </summary>
    private const double Gap = 8;

    /// <summary>
    /// Gets or sets what gives the place of all buttons together on a screen, or null while they aren't used.
    /// </summary>
    public static Func<Screen, TouchArea?>? GetButtons { get; set; }

    /// <summary>
    /// Whether a window fits next to the buttons, on either side.
    /// </summary>
    /// <param name="screen">The screen in pixels.</param>
    /// <param name="buttons">The place of the buttons.</param>
    /// <param name="width">The width of the window in pixels.</param>
    /// <param name="scaling">The scaling of the screen.</param>
    public static bool Fits(TouchArea screen, TouchArea buttons, int width, double scaling)
    {
        var needed = width + (int)(Gap * scaling);
        return buttons.X - screen.X >= needed || screen.Right - buttons.Right >= needed;
    }

    /// <summary>
    /// Moves a window that is about to be placed next to the buttons, when it would be under them.
    /// </summary>
    /// <param name="screen">The screen.</param>
    /// <param name="position">Where the window would go.</param>
    /// <param name="width">Its width in pixels.</param>
    /// <param name="height">Its height in pixels.</param>
    /// <returns>Where it goes.</returns>
    public static PixelPoint Avoid(Screen screen, PixelPoint position, int width, int height)
    {
        if (GetButtons?.Invoke(screen) is not { } buttons)
        {
            return position;
        }

        var gap = (int)(Gap * screen.Scaling);
        if (position.X >= buttons.Right + gap || position.X + width + gap <= buttons.X || position.Y >= buttons.Bottom || position.Y + height <= buttons.Y)
        {
            return position;
        }

        var left = buttons.X - gap - width;
        var right = buttons.Right + gap;
        var hasLeft = left >= screen.Bounds.X;
        var hasRight = right + width <= screen.Bounds.Right;
        if (!hasLeft && !hasRight)
        {
            return position;
        }

        var isCloserToLeft = position.X - left <= right - position.X;
        return position.WithX(hasLeft && (isCloserToLeft || !hasRight) ? left : right);
    }

    /// <summary>
    /// Moves a window that was already open when the buttons came up.
    /// </summary>
    /// <param name="window">The window.</param>
    public static void MakeRoom(Window window)
    {
        if (window is not { IsVisible: true, WindowState: WindowState.Normal } || window.Screens.ScreenFromWindow(window) is not { } screen)
        {
            return;
        }

        var frame = window.FrameSize ?? window.ClientSize;
        var position = Avoid(screen, window.Position, (int)(frame.Width * window.DesktopScaling), (int)(frame.Height * window.DesktopScaling));
        if (position != window.Position)
        {
            window.Position = position;
        }
    }
}
