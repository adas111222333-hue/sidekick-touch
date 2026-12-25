using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// What <see cref="TouchSheetWindow"/> draws: a hint and a ring under the finger while an item is picked, or the outline of
/// the button while it is dragged.
/// </summary>
public class TouchSheet : Control
{
    private static readonly IBrush Shade = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0));
    private static readonly IBrush HintBackground = new SolidColorBrush(Color.FromArgb(235, 28, 25, 23));
    private static readonly IBrush Accent = SolidColorBrush.Parse("#F59E0B");
    private static readonly IBrush DropFill = new SolidColorBrush(Color.FromArgb(150, 109, 40, 217));
    private static readonly IBrush Outline = new SolidColorBrush(Color.FromArgb(200, 0, 0, 0));

    /// <summary>
    /// Gets or sets the hint at the top, or null for none.
    /// </summary>
    public string? Hint { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the hint is at the bottom instead, so the button doesn't cover it.
    /// </summary>
    public bool IsHintAtBottom { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the game is slightly darkened, to show that touches don't reach it.
    /// </summary>
    public bool IsShaded { get; set; }

    /// <summary>
    /// Gets or sets where the finger is.
    /// </summary>
    public Point? Finger { get; set; }

    /// <summary>
    /// Gets or sets where the dragged button or keyboard would land.
    /// </summary>
    public Rect? DropTarget { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the dragged thing is round, like the button.
    /// </summary>
    public bool IsDropTargetRound { get; set; } = true;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (IsShaded)
        {
            context.FillRectangle(Shade, new Rect(Bounds.Size));
        }

        if (DropTarget is { } target)
        {
            var radius = IsDropTargetRound ? target.Width / 2 : 14;
            context.DrawRectangle(DropFill, new Pen(Brushes.White, 2), target.Deflate(2), radius, radius);
        }

        if (Finger is { } finger)
        {
            // Big enough to show around a fingertip, with lines that meet at the exact spot.
            const double radius = 46;
            foreach (var pen in new[] { new Pen(Outline, 6), new Pen(Accent, 3) })
            {
                context.DrawEllipse(null, pen, finger, radius, radius);
                context.DrawLine(pen, finger - new Point(radius + 18, 0), finger - new Point(radius - 14, 0));
                context.DrawLine(pen, finger + new Point(radius - 14, 0), finger + new Point(radius + 18, 0));
                context.DrawLine(pen, finger - new Point(0, radius + 18), finger - new Point(0, radius - 14));
                context.DrawLine(pen, finger + new Point(0, radius - 14), finger + new Point(0, radius + 18));
            }
        }

        if (Hint is { } hint)
        {
            var layout = new FormattedText(hint, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), 20, Brushes.White)
            {
                MaxTextWidth = Math.Max(100, Bounds.Width - 80),
            };
            var box = new Rect((Bounds.Width - layout.Width) / 2 - 20, IsHintAtBottom ? Bounds.Height - layout.Height - 44 : 24, layout.Width + 40, layout.Height + 20);
            context.DrawRectangle(HintBackground, new Pen(Accent, 2), box, 12, 12);
            context.DrawText(layout, new Point(box.X + 20, box.Y + 10));
        }
    }
}
