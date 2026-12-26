using Avalonia;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// An almost invisible sheet over the whole screen. While an item is picked, it catches the tap: to the game, a tap is a
/// click, so it would pick the item up instead of showing it.
/// </summary>
public class TouchSheetWindow : FloatingWindow
{
    private readonly TouchSheet sheet = new();

    private bool isPicking;

    public TouchSheetWindow(ITouchPlatform platform)
        : base(platform)
    {
        Content = sheet;
    }

    /// <summary>
    /// Raised when an item was tapped, with the place where the finger was lifted, in screen pixels.
    /// </summary>
    public event Action<PixelPoint>? Picked;

    /// <summary>
    /// Shows the sheet to pick an item.
    /// </summary>
    public void ShowPicking(TouchArea screen, string hint, bool isHintAtBottom)
    {
        sheet.IsHintAtBottom = isHintAtBottom;
        isPicking = true;
        sheet.Hint = hint;
        sheet.IsShaded = true;
        sheet.Finger = null;
        sheet.DropTarget = null;
        sheet.InvalidateVisual();
        ShowAt(screen);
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
        sheet.Finger = null;
        sheet.DropTarget = new Rect(
            (target.X - screen.X) / DesktopScaling,
            (target.Y - screen.Y) / DesktopScaling,
            target.Width / DesktopScaling,
            target.Height / DesktopScaling);
        sheet.InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnFingerDown(int id, Point position) => Follow(position);

    /// <inheritdoc/>
    protected override void OnFingerMoved(int id, Point position)
    {
        if (sheet.Finger != null)
        {
            Follow(position);
        }
    }

    /// <inheritdoc/>
    protected override void OnFingerUp(int id, Point position)
    {
        if (!isPicking || sheet.Finger == null)
        {
            return;
        }

        // The place where the finger is lifted counts, so the player can slide onto a small item first.
        isPicking = false;
        sheet.Finger = null;
        Picked?.Invoke(new PixelPoint(
            Area.X + (int)Math.Round(position.X * DesktopScaling),
            Area.Y + (int)Math.Round(position.Y * DesktopScaling)));
    }

    /// <inheritdoc/>
    protected override void OnFingerLost(int id)
    {
        sheet.Finger = null;
        sheet.InvalidateVisual();
    }

    private void Follow(Point position)
    {
        if (!isPicking)
        {
            return;
        }

        sheet.Finger = position;
        sheet.InvalidateVisual();
    }
}
