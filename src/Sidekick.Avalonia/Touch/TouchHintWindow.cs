using Avalonia.Input;
using Avalonia.Threading;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// A short message at the edge of the screen that goes away by itself.
/// </summary>
public class TouchHintWindow : FloatingWindow
{
    private readonly TouchSheet sheet = new();

    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3.5) };

    public TouchHintWindow(ITouchPlatform platform)
        : base(platform)
    {
        Content = sheet;
        timer.Tick += (_, _) => Dismiss();
    }

    /// <summary>
    /// Shows a message.
    /// </summary>
    public void Show(TouchArea screen, double scaling, string hint, bool isAtBottom)
    {
        sheet.IsHintAtBottom = isAtBottom;
        sheet.Hint = hint;
        sheet.InvalidateVisual();

        var width = Math.Min(screen.Width, (int)(760 * scaling));
        var height = Math.Min(screen.Height, (int)(120 * scaling));
        ShowAt(new TouchArea(screen.X + (screen.Width - width) / 2, isAtBottom ? screen.Bottom - height : screen.Y, width, height));
        Raise();

        timer.Stop();
        timer.Start();
    }

    /// <summary>
    /// Hides the message.
    /// </summary>
    public void Dismiss()
    {
        timer.Stop();
        if (IsVisible)
        {
            Hide();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Dismiss();
    }
}
