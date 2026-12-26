using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using Sidekick.Avalonia.Touch;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Builds;

/// <summary>
/// The panel with the next steps that floats above the game. Its top moves it.
/// </summary>
public class BuildHudWindow : FloatingWindow
{
    private const double DragDistance = 12;

    private (int Id, Point Start, bool IsDragging)? finger;

    public BuildHudWindow(ITouchPlatform platform)
        : base(platform)
    {
        Content = Face;
        Background = Brushes.Transparent;
    }

    /// <summary>
    /// Gets what the panel shows.
    /// </summary>
    public BuildHudFace Face { get; } = new() { HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left, VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top };

    /// <summary>
    /// Gets a value indicating whether a finger is on the panel, so it should stay where it is.
    /// </summary>
    public bool IsTouched => finger != null;

    /// <summary>
    /// Raised while the panel is dragged, with how far it moved from its place, in screen pixels.
    /// </summary>
    public event Action<PixelPoint>? Dragging;

    /// <summary>
    /// Raised when the panel is let go after a drag, with how far it moved. Null when the drag was interrupted.
    /// </summary>
    public event Action<PixelPoint?>? Dropped;

    /// <summary>
    /// Gets the size the panel needs, in device independent units.
    /// </summary>
    public Size GetSize()
    {
        Face.Measure(Size.Infinity);
        return Face.DesiredSize;
    }

    /// <inheritdoc/>
    protected override void OnFingerDown(int id, Point position) => finger ??= (id, position, false);

    /// <inheritdoc/>
    protected override void OnFingerMoved(int id, Point position)
    {
        if (finger is not { } current || current.Id != id)
        {
            return;
        }

        if (!current.IsDragging && Point.Distance(position, current.Start) < DragDistance)
        {
            return;
        }

        finger = current with { IsDragging = true };
        Dragging?.Invoke(ToPixels(position - current.Start));
    }

    /// <inheritdoc/>
    protected override void OnFingerUp(int id, Point position)
    {
        if (finger is not { } current || current.Id != id)
        {
            return;
        }

        finger = null;
        if (current.IsDragging)
        {
            Dropped?.Invoke(ToPixels(position - current.Start));
            return;
        }

        FindAction(position)?.Invoke();
    }

    /// <inheritdoc/>
    protected override void OnFingerLost(int id)
    {
        if (finger is not { } current || current.Id != id)
        {
            return;
        }

        finger = null;
        if (current.IsDragging)
        {
            Dropped?.Invoke(null);
        }
    }

    /// <summary>
    /// Finds what is under the finger. The innermost part that does something wins, like the tick on a step.
    /// </summary>
    private Action? FindAction(Point position) => this.GetVisualsAt(position)
        .SelectMany(visual => visual.GetSelfAndVisualAncestors())
        .OfType<Control>()
        .Select(control => control.Tag)
        .OfType<Action>()
        .FirstOrDefault();

    private PixelPoint ToPixels(Point vector) => new((int)Math.Round(vector.X * DesktopScaling), (int)Math.Round(vector.Y * DesktopScaling));
}
