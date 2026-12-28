using Avalonia;
using Avalonia.Threading;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// The floating price check button. A tap acts, a slide from it aims at an item, and holding it first moves it. Holding it
/// without moving opens its settings.
/// </summary>
public class TouchButtonWindow : FloatingWindow
{
    /// <summary>
    /// How far a finger may slide before it is a drag, in device independent units. Fingers never stay still.
    /// </summary>
    private const double DragDistance = 14;

    /// <summary>
    /// How far it slides before it aims at an item. Less is still a tap, since a thumb rolls a bit when it hits the button in a hurry.
    /// </summary>
    private const double AimDistance = 34;

    private static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(650);

    private readonly TouchButtonFace face = new();

    private readonly DispatcherTimer holdTimer = new() { Interval = HoldTime };

    private Point? pressedAt;

    private bool isDragging;

    private bool isAiming;

    /// <summary>
    /// Whether the finger rested on the button, so it can be moved.
    /// </summary>
    private bool isHeld;

    private double slid;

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
    /// Raised when the button was held and let go without moving it.
    /// </summary>
    public event Action? Held;

    /// <summary>
    /// Raised while a finger slides from the button to an item, with the finger in screen pixels and how far it slid.
    /// </summary>
    public event Action<PixelPoint, double>? Aiming;

    /// <summary>
    /// Raised when that finger is lifted. False when the touch was interrupted.
    /// </summary>
    public event Action<bool>? AimEnded;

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
    /// Gets or sets a value indicating whether sliding from the button aims at an item. It moves the button otherwise.
    /// </summary>
    public bool CanAim { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the button can be held, to move it or open its settings. Otherwise a long press is a tap, too.
    /// </summary>
    public bool CanHold { get; set; }

    /// <inheritdoc/>
    protected override double HitMargin => CanHold ? 14 : 8;

    /// <summary>
    /// Gets a value indicating whether a finger is on the button.
    /// </summary>
    public bool IsTouched => pressedAt != null;

    /// <inheritdoc/>
    protected override void OnFingerDown(int id, Point position)
    {
        pressedAt = position;
        isDragging = false;
        isAiming = false;
        isHeld = false;
        slid = 0;
        face.IsPressed = true;
        UpdateOpacity();
        if (CanHold)
        {
            holdTimer.Start();
        }

        Pressed?.Invoke();
    }

    /// <inheritdoc/>
    protected override void OnFingerMoved(int id, Point position)
    {
        if (pressedAt is not { } start)
        {
            return;
        }

        // The window stays where it is during the drag, so these positions stay comparable. The controller draws where the
        // button would land.
        var moved = position - start;
        slid = Math.Max(slid, Math.Sqrt(moved.X * moved.X + moved.Y * moved.Y));
        if (slid < DragDistance)
        {
            return;
        }

        holdTimer.Stop();
        if (!isHeld)
        {
            if (!isAiming && (!CanAim || slid < AimDistance))
            {
                return;
            }

            isAiming = true;
            var pixels = ToPixels(position);
            Aiming?.Invoke(new PixelPoint(Area.X + pixels.X, Area.Y + pixels.Y), slid);
            return;
        }

        isDragging = true;
        face.IsVisible = false;
        Dragging?.Invoke(ToPixels(moved));
    }

    /// <inheritdoc/>
    protected override void OnFingerUp(int id, Point position)
    {
        if (pressedAt is not { } start)
        {
            return;
        }

        var wasDragging = isDragging;
        var wasAiming = isAiming;
        var wasHeld = isHeld;
        var moved = ToPixels(position - start);
        Reset();
        if (wasAiming)
        {
            AimEnded?.Invoke(true);
        }
        else if (wasDragging)
        {
            Dropped?.Invoke(moved);
        }
        else if (wasHeld)
        {
            Held?.Invoke();
        }
        else if (Math.Sqrt(moved.X * (double)moved.X + moved.Y * (double)moved.Y) < AimDistance * DesktopScaling)
        {
            ButtonTapped?.Invoke();
        }
    }

    /// <inheritdoc/>
    protected override void OnFingerLost(int id)
    {
        if (pressedAt == null)
        {
            return;
        }

        var wasDragging = isDragging;
        var wasAiming = isAiming;
        Reset();
        if (wasDragging)
        {
            Dropped?.Invoke(null);
        }

        if (wasAiming)
        {
            AimEnded?.Invoke(false);
        }
    }

    private void OnHeld(object? sender, EventArgs e)
    {
        holdTimer.Stop();
        if (pressedAt != null && !isDragging && !isAiming)
        {
            isHeld = true;
            face.IsLifted = true;
        }
    }

    private void Reset()
    {
        holdTimer.Stop();
        pressedAt = null;
        isDragging = false;
        isAiming = false;
        isHeld = false;
        face.IsPressed = false;
        face.IsLifted = false;
        face.IsVisible = true;
        UpdateOpacity();
    }

    private void UpdateOpacity() => face.Opacity = (State is TouchButtonState.Ready or TouchButtonState.Build or TouchButtonState.Keyboard or TouchButtonState.Minimize or TouchButtonState.Tools or TouchButtonState.Return) && !IsTouched ? IdleOpacity : 1;

    private PixelPoint ToPixels(Vector vector) => new((int)Math.Round(vector.X * DesktopScaling), (int)Math.Round(vector.Y * DesktopScaling));
}
