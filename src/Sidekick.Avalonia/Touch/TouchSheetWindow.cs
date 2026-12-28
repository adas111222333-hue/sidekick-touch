using System.Diagnostics;
using Avalonia;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// An almost invisible sheet over the whole screen. While an item is picked, it catches the tap: to the game, a tap is a
/// click, so it would pick the item up instead of showing it.
/// </summary>
public class TouchSheetWindow : FloatingWindow
{
    private readonly ITouchPlatform platform;

    private readonly TouchSheet sheet = new();

    private bool isPicking;

    private (int Id, Point Start, double Slid)? finger;

    public TouchSheetWindow(ITouchPlatform platform)
        : base(platform)
    {
        this.platform = platform;
        Content = sheet;
    }

    /// <summary>
    /// Raised while a finger aims at an item, with the place in screen pixels.
    /// </summary>
    public event Action<PixelPoint>? Aimed;

    /// <summary>
    /// Raised when the finger is lifted, with the place it aimed at, in screen pixels.
    /// </summary>
    public event Action<PixelPoint>? Picked;

    /// <summary>
    /// Gets a value indicating whether a finger is on the sheet. The desktop then gives it every other finger, too, wherever they land.
    /// </summary>
    public bool IsTouched => finger != null;

    /// <summary>
    /// Shows the sheet without anything on it. It only keeps touches away from the game.
    /// </summary>
    /// <param name="screen">The screen to cover.</param>
    public void ShowEmpty(TouchArea screen)
    {
        sheet.Hint = null;
        sheet.IsShaded = false;
        sheet.IsBusy = false;
        sheet.Target = null;
        sheet.DropTarget = null;
        isPicking = false;
        finger = null;
        ShowAt(screen);
        OpenHole(null);
        sheet.InvalidateVisual();
    }

    /// <summary>
    /// Shows the sheet to pick an item.
    /// </summary>
    /// <param name="screen">The screen to cover.</param>
    /// <param name="hint">What to tell the player.</param>
    /// <param name="isHintAtBottom">Whether to show that at the bottom.</param>
    /// <param name="slotSize">The size of an item in the inventory, in screen pixels.</param>
    public void ShowPicking(TouchArea screen, string hint, bool isHintAtBottom, int slotSize)
    {
        sheet.IsHintAtBottom = isHintAtBottom;
        sheet.Hint = hint;
        sheet.IsShaded = true;
        sheet.IsBusy = false;
        sheet.Target = null;
        sheet.DropTarget = null;
        isPicking = true;
        finger = null;
        ShowAt(screen);
        OpenHole(null);
        sheet.TargetSize = slotSize / DesktopScaling;
        sheet.InvalidateVisual();
    }

    /// <summary>
    /// Shows that the item is being looked up. Taps are still kept away from the game.
    /// </summary>
    public void ShowChecking(PixelPoint target)
    {
        isPicking = false;
        finger = null;
        sheet.IsBusy = true;
        sheet.Hint = "Checking...";
        ShowTarget(target);
    }

    /// <summary>
    /// Shows what the player aims at.
    /// </summary>
    /// <param name="target">The place in screen pixels.</param>
    public void ShowTarget(PixelPoint target)
    {
        sheet.Target = new Point((target.X - Area.X) / DesktopScaling, (target.Y - Area.Y) / DesktopScaling);
        sheet.InvalidateVisual();
    }

    /// <summary>
    /// Shows where the dragged button or keyboard would land.
    /// </summary>
    public void ShowDropTarget(TouchArea screen, TouchArea target, bool isRound = true)
    {
        sheet.IsDropTargetRound = isRound;
        isPicking = false;
        ShowAt(screen);
        sheet.Hint = null;
        sheet.IsShaded = false;
        sheet.Target = null;
        sheet.DropTarget = new Rect(
            (target.X - screen.X) / DesktopScaling,
            (target.Y - screen.Y) / DesktopScaling,
            target.Width / DesktopScaling,
            target.Height / DesktopScaling);
        sheet.InvalidateVisual();
    }

    /// <summary>
    /// Lets the mouse through to the game in one spot.
    /// </summary>
    /// <param name="hole">The spot in screen pixels, or null for none.</param>
    public void OpenHole(TouchArea? hole)
    {
        if (TryGetPlatformHandle() is { } handle)
        {
            platform.OpenHole(handle.Handle, hole);
        }
    }

    /// <summary>
    /// Gets when a finger landed on the sheet or was lifted the last time.
    /// </summary>
    public long TouchedAt { get; private set; }

    /// <inheritdoc/>
    protected override void OnFingerDown(int id, Point position)
    {
        TouchedAt = Stopwatch.GetTimestamp();
        if (isPicking && finger == null)
        {
            finger = (id, position, 0);
            Aim(position, 0);
        }
    }

    /// <inheritdoc/>
    protected override void OnFingerMoved(int id, Point position)
    {
        if (!isPicking || finger is not { } current || current.Id != id)
        {
            return;
        }

        var slid = Math.Max(current.Slid, Point.Distance(position, current.Start));
        finger = current with { Slid = slid };
        Aim(position, slid);
    }

    /// <inheritdoc/>
    protected override void OnFingerUp(int id, Point position)
    {
        TouchedAt = Stopwatch.GetTimestamp();
        if (!isPicking || finger is not { } current || current.Id != id)
        {
            return;
        }

        // What the player aims at when the finger is lifted counts, so it is fine to slide onto a small item first.
        isPicking = false;
        finger = null;
        Picked?.Invoke(ToTarget(position, current.Slid));
    }

    /// <inheritdoc/>
    protected override void OnFingerLost(int id)
    {
        if (finger?.Id == id)
        {
            finger = null;
            sheet.Target = null;
            sheet.InvalidateVisual();
        }
    }

    private void Aim(Point position, double slid)
    {
        var target = ToTarget(position, slid);
        ShowTarget(target);
        Aimed?.Invoke(target);
    }

    private PixelPoint ToTarget(Point position, double slid)
    {
        var target = TouchAim.GetTarget(position, slid, Area.Height / DesktopScaling);
        return new PixelPoint(Area.X + (int)Math.Round(target.X * DesktopScaling), Area.Y + (int)Math.Round(target.Y * DesktopScaling));
    }
}
