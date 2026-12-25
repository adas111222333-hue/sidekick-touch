using Avalonia.Input;
using Sidekick.Common.Platform;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Invisible windows around the prices, so a tap next to them closes them without also clicking in the game.
/// </summary>
public class TouchCurtain(ITouchPlatform platform)
{
    private readonly List<CurtainWindow> windows = [];

    /// <summary>
    /// Raised when the player taps next to the prices.
    /// </summary>
    public event Action? Tapped;

    /// <summary>
    /// Covers the screen around the prices.
    /// </summary>
    /// <returns>True when a window was newly shown, so the touch button has to be raised above it.</returns>
    public bool Show(TouchArea screen, TouchArea hole)
    {
        var parts = screen.Around(hole);
        while (windows.Count < parts.Count)
        {
            var window = new CurtainWindow(platform);
            window.Touched += () => Tapped?.Invoke();
            windows.Add(window);
        }

        var isNew = false;
        for (var i = 0; i < windows.Count; i++)
        {
            if (i < parts.Count)
            {
                isNew |= !windows[i].IsVisible;
                windows[i].ShowAt(parts[i]);
            }
            else if (windows[i].IsVisible)
            {
                windows[i].Hide();
            }
        }

        return isNew;
    }

    /// <summary>
    /// Uncovers the screen.
    /// </summary>
    public void Hide()
    {
        foreach (var window in windows.Where(window => window.IsVisible))
        {
            window.Hide();
        }
    }

    private sealed class CurtainWindow(ITouchPlatform platform) : FloatingWindow(platform)
    {
        public event Action? Touched;

        // On release, since closing on the press would hand the rest of the touch to the game.
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            Touched?.Invoke();
        }
    }
}
