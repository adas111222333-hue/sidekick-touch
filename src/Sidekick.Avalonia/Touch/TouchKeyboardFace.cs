using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Draws the on-screen keyboard and knows which key is where.
/// </summary>
public class TouchKeyboardFace : Control
{
    /// <summary>
    /// The height of the bar at the top that moves the keyboard, in device independent units.
    /// </summary>
    public const double BarHeight = 34;

    private const double Gap = 6;

    private static readonly IBrush Background = new SolidColorBrush(Color.FromArgb(245, 20, 18, 17));
    private static readonly IBrush Border = SolidColorBrush.Parse("#57534E");
    private static readonly IBrush CharacterBrush = SolidColorBrush.Parse("#44403C");
    private static readonly IBrush ActionBrush = SolidColorBrush.Parse("#292524");
    private static readonly IBrush AccentBrush = SolidColorBrush.Parse("#6D28D9");
    private static readonly IBrush PressedBrush = SolidColorBrush.Parse("#A78BFA");
    private static readonly IBrush HintBrush = SolidColorBrush.Parse("#A8A29E");
    private static readonly IBrush GripBrush = SolidColorBrush.Parse("#78716C");

    private readonly HashSet<TouchKey> pressed = [];

    /// <summary>
    /// Gets or sets the rows of keys.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<TouchKey>> Rows { get; set; } = TouchKeyboardLayout.Letters;

    /// <summary>
    /// Gets or sets a value indicating whether the next key is typed with Shift.
    /// </summary>
    public bool IsShiftOn { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Shift stays on.
    /// </summary>
    public bool IsShiftLocked { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the next key is pressed with Ctrl.
    /// </summary>
    public bool IsControlOn { get; set; }

    /// <summary>
    /// Shows a key as pressed or released.
    /// </summary>
    public void SetPressed(TouchKey key, bool isPressed)
    {
        if (isPressed ? pressed.Add(key) : pressed.Remove(key))
        {
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Returns the key at a place. The gaps belong to the nearest key, so no tap gets lost.
    /// </summary>
    public TouchKey? GetKeyAt(Point point) => GetKeys()
        .Where(key => key.Area.Inflate(Gap / 2 + 0.5).Contains(point))
        .Select(key => key.Key)
        .FirstOrDefault();

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        context.DrawRectangle(Background, new Pen(Border), bounds.Deflate(0.5), 14, 14);

        // The grip, to show that the bar can be dragged.
        context.DrawRectangle(GripBrush, null, new Rect(bounds.Center.X - 32, BarHeight / 2 - 2, 64, 5), 3, 3);

        foreach (var (key, area) in GetKeys())
        {
            var isOn = key.Kind switch
            {
                TouchKeyKind.Shift => IsShiftOn,
                TouchKeyKind.Control => IsControlOn,
                _ => false,
            };
            var brush = pressed.Contains(key) ? PressedBrush
                : isOn || key.IsAccent ? AccentBrush
                : key.Kind == TouchKeyKind.Character ? CharacterBrush
                : ActionBrush;
            context.DrawRectangle(brush, key.Kind == TouchKeyKind.Shift && IsShiftLocked ? new Pen(Brushes.White, 2) : null, area, 8, 8);

            var label = IsShiftOn && key.ShiftLabel != null ? key.ShiftLabel : key.Label;
            var text = Write(label, label.Length > 1 ? 17 : 23, Brushes.White);
            context.DrawText(text, new Point(area.Center.X - text.Width / 2, area.Center.Y - text.Height / 2));

            // The other character of the key, except for letters, where it is obvious.
            if (key.ShiftLabel is { } other && !char.IsLetter(other[0]))
            {
                var hint = Write(IsShiftOn ? key.Label : other, 12, HintBrush);
                context.DrawText(hint, new Point(area.Right - hint.Width - 6, area.Y + 2));
            }
        }
    }

    private static FormattedText Write(string text, double size, IBrush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Medium), size, brush);

    private IEnumerable<(TouchKey Key, Rect Area)> GetKeys()
    {
        var width = Bounds.Width - Gap * 2;
        var height = (Bounds.Height - BarHeight - Gap) / Rows.Count;
        for (var row = 0; row < Rows.Count; row++)
        {
            var unit = width / Rows[row].Sum(key => key.Width);
            var x = Gap;
            foreach (var key in Rows[row])
            {
                yield return (key, new Rect(x, BarHeight + row * height, key.Width * unit, height).Deflate(Gap / 2));
                x += key.Width * unit;
            }
        }
    }
}
