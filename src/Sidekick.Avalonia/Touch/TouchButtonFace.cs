using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Draws the round touch button.
/// </summary>
public class TouchButtonFace : Control
{
    private static readonly IBrush ReadyBrush = SolidColorBrush.Parse("#6D28D9");
    private static readonly IBrush PickingBrush = SolidColorBrush.Parse("#D97706");
    private static readonly IBrush CheckingBrush = SolidColorBrush.Parse("#57534E");
    private static readonly IBrush CloseBrush = SolidColorBrush.Parse("#B91C1C");
    private static readonly IBrush KeyboardBrush = SolidColorBrush.Parse("#292524");
    private static readonly IBrush LiftedBrush = SolidColorBrush.Parse("#F59E0B");
    private static readonly IBrush RingBrush = SolidColorBrush.Parse("#E7E5E4");

    // Icons on a 24 by 24 grid.
    private static readonly Geometry TagIcon = Geometry.Parse("M12.6,2.6 A2,2 0 0 0 11.2,2 H4 A2,2 0 0 0 2,4 V11.2 A2,2 0 0 0 2.6,12.6 L11.3,21.3 A2.4,2.4 0 0 0 14.7,21.3 L21.3,14.7 A2.4,2.4 0 0 0 21.3,11.3 Z");
    private static readonly Geometry TagHoleIcon = Geometry.Parse("M6.2,7.5 A1.3,1.3 0 1 0 8.8,7.5 A1.3,1.3 0 1 0 6.2,7.5 Z");
    private static readonly Geometry CrossIcon = Geometry.Parse("M18,6 L6,18 M6,6 L18,18");
    private static readonly Geometry DotsIcon = Geometry.Parse("M5,12 L5.01,12 M12,12 L12.01,12 M19,12 L19.01,12");

    // Three nodes of a passive tree.
    private static readonly Geometry BuildIcon = Geometry.Parse("M9.5,5.5 A2.5,2.5 0 1 0 14.5,5.5 A2.5,2.5 0 1 0 9.5,5.5 Z M3,18 A2.5,2.5 0 1 0 8,18 A2.5,2.5 0 1 0 3,18 Z M16,18 A2.5,2.5 0 1 0 21,18 A2.5,2.5 0 1 0 16,18 Z M12,8 V12 M12,12 L6.8,15.8 M12,12 L17.2,15.8");

    private static readonly Geometry KeyboardIcon = Geometry.Parse("M4,5 H20 A2,2 0 0 1 22,7 V17 A2,2 0 0 1 20,19 H4 A2,2 0 0 1 2,17 V7 A2,2 0 0 1 4,5 Z M6,9 L6.01,9 M10,9 L10.01,9 M14,9 L14.01,9 M18,9 L18.01,9 M8,12.2 L8.01,12.2 M12,12.2 L12.01,12.2 M16,12.2 L16.01,12.2 M8,15.5 H16");

    // A magnifying glass, since the search helper is what it opens the first time.
    private static readonly Geometry ToolsIcon = Geometry.Parse("M4,10.5 A6.5,6.5 0 1 0 17,10.5 A6.5,6.5 0 1 0 4,10.5 Z M15.2,15.2 L20.5,20.5");

    // Two arrows, to the middle and to the corners.
    private static readonly Geometry MinimizeIcon = Geometry.Parse("M4,14 H10 V20 M20,10 H14 V4 M14,10 L21,3 M3,21 L10,14");
    private static readonly Geometry ReturnIcon = Geometry.Parse("M15,3 H21 V9 M9,21 H3 V15 M21,3 L14,10 M3,21 L10,14");

    private TouchButtonState state;

    private bool isPressed;

    private bool isLifted;

    /// <summary>
    /// Gets or sets what the button shows.
    /// </summary>
    public TouchButtonState State
    {
        get => state;
        set
        {
            state = value;
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether a finger is on the button.
    /// </summary>
    public bool IsPressed
    {
        get => isPressed;
        set
        {
            isPressed = value;
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the button was held long enough to be moved.
    /// </summary>
    public bool IsLifted
    {
        get => isLifted;
        set
        {
            isLifted = value;
            InvalidateVisual();
        }
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (size <= 0)
        {
            return;
        }

        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = size / 2 - 2;
        if (IsPressed && !IsLifted)
        {
            radius *= 0.92;
        }

        var (brush, icon) = State switch
        {
            TouchButtonState.Picking => (PickingBrush, CrossIcon),
            TouchButtonState.Checking => (CheckingBrush, DotsIcon),
            TouchButtonState.Close => (CloseBrush, CrossIcon),
            TouchButtonState.Keyboard => (KeyboardBrush, KeyboardIcon),
            TouchButtonState.Build => (KeyboardBrush, BuildIcon),
            TouchButtonState.KeyboardOpen => (ReadyBrush, KeyboardIcon),
            TouchButtonState.Minimize => (KeyboardBrush, MinimizeIcon),
            TouchButtonState.Tools => (KeyboardBrush, ToolsIcon),
            TouchButtonState.Return => (ReadyBrush, ReturnIcon),
            _ => (ReadyBrush, TagIcon),
        };

        context.DrawEllipse(brush, new Pen(IsLifted ? LiftedBrush : RingBrush, Math.Max(1.5, size / (IsLifted ? 12 : 32))), center, radius, radius);

        var scale = radius * 1.05 / 24;
        var transform = Matrix.CreateTranslation(-12, -12) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(center.X, center.Y);
        using (context.PushTransform(transform))
        {
            var pen = new Pen(Brushes.White, State is TouchButtonState.Picking or TouchButtonState.Checking or TouchButtonState.Close ? 3.2 : 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            context.DrawGeometry(null, pen, icon);
            if (State == TouchButtonState.Ready)
            {
                context.DrawGeometry(Brushes.White, null, TagHoleIcon);
            }
        }
    }
}
