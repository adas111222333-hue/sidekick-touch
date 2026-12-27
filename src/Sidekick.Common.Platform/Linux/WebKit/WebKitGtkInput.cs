using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sidekick.Common.Platform.Linux.WebKit;

/// <summary>
/// Hands touches to a WebKitGTK web view from inside the app. X11 shows every touch on a window to the game as well, so the touches are
/// caught before X11 sees them, and the page gets them from here.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public static class WebKitGtkInput
{
    private const string LibGtk = "libgtk-3.so.0";
    private const string LibGdk = "libgdk-3.so.0";
    private const string LibGLib = "libglib-2.0.so.0";
    private const string LibGObject = "libgobject-2.0.so.0";

    private const int TouchBegin = 37;
    private const int TouchUpdate = 38;
    private const int TouchEnd = 39;
    private const int TouchCancel = 40;

    private const int TouchDevices = 2;
    private const int PopupWindow = 1;

    private delegate int SourceFunc(nint data);

    // Kept in a static field, so the garbage collector never frees a callback that GLib still holds.
    private static readonly SourceFunc RunCallback = Run;

    /// <summary>
    /// The first finger. GTK turns only that one into clicks. Only used on the GLib thread.
    /// </summary>
    private static int? firstFinger;

    private static volatile bool hasPopup;

    /// <summary>
    /// Gets a value indicating whether a list of choices of a page was open at the last check. It is a window of its own.
    /// </summary>
    public static bool HasPopup => hasPopup;

    /// <summary>
    /// Hands a touch to a web view.
    /// </summary>
    /// <param name="getWebView">Gets the WebKitWebView, or 0 once it is destroyed. Called on the GLib thread.</param>
    /// <param name="contact">The touch, in screen pixels.</param>
    public static void Touch(Func<nint> getWebView, TouchContact contact) => Invoke(() =>
    {
        if (contact.Phase == TouchPhase.Down)
        {
            firstFinger ??= contact.Id;
        }

        var isFirst = firstFinger == contact.Id;
        if (isFirst && contact.Phase is TouchPhase.Up or TouchPhase.Cancel)
        {
            firstFinger = null;
        }

        var type = contact.Phase switch
        {
            TouchPhase.Down => TouchBegin,
            TouchPhase.Move => TouchUpdate,
            TouchPhase.Up => TouchEnd,
            _ => TouchCancel,
        };
        Send(getWebView(), type, contact.X, contact.Y, (data, device, x, y) =>
        {
            // GdkEventTouch. The id only has to be the same for a whole touch, and not zero.
            Marshal.WriteIntPtr(data, 56, contact.Id + 2);
            Marshal.WriteInt32(data, 64, isFirst ? 1 : 0);
            Marshal.WriteIntPtr(data, 72, device);
            WriteDouble(data, 80, x);
            WriteDouble(data, 88, y);
        });
    });

    /// <summary>
    /// Ends the process that runs the page of a web view. It works when that process hangs. The next page gets a new one.
    /// </summary>
    /// <param name="webView">The WebKitWebView.</param>
    /// <param name="onEnded">Called on the GLib thread afterwards.</param>
    public static void EndPage(nint webView, Action onEnded) => Invoke(() =>
    {
        webkit_web_view_terminate_web_process(webView);
        onEnded();
    });

    /// <summary>
    /// Looks whether a list of choices is open, for <see cref="HasPopup"/>.
    /// </summary>
    public static void CheckPopup() => Invoke(() =>
    {
        var found = false;
        var list = gtk_window_list_toplevels();
        for (var node = list; node != 0; node = Marshal.ReadIntPtr(node, IntPtr.Size))
        {
            var window = Marshal.ReadIntPtr(node);
            found |= gtk_window_get_window_type(window) == PopupWindow && gtk_widget_get_mapped(window) != 0;
        }

        g_list_free(list);
        hasPopup = found;
    });

    private static void Send(nint webView, int type, double screenX, double screenY, Action<nint, nint, double, double> fill)
    {
        if (webView == 0 || gtk_widget_get_window(webView) is var window && window == 0)
        {
            return;
        }

        // GTK counts in units that can be bigger than a pixel.
        var scale = Math.Max(1, gdk_window_get_scale_factor(window));
        var (x, y) = (screenX / scale, screenY / scale);
        gdk_window_get_origin(window, out var left, out var top);

        var seat = gdk_display_get_default_seat(gdk_window_get_display(window));
        var pointer = gdk_seat_get_pointer(seat);
        var touchscreens = gdk_seat_get_slaves(seat, TouchDevices);
        var source = touchscreens == 0 ? pointer : Marshal.ReadIntPtr(touchscreens);
        g_list_free(touchscreens);

        var data = gdk_event_new(type);
        Marshal.WriteIntPtr(data, 8, g_object_ref(window));
        Marshal.WriteInt32(data, 20, (int)(uint)(Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000)));
        WriteDouble(data, 24, x - left);
        WriteDouble(data, 32, y - top);
        fill(data, pointer, x, y);
        gdk_event_set_device(data, pointer);
        gdk_event_set_source_device(data, source);
        gtk_main_do_event(data);
        gdk_event_free(data);
    }

    private static void WriteDouble(nint data, int offset, double value) => Marshal.WriteInt64(data, offset, BitConverter.DoubleToInt64Bits(value));

    /// <summary>
    /// GTK must be used on the thread that runs GLib's default main context.
    /// </summary>
    private static void Invoke(Action action) => g_main_context_invoke(0, Marshal.GetFunctionPointerForDelegate(RunCallback), GCHandle.ToIntPtr(GCHandle.Alloc(action)));

    private static int Run(nint data)
    {
        var handle = GCHandle.FromIntPtr(data);
        var action = (Action)handle.Target!;
        handle.Free();
        try
        {
            action();
        }
        catch (Exception e)
        {
            // An exception must not get into GLib. The window can close at any time, and then the touch doesn't matter.
            Debug.WriteLine(e);
        }

        // Runs once.
        return 0;
    }

    [DllImport(LibGLib)]
    private static extern void g_main_context_invoke(nint context, nint function, nint data);

    [DllImport(LibGLib)]
    private static extern void g_list_free(nint list);

    [DllImport(LibGObject)]
    private static extern nint g_object_ref(nint instance);

    [DllImport("libwebkit2gtk-4.1.so.0")]
    private static extern void webkit_web_view_terminate_web_process(nint webView);

    [DllImport(LibGtk)]
    private static extern nint gtk_widget_get_window(nint widget);

    [DllImport(LibGtk)]
    private static extern int gtk_widget_get_mapped(nint widget);

    [DllImport(LibGtk)]
    private static extern nint gtk_window_list_toplevels();

    [DllImport(LibGtk)]
    private static extern int gtk_window_get_window_type(nint window);

    [DllImport(LibGtk)]
    private static extern void gtk_main_do_event(nint data);

    [DllImport(LibGdk)]
    private static extern int gdk_window_get_scale_factor(nint window);

    [DllImport(LibGdk)]
    private static extern int gdk_window_get_origin(nint window, out int x, out int y);

    [DllImport(LibGdk)]
    private static extern nint gdk_window_get_display(nint window);

    [DllImport(LibGdk)]
    private static extern nint gdk_display_get_default_seat(nint display);

    [DllImport(LibGdk)]
    private static extern nint gdk_seat_get_pointer(nint seat);

    [DllImport(LibGdk)]
    private static extern nint gdk_seat_get_slaves(nint seat, int capabilities);

    [DllImport(LibGdk)]
    private static extern nint gdk_event_new(int type);

    [DllImport(LibGdk)]
    private static extern void gdk_event_free(nint data);

    [DllImport(LibGdk)]
    private static extern void gdk_event_set_device(nint data, nint device);

    [DllImport(LibGdk)]
    private static extern void gdk_event_set_source_device(nint data, nint device);
}
