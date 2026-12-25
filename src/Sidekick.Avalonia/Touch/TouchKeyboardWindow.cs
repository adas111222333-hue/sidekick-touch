using System.Diagnostics;
using Avalonia;
using Avalonia.Input;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// The floating on-screen keyboard. It never takes the focus, so what is typed goes to the field or the game that has it.
/// </summary>
public class TouchKeyboardWindow : FloatingWindow
{
    private static readonly TimeSpan LockTime = TimeSpan.FromMilliseconds(400);

    private readonly ITouchPlatform platform;

    private readonly TouchKeyboardFace face = new();

    /// <summary>
    /// The key under each finger, since fast typing puts the next finger down before the last one is lifted.
    /// </summary>
    private readonly Dictionary<int, (TouchKey Key, bool IsHeld)> fingers = [];

    private (int Id, Point Start)? drag;

    private long shiftedAt;

    public TouchKeyboardWindow(ITouchPlatform platform)
        : base(platform)
    {
        this.platform = platform;
        Content = face;
    }

    /// <summary>
    /// Raised right before a key is typed.
    /// </summary>
    public event Action? Typing;

    /// <summary>
    /// Raised when the player wants the keyboard gone.
    /// </summary>
    public event Action? CloseRequested;

    /// <summary>
    /// Raised when the player switches between the letters and the number pad.
    /// </summary>
    public event Action? SwitchRequested;

    /// <summary>
    /// Raised while the keyboard is dragged, with how far it moved from its place, in screen pixels.
    /// </summary>
    public event Action<PixelPoint>? Dragging;

    /// <summary>
    /// Raised when the keyboard is let go after a drag, with how far it moved. Null when the drag was interrupted.
    /// </summary>
    public event Action<PixelPoint?>? Dropped;

    /// <summary>
    /// Gets when the keyboard was last touched, as a <see cref="Stopwatch"/> timestamp.
    /// </summary>
    public long TouchedAt { get; private set; }

    /// <summary>
    /// Gets or sets a value indicating whether the number pad is shown instead of the letters.
    /// </summary>
    public bool IsNumberPad
    {
        get => ReferenceEquals(face.Rows, TouchKeyboardLayout.Numbers);
        set
        {
            ReleaseAll();
            face.Rows = value ? TouchKeyboardLayout.Numbers : TouchKeyboardLayout.Letters;
            face.InvalidateVisual();
        }
    }

    /// <summary>
    /// Lets go of every key, so none stays pressed when the keyboard goes away under a finger.
    /// </summary>
    public void ReleaseAll()
    {
        foreach (var id in fingers.Keys.ToList())
        {
            Release(id);
        }

        drag = null;
        face.IsShiftOn = face.IsShiftLocked = face.IsControlOn = false;
        face.InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        TouchedAt = Stopwatch.GetTimestamp();
        e.Handled = true;

        var position = e.GetPosition(this);
        if (position.Y < TouchKeyboardFace.BarHeight)
        {
            drag ??= (e.Pointer.Id, position);
            return;
        }

        if (face.GetKeyAt(position) is { } key)
        {
            Typing?.Invoke();
            Release(e.Pointer.Id);
            Press(e.Pointer.Id, key);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (drag is { } current && current.Id == e.Pointer.Id)
        {
            Dragging?.Invoke(ToPixels(e.GetPosition(this) - current.Start));
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        TouchedAt = Stopwatch.GetTimestamp();
        if (drag is { } current && current.Id == e.Pointer.Id)
        {
            drag = null;
            Dropped?.Invoke(ToPixels(e.GetPosition(this) - current.Start));
            return;
        }

        if (!fingers.TryGetValue(e.Pointer.Id, out var finger))
        {
            return;
        }

        Release(e.Pointer.Id);

        // On release, since the rest of the touch would otherwise land on what is behind the keyboard.
        switch (finger.Key.Kind)
        {
            case TouchKeyKind.Close: CloseRequested?.Invoke(); break;
            case TouchKeyKind.Switch: SwitchRequested?.Invoke(); break;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        Release(e.Pointer.Id);
        if (drag?.Id == e.Pointer.Id)
        {
            drag = null;
            Dropped?.Invoke(null);
        }
    }

    private void Press(int finger, TouchKey key)
    {
        face.SetPressed(key, true);
        var isHeld = false;
        switch (key.Kind)
        {
            case TouchKeyKind.Shift:
                PressShift();
                break;
            case TouchKeyKind.Control:
                face.IsControlOn = !face.IsControlOn;
                break;
            case TouchKeyKind.Clear:
                Type(TouchKeyboardLayout.SelectAllCode, TouchKeyboardLayout.ControlCode);
                Type(TouchKeyboardLayout.BackspaceCode);
                break;
            case TouchKeyKind.Character or TouchKeyKind.Action when face.IsShiftOn || face.IsControlOn:
                List<ushort> modifiers = [];
                if (face.IsControlOn) modifiers.Add(TouchKeyboardLayout.ControlCode);
                if (face.IsShiftOn) modifiers.Add(TouchKeyboardLayout.ShiftCode);
                Type(key.Code, [.. modifiers]);
                face.IsControlOn = false;
                face.IsShiftOn = face.IsShiftLocked;
                break;
            case TouchKeyKind.Character or TouchKeyKind.Action:
                // Stays down as long as the finger does, so the desktop repeats it like on a real keyboard.
                platform.SetKey(key.Code, true);
                isHeld = true;
                break;
        }

        fingers[finger] = (key, isHeld);
        face.InvalidateVisual();
    }

    private void PressShift()
    {
        if (face.IsShiftOn && !face.IsShiftLocked && Stopwatch.GetElapsedTime(shiftedAt) < LockTime)
        {
            face.IsShiftLocked = true;
            return;
        }

        face.IsShiftOn = !face.IsShiftOn;
        face.IsShiftLocked = false;
        shiftedAt = Stopwatch.GetTimestamp();
    }

    private void Release(int finger)
    {
        if (!fingers.Remove(finger, out var held))
        {
            return;
        }

        if (held.IsHeld)
        {
            platform.SetKey(held.Key.Code, false);
        }

        face.SetPressed(held.Key, false);
    }

    private void Type(ushort code, params ushort[] modifiers)
    {
        foreach (var modifier in modifiers)
        {
            platform.SetKey(modifier, true);
        }

        platform.SetKey(code, true);
        platform.SetKey(code, false);
        foreach (var modifier in modifiers)
        {
            platform.SetKey(modifier, false);
        }
    }

    private PixelPoint ToPixels(Vector vector) => new((int)Math.Round(vector.X * DesktopScaling), (int)Math.Round(vector.Y * DesktopScaling));
}
