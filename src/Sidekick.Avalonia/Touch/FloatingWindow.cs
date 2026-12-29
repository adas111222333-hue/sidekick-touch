using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
    /// Gets or sets a value indicating whether fingers and the mouse can use the window. Else everything goes through it. Set this before showing it.
    /// </summary>
    public bool IsTouchable { get; set; } = true;

    /// <summary>
    /// Gets the area that reacts to fingers, which can be a bit bigger than what is drawn.
    /// </summary>
    public TouchArea HitArea
    {
        get
        {
            if (!IsTouchable) return default;

            var margin = (int)(HitMargin * DesktopScaling);
            return new TouchArea(Area.X - margin, Area.Y - margin, Area.Width + margin * 2, Area.Height + margin * 2);
        }
    }

    /// <summary>
    /// Gets how far next to the window a finger still hits it, in device independent units.
    /// </summary>
    protected virtual double HitMargin => 0;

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
            TouchRouter.Raise(this, platform);

            // The scaling is that of the screen the window is on, which is only certain once it is shown there.
            Place(area);
        }

        if (IsTouchable)
        {
            CatchTouches(HitArea);
        }
        else if (TryGetPlatformHandle() is { } own)
        {
            platform.LetThrough(own.Handle, own.HandleDescriptor);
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
            TouchRouter.Raise(this, platform);
        }
    }

    /// <summary>
    /// Handles a touch that the desktop caught for this window.
    /// </summary>
    internal void Handle(TouchContact contact)
    {
        var position = new Point((contact.X - Area.X) / DesktopScaling, (contact.Y - Area.Y) / DesktopScaling);
        switch (contact.Phase)
        {
            case TouchPhase.Down: OnFingerDown(contact.Id, position); break;
            case TouchPhase.Move: OnFingerMoved(contact.Id, position); break;
            case TouchPhase.Up: OnFingerUp(contact.Id, position); break;
            case TouchPhase.Cancel: OnFingerLost(contact.Id); break;
        }
    }

    /// <summary>
    /// Called when a finger lands on the window.
    /// </summary>
    /// <param name="id">Tells several fingers apart.</param>
    /// <param name="position">Where the finger is in the window.</param>
    protected virtual void OnFingerDown(int id, Point position)
    {
    }

    /// <summary>
    /// Called when a finger moves that landed on the window, or a mouse moves over it.
    /// </summary>
    /// <param name="id">Tells several fingers apart.</param>
    /// <param name="position">Where the finger is, which may be outside of the window.</param>
    protected virtual void OnFingerMoved(int id, Point position)
    {
    }

    /// <summary>
    /// Called when a finger is lifted that landed on the window.
    /// </summary>
    /// <param name="id">Tells several fingers apart.</param>
    /// <param name="position">Where the finger was, which may be outside of the window.</param>
    protected virtual void OnFingerUp(int id, Point position)
    {
    }

    /// <summary>
    /// Called when a touch ends without the finger being lifted, so it should do nothing.
    /// </summary>
    /// <param name="id">Tells several fingers apart.</param>
    protected virtual void OnFingerLost(int id)
    {
    }

    /// <inheritdoc/>
    protected sealed override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        OnFingerDown(e.Pointer.Id, e.GetPosition(this));
    }

    /// <inheritdoc/>
    protected sealed override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        OnFingerMoved(e.Pointer.Id, e.GetPosition(this));
    }

    /// <inheritdoc/>
    protected sealed override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        OnFingerUp(e.Pointer.Id, e.GetPosition(this));
    }

    /// <inheritdoc/>
    protected sealed override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        OnFingerLost(e.Pointer.Id);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && !IsVisible)
        {
            CatchTouches(null);
            TouchRouter.Remove(this);
        }
    }

    private void CatchTouches(TouchArea? area)
    {
        if (TryGetPlatformHandle() is { } handle)
        {
            platform.CatchTouches(handle.Handle, handle.HandleDescriptor, area, GetAllScreens(this));
        }
    }

    /// <summary>
    /// Gets the area of all screens together.
    /// </summary>
    /// <param name="window">Any window.</param>
    internal static TouchArea GetAllScreens(Window window)
    {
        var screens = window.Screens.All;
        if (screens.Count == 0)
        {
            return default;
        }

        var left = screens.Min(screen => screen.Bounds.X);
        var top = screens.Min(screen => screen.Bounds.Y);
        return new TouchArea(left, top, screens.Max(screen => screen.Bounds.Right) - left, screens.Max(screen => screen.Bounds.Bottom) - top);
    }

    private void Place(TouchArea area)
    {
        Area = area;
        Position = new PixelPoint(area.X, area.Y);
        Width = area.Width / DesktopScaling;
        Height = area.Height / DesktopScaling;
    }
}
