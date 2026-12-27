using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using Sidekick.Common.Platform.Linux.WebKit;

namespace Sidekick.Avalonia.Controls;

public class SidekickWebView : NativeWebView
{
    private nint watched;

    /// <summary>
    /// Raised on the UI thread with the reason when the process of the page ended, which leaves an empty window.
    /// </summary>
    public event Action<string>? Crashed;

    public SidekickWebView()
    {
        // Force the native window container to occupy 0 space initially
        Width = 0;
        Height = 0;

        // The list is exhaustive, so setting it on Windows would leave no adapter there.
        if (OperatingSystem.IsLinux())
        {
            AdapterPreference = [WebViewAdapterType.WebKitGtk];
        }

        EnvironmentRequested += OnEnvironmentRequested;
        NavigationCompleted += OnNavigationCompleted;
    }

    private void OnEnvironmentRequested(object? sender, WebViewEnvironmentRequestedEventArgs args)
    {
#if DEBUG
        // Enable developer tools for all platforms
        args.EnableDevTools = true;
#endif

        if (args is WindowsWebView2EnvironmentRequestedEventArgs webView2Args)
        {
            webView2Args.IsInPrivateModeEnabled = true;
        }

        if (args is AppleWKWebViewEnvironmentRequestedEventArgs appleArgs)
        {
            appleArgs.NonPersistentDataStore = true;
        }

        if (args is GtkWebViewEnvironmentRequestedEventArgs gtkArgs)
        {
            gtkArgs.EphemeralDataManager = true;
        }
    }

    private void OnNavigationCompleted(object? sender, WebViewNavigationCompletedEventArgs e)
    {
        // The DOM is parsed and the initial background/CSS has rendered.
        // Reveal the control on the UI thread safely.
        Dispatcher.UIThread.Post(() =>
        {
            WatchForCrashes();

            Width = double.NaN;
            Height = double.NaN;

            // Trigger layout recalculation
            InvalidateMeasure();

            // Execute the native Linux resize sync hack
            var currentVisibility = IsVisible;
            IsVisible = false;
            IsVisible = currentVisibility;
        }, DispatcherPriority.Render);
    }

    private void WatchForCrashes()
    {
        if (!OperatingSystem.IsLinux() || TryGetPlatformHandle() is not IGtkWebViewPlatformHandle { WebKitWebView: not 0 } handle || handle.WebKitWebView == watched)
        {
            return;
        }

        watched = handle.WebKitWebView;
        WebKitGtkCrashes.Watch(watched, reason => Dispatcher.UIThread.Post(() => Crashed?.Invoke(reason)));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (OperatingSystem.IsLinux() && watched != 0)
        {
            WebKitGtkCrashes.Forget(watched);
            watched = 0;
        }

        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // Force a tiny layout tick on the next frame so Avalonia re-evaluates the bounds
        Dispatcher.Post(() =>
        {
            var currentVisibility = IsVisible;
            IsVisible = false;
            IsVisible = currentVisibility;

            // Explicitly force a measure pass
            InvalidateMeasure();
        }, DispatcherPriority.Background);
    }
}