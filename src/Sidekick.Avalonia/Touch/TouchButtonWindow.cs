using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// The floating price check button. A tap acts, a drag moves it, and holding it opens its settings.
/// </summary>
public class TouchButtonWindow : FloatingWindow
{
    /// <summary>
    /// How far a finger may slide before it is a drag, in device independent units. Fingers never stay still.
    /// </summary>
    private const double DragDistance = 14;

    private static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(650);

    private readonly TouchButtonFace face = new();

    private readonly DispatcherTimer holdTimer = new() { Interval = HoldTime };

    private Point? pressedAt;

    private bool isDragging;

    private bool isHandled;

    private double idleOpacity = 1;

    public TouchButtonWindow(ITouchPlatform platform)
        : base(platform)
    {
        Content = face;
        holdTimer.Tick += OnHeld;
    }

    /// <summary>
    /// Raised when a finger lands on the button, before it is known what it will do.
    /// </summary>
    public event Action? Pressed;

    /// <summary>
    /// Raised when the button is tapped.
    /// </summary>
    public event Action? ButtonTapped;

    /// <summary>
    /// Raised when a finger rests on the button.
    /// </summary>
    public event Action? Held;

    /// <summary>
    /// Raised while the button is dragged, with how far it moved from its place, in screen pixels.
    /// </summary>
    public event Action<PixelPoint>? Dragging;

    /// <summary>
    /// Raised when the button is let go after a drag, with how far it moved. Null when the drag was interrupted.
    /// </summary>
    public event Action<PixelPoint?>? Dropped;

    /// <summary>
    /// Gets or sets what the button shows.
    /// </summary>
    public TouchButtonState State
    {
        get => face.State;
        set
        {
            if (face.State == value)
            {
                return;
            }

            face.State = value;
            UpdateOpacity();
        }
    }

    /// <summary>
    /// Gets or sets how opaque the button is while it waits to be used.
    /// </summary>
    public double IdleOpacity
    {
        get => idleOpacity;
        set
        {
            idleOpacity = value;
            UpdateOpacity();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a finger is on the button.
    /// </summary>
    public bool IsTouched => pressedAt != null;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        pressedAt = e.GetPosition(this);
        isDragging = false;
        isHandled = false;
        face.IsPressed = true;
        UpdateOpacity();
        holdTimer.Start();
        Pressed?.Invoke();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (pressedAt is not { } start || isHandled)
        {
            return;
        }

        // The window stays where it is during the drag, so these positions stay comparable. The controller draws where the
        // button would land.
        var moved = e.GetPosition(this) - start;
        if (!isDragging && Math.Sqrt(moved.X * moved.X + moved.Y * moved.Y) < DragDistance)
        {
            return;
        }

        holdTimer.Stop();
        isDragging = true;
        face.IsVisible = false;
        Dragging?.Invoke(ToPixels(moved));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (pressedAt is not { } start)
        {
            return;
        }

        var wasDragging = isDragging;
        var wasHandled = isHandled;
        var moved = ToPixels(e.GetPosition(this) - start);
        Reset();
        if (wasHandled)
        {
            return;
        }

        if (wasDragging)
        {
            Dropped?.Invoke(moved);
        }
        else
        {
            ButtonTapped?.Invoke();
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (pressedAt == null)
        {
            return;
        }

        var wasDragging = isDragging;
        Reset();
        if (wasDragging)
        {
            Dropped?.Invoke(null);
        }
    }

    private void OnHeld(object? sender, EventArgs e)
    {
        holdTimer.Stop();
        if (pressedAt == null || isDragging)
        {
            return;
        }

        isHandled = true;
        Held?.Invoke();
    }

    private void Reset()
    {
        holdTimer.Stop();
        pressedAt = null;
        isDragging = false;
        isHandled = false;
        face.IsPressed = false;
        face.IsVisible = true;
        UpdateOpacity();
    }

    private void UpdateOpacity() => face.Opacity = (State is TouchButtonState.Ready or TouchButtonState.Keyboard) && !IsTouched ? IdleOpacity : 1;

    private PixelPoint ToPixels(Vector vector) => new((int)Math.Round(vector.X * DesktopScaling), (int)Math.Round(vector.Y * DesktopScaling));
}
