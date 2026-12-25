using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// A window that floats above the game without ever taking the focus from it, so the game keeps receiving the keys.
/// </summary>
public abstract class FloatingWindow : Window
{
    private readonly ITouchPlatform platform;

    private bool isFloating;

    protected FloatingWindow(ITouchPlatform platform)
    {
        this.platform = platform;
        Title = "Sidekick Touch";
        WindowDecorations = WindowDecorations.None;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        ShowActivated = false;
        MinWidth = 1;
        MinHeight = 1;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];

        // A fully transparent background would let Avalonia ignore touches on it.
        Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
    }

    /// <summary>
    /// Gets where the window was last placed, in screen pixels.
    /// </summary>
    public TouchArea Area { get; private set; }

    /// <summary>
    /// Shows the window at a place, or moves it there.
    /// </summary>
    public void ShowAt(TouchArea area)
    {
        if (!isFloating && TryGetPlatformHandle() is { } handle)
        {
            platform.Float(handle.Handle, handle.HandleDescriptor);
            isFloating = true;
        }

        if (IsVisible && area == Area)
        {
            return;
        }

        Place(area);
        if (!IsVisible)
        {
            Show();

            // The scaling is that of the screen the window is on, which is only certain once it is shown there.
            Place(area);
        }
    }

    /// <summary>
    /// Puts the window above the other floating windows.
    /// </summary>
    public void Raise()
    {
        if (IsVisible && TryGetPlatformHandle() is { } handle)
        {
            platform.Raise(handle.Handle, handle.HandleDescriptor);
        }
    }

    private void Place(TouchArea area)
    {
        Area = area;
        Position = new PixelPoint(area.X, area.Y);
        Width = area.Width / DesktopScaling;
        Height = area.Height / DesktopScaling;
    }
}
