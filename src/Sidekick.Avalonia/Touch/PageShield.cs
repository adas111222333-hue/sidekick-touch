using System.Globalization;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Common.Platform;
using Sidekick.Common.Platform.Linux.WebKit;

namespace Sidekick.Avalonia.Touch;

/// <summary>
/// Keeps touches on a page above the game away from the game. They are caught before X11 sees them, like those on the touch button, and
/// handed to the page inside the app.
/// </summary>
/// <param name="platform">Talks to the desktop.</param>
[SupportedOSPlatform("linux")]
public sealed class PageShield(ITouchPlatform platform)
{
    private const double PixelsPerStep = 100;

    private (nint Handle, string? Descriptor)? shielded;

    private NativeWebView? page;

    private TouchArea area;

    private bool isListening;

    /// <summary>
    /// Raised when a finger lands on the page.
    /// </summary>
    public event Action? Pressed;

    /// <summary>
    /// Gets a value indicating whether a page is shielded.
    /// </summary>
    public bool IsCovering => shielded != null;

    /// <summary>
    /// Shields a page, or moves the shield to where the page is now.
    /// </summary>
    /// <param name="window">The window of the page.</param>
    /// <param name="webView">The page.</param>
    public void Cover(Window window, NativeWebView webView)
    {
        // The choices of a list are in a window of their own, which has to get its touches from X11.
        WebKitGtkInput.CheckPopup();
        if (!platform.CanCatchTouches || WebKitGtkInput.HasPopup || window.TryGetPlatformHandle() is not { } handle
            || webView.TryGetPlatformHandle() is not IGtkWebViewPlatformHandle || webView.Bounds.Width < 1)
        {
            Uncover();
            return;
        }

        if (!isListening)
        {
            isListening = true;
            TouchRouter.PageTouched += OnTouched;
            platform.Scrolled += (x, y, steps) => Dispatcher.UIThread.Post(() => _ = ScrollAsync(x, y, steps));
        }

        if (shielded is { } old && old.Handle != handle.Handle)
        {
            Uncover();
        }

        var topLeft = webView.PointToScreen(default);
        var bottomRight = webView.PointToScreen(new Point(webView.Bounds.Width, webView.Bounds.Height));
        page = webView;
        area = new TouchArea(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        shielded = (handle.Handle, handle.HandleDescriptor);
        platform.CatchPageTouches(handle.Handle, handle.HandleDescriptor, area, FloatingWindow.GetAllScreens(window));
    }

    /// <summary>
    /// Takes the shield away.
    /// </summary>
    public void Uncover()
    {
        if (shielded is not { } window)
        {
            return;
        }

        shielded = null;
        platform.CatchPageTouches(window.Handle, window.Descriptor, null, default);
    }

    /// <summary>
    /// The page a finger landed on gets the rest of the touch.
    /// </summary>
    private bool OnTouched(TouchContact contact)
    {
        if (page is not { } touched)
        {
            return false;
        }

        if (contact.Phase == TouchPhase.Down)
        {
            if (shielded == null || !area.Contains((int)contact.X, (int)contact.Y))
            {
                return false;
            }

            Pressed?.Invoke();
        }

        WebKitGtkInput.Touch(() => GetWebView(touched), contact);
        return true;
    }

    /// <summary>
    /// Web views ignore a wheel that doesn't come from X11, so the page does it itself. It can use the wheel for something else, like zooming.
    /// </summary>
    private async Task ScrollAsync(double x, double y, double steps)
    {
        if (page is not { } scrolled || shielded == null || !area.Contains((int)x, (int)y))
        {
            return;
        }

        var (left, top, distance) = ((x - area.X) / area.Width, (y - area.Y) / area.Height, steps * PixelsPerStep);
        try
        {
            await scrolled.InvokeScript(string.Create(CultureInfo.InvariantCulture, $$"""
                (() => {
                    const x = {{left:0.####}} * innerWidth, y = {{top:0.####}} * innerHeight, deltaY = {{distance:0.##}};
                    let element = document.elementFromPoint(x, y);
                    if (!element?.dispatchEvent(new WheelEvent("wheel", { clientX: x, clientY: y, deltaY, bubbles: true, cancelable: true }))) return;
                    for (; element; element = element.parentElement) {
                        const before = element.scrollTop;
                        element.scrollTop += deltaY;
                        if (element.scrollTop !== before) return;
                    }
                })()
                """));
        }
        catch (Exception)
        {
            // The page is just loading or closing.
        }
    }

    private static nint GetWebView(NativeWebView webView) => webView.TryGetPlatformHandle() is IGtkWebViewPlatformHandle handle ? handle.WebKitWebView : 0;
}
