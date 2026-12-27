using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sidekick.Common.Platform.Linux.WebKit;

/// <summary>
/// Tells when the process that runs the page of a web view ended. The app itself goes on then, only with an empty window.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public static class WebKitGtkCrashes
{
    private const string LibGLib = "libglib-2.0.so.0";
    private const string LibGObject = "libgobject-2.0.so.0";

    /// <summary>
    /// The app ended it, because the page didn't answer any more.
    /// </summary>
    private const int EndedByApp = 2;

    private delegate int SourceFunc(nint data);

    private delegate void TerminatedCallback(nint webView, int reason, nint data);

    // Kept in static fields, so the garbage collector never frees a callback that GLib still holds.
    private static readonly SourceFunc ConnectCallback = Connect;
    private static readonly TerminatedCallback EndedCallback = OnEnded;

    private static readonly Dictionary<nint, Action<string>> Watched = [];

    /// <summary>
    /// Watches a web view.
    /// </summary>
    /// <param name="webView">The WebKitWebView.</param>
    /// <param name="onCrashed">Called with the reason, on the thread of GLib.</param>
    public static void Watch(nint webView, Action<string> onCrashed)
    {
        lock (Watched)
        {
            var isNew = !Watched.ContainsKey(webView);
            Watched[webView] = onCrashed;
            if (!isNew)
            {
                return;
            }
        }

        g_main_context_invoke(0, Marshal.GetFunctionPointerForDelegate(ConnectCallback), webView);
    }

    /// <summary>
    /// Forgets a web view that is closed. Its address can be used again by another one.
    /// </summary>
    /// <param name="webView">The WebKitWebView.</param>
    public static void Forget(nint webView)
    {
        lock (Watched)
        {
            Watched.Remove(webView);
        }
    }

    private static int Connect(nint webView)
    {
        bool isWatched;
        lock (Watched)
        {
            isWatched = Watched.ContainsKey(webView);
        }

        if (isWatched)
        {
            _ = g_signal_connect_data(webView, "web-process-terminated", Marshal.GetFunctionPointerForDelegate(EndedCallback), 0, 0, 0);
        }

        // Runs once.
        return 0;
    }

    private static void OnEnded(nint webView, int reason, nint data)
    {
        if (reason == EndedByApp)
        {
            return;
        }

        Action<string>? onCrashed;
        lock (Watched)
        {
            onCrashed = Watched.GetValueOrDefault(webView);
        }

        try
        {
            onCrashed?.Invoke(reason == 1 ? "it used too much memory" : "it crashed");
        }
        catch (Exception)
        {
            // An exception must not get into GLib.
        }
    }

    [DllImport(LibGLib)]
    private static extern void g_main_context_invoke(nint context, nint function, nint data);

    [DllImport(LibGObject)]
    private static extern ulong g_signal_connect_data(nint instance, [MarshalAs(UnmanagedType.LPUTF8Str)] string signal, nint handler, nint data, nint destroyData, int flags);
}
