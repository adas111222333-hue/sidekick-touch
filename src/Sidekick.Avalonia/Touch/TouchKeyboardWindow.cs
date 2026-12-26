using System.Diagnostics;
using Avalonia;
using Avalonia.Threading;
using Sidekick.Common.Platform;
using Sidekick.Common.Ui.Touch;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// The floating on-screen keyboard. It never takes the focus, so what is typed goes to the field or the game that has it.
/// </summary>
public class TouchKeyboardWindow : FloatingWindow
{
    private static readonly TimeSpan LockTime = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// How long a key is held before it repeats, and how fast it does then. For the game, the desktop does this.
    /// </summary>
    private static readonly TimeSpan RepeatDelay = TimeSpan.FromMilliseconds(450);

    private static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(45);

    private readonly ITouchPlatform platform;

    private readonly Func<TouchInput?, bool> typeOnPage;

    private readonly DispatcherTimer repeatTimer = new();

    private (int Finger, TouchInput Input)? repeating;

    private readonly TouchKeyboardFace face = new();

    /// <summary>
    /// The key under each finger, since fast typing puts the next finger down before the last one is lifted.
    /// </summary>
    private readonly Dictionary<int, (TouchKey Key, bool IsHeld)> fingers = [];

    private (int Id, Point Start)? drag;

    private long shiftedAt;

    /// <param name="platform">Presses the keys.</param>
    /// <param name="typeOnPage">Types in a page of Sidekick instead, if the user is in one. Returns false otherwise.</param>
    public TouchKeyboardWindow(ITouchPlatform platform, Func<TouchInput?, bool> typeOnPage)
        : base(platform)
    {
        this.platform = platform;
        this.typeOnPage = typeOnPage;
        Content = face;
        repeatTimer.Tick += (_, _) => Repeat();
    }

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

    /// <inheritdoc/>
    protected override void OnFingerDown(int id, Point position)
    {
        TouchedAt = Stopwatch.GetTimestamp();
        if (position.Y < TouchKeyboardFace.BarHeight)
        {
            drag ??= (id, position);
            return;
        }

        if (face.GetKeyAt(position) is { } key)
        {
            Release(id);
            Press(id, key);
        }
    }

    /// <inheritdoc/>
    protected override void OnFingerMoved(int id, Point position)
    {
        if (drag is { } current && current.Id == id)
        {
            Dragging?.Invoke(ToPixels(position - current.Start));
        }
    }

    /// <inheritdoc/>
    protected override void OnFingerUp(int id, Point position)
    {
        TouchedAt = Stopwatch.GetTimestamp();
        if (drag is { } current && current.Id == id)
        {
            drag = null;
            Dropped?.Invoke(ToPixels(position - current.Start));
            return;
        }

        if (!fingers.TryGetValue(id, out var finger))
        {
            return;
        }

        Release(id);

        // On release, since the rest of the touch would otherwise land on what is behind the keyboard.
        switch (finger.Key.Kind)
        {
            case TouchKeyKind.Close: CloseRequested?.Invoke(); break;
            case TouchKeyKind.Switch: SwitchRequested?.Invoke(); break;
        }
    }

    /// <inheritdoc/>
    protected override void OnFingerLost(int id)
    {
        Release(id);
        if (drag?.Id == id)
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
            case TouchKeyKind.Clear when typeOnPage(new TouchInput("Clear")):
                break;
            case TouchKeyKind.Clear:
                Type(TouchKeyboardLayout.SelectAllCode, TouchKeyboardLayout.ControlCode);
                Type(TouchKeyboardLayout.BackspaceCode);
                break;
            case TouchKeyKind.Paste when typeOnPage(new TouchInput("Paste")):
                break;
            case TouchKeyKind.Paste:
                Type(TouchKeyboardLayout.PasteCode, TouchKeyboardLayout.ControlCode);
                break;
            case TouchKeyKind.Character or TouchKeyKind.Action when typeOnPage(GetInput(key)):
                StartRepeating(finger, GetInput(key)!);
                face.IsShiftOn = face.IsShiftLocked;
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

    /// <summary>
    /// Gets what a key does in a text field, or null when only the desktop can press it.
    /// </summary>
    private TouchInput? GetInput(TouchKey key) => key switch
    {
        _ when face.IsControlOn => null,
        { Kind: TouchKeyKind.Character } => new TouchInput("text", GetText(key)),
        _ => TouchKeyboardLayout.GetName(key.Code) is { } name ? new TouchInput(name) : null,
    };

    private string GetText(TouchKey key) => face.IsShiftOn ? key.ShiftLabel ?? key.Label : key.Label;

    private void StartRepeating(int finger, TouchInput input)
    {
        repeating = (finger, input);
        repeatTimer.Stop();
        repeatTimer.Interval = RepeatDelay;
        repeatTimer.Start();
    }

    private void Repeat()
    {
        repeatTimer.Interval = RepeatInterval;
        if (repeating is not { } current || !typeOnPage(current.Input))
        {
            repeatTimer.Stop();
        }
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

        if (repeating?.Finger == finger)
        {
            repeating = null;
            repeatTimer.Stop();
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
