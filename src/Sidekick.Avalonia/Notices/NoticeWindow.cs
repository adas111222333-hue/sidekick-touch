using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using Sidekick.Avalonia.Touch;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Notices;

/// <summary>
/// The window of a message above the game. The mouse goes through it. Only a finger can tap it, for who has no keys.
/// </summary>
public class NoticeWindow : FloatingWindow
{
    /// <summary>
    /// Creates the window.
    /// </summary>
    /// <param name="platform">The platform.</param>
    public NoticeWindow(ITouchPlatform platform)
        : base(platform)
    {
        Content = Face;
        Background = Brushes.Transparent;
    }

    /// <summary>
    /// Gets what is drawn.
    /// </summary>
    public NoticeFace Face { get; } = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

    /// <summary>
    /// Raised when a finger tapped it, with whether it was on the button that goes to what it is about.
    /// </summary>
    public event Action<bool>? CardTapped;

    /// <summary>
    /// Gets the size it needs, in device independent units.
    /// </summary>
    public Size GetSize()
    {
        Face.InvalidateMeasure();
        Face.Measure(Size.Infinity);
        return Face.DesiredSize;
    }

    /// <inheritdoc/>
    protected override void OnFingerUp(int id, Point position) => CardTapped?.Invoke(Face.IsOnGo(position));
}
