using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sidekick.Common.Platform.Linux.X11;

/// <summary>
/// P/Invoke wrappers for libX11 functions used to follow the active window, read window properties, the held modifiers
/// and the keyboard layout, and mark the overlay window. Window, Atom and KeySym are C longs in Xlib, so they are nint
/// here (Sidekick only runs on 64-bit Linux).
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class Xlib
{
    private const string LibX11 = "libX11.so.6";

    public const int PropertyNotify = 28;

    public const long PropertyChangeMask = 1L << 22;

    public const uint ShiftMask = HeldModifierKeys.ShiftMask;
    public const uint ControlMask = HeldModifierKeys.ControlMask;
    public const uint Mod1Mask = HeldModifierKeys.Mod1Mask;
    public const uint Mod4Mask = HeldModifierKeys.Mod4Mask;

    public const int PropModeReplace = 0;

    /// <summary>
    /// The predefined ATOM type (XA_ATOM).
    /// </summary>
    public const nint XaAtom = 4;

    /// <summary>
    /// The size of the XEvent union on 64-bit systems.
    /// </summary>
    public const int EventSize = 192;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int ErrorHandler(nint display, nint errorEvent);

    [DllImport(LibX11)]
    public static extern nint XOpenDisplay(nint displayName);

    [DllImport(LibX11)]
    public static extern int XCloseDisplay(nint display);

    [DllImport(LibX11)]
    public static extern nint XDefaultRootWindow(nint display);

    [DllImport(LibX11)]
    public static extern int XDefaultScreen(nint display);

    [DllImport(LibX11)]
    public static extern int XIconifyWindow(nint display, nint window, int screen);

    [DllImport(LibX11)]
    public static extern int XConnectionNumber(nint display);

    [DllImport(LibX11)]
    public static extern nint XInternAtom(nint display, string atomName, bool onlyIfExists);

    [DllImport(LibX11)]
    public static extern int XSelectInput(nint display, nint window, nint eventMask);

    [DllImport(LibX11)]
    public static extern int XGetWindowProperty(nint display, nint window, nint property, nint longOffset, nint longLength, bool delete, nint reqType, out nint actualType, out int actualFormat, out nint itemCount, out nint bytesAfter, out nint data);

    [DllImport(LibX11)]
    public static extern int XGetClassHint(nint display, nint window, out XClassHint classHint);

    [DllImport(LibX11)]
    public static extern int XFree(nint data);

    /// <summary>
    /// The predefined WM_TRANSIENT_FOR atom.
    /// </summary>
    public const nint WmTransientForAtom = 68;

    [DllImport(LibX11)]
    public static extern int XSetTransientForHint(nint display, nint window, nint propWindow);

    [DllImport(LibX11)]
    public static extern int XDeleteProperty(nint display, nint window, nint property);

    [DllImport(LibX11)]
    public static extern int XChangeProperty(nint display, nint window, nint property, nint type, int format, int mode, nint[] data, int elementCount);

    /// <summary>
    /// The mask of the override_redirect field, for <see cref="XChangeWindowAttributes"/>.
    /// </summary>
    public const nuint CWOverrideRedirect = 1 << 9;

    [DllImport(LibX11)]
    public static extern int XChangeWindowAttributes(nint display, nint window, nuint valueMask, ref XSetWindowAttributes attributes);

    /// <summary>
    /// Gives the focus back to the parent window when the focused window goes away, for <see cref="XSetInputFocus"/>.
    /// </summary>
    public const int RevertToParent = 2;

    /// <summary>
    /// The type of <see cref="XClientMessageEvent"/>.
    /// </summary>
    public const int ClientMessage = 33;

    /// <summary>
    /// Sends an event of the root window to the window manager.
    /// </summary>
    public const nint SubstructureMask = (1 << 19) | (1 << 20);

    [DllImport(LibX11)]
    public static extern int XSendEvent(nint display, nint window, bool propagate, nint eventMask, ref XClientMessageEvent message);

    /// <summary>
    /// A request to the window manager. As big as the largest X11 event, since Xlib copies that much.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 192)]
    public struct XClientMessageEvent
    {
        public int Type;
        public nuint Serial;
        public int SendEvent;
        public nint Display;
        public nint Window;
        public nint MessageType;
        public int Format;
        public nint Data0;
        public nint Data1;
        public nint Data2;
    }

    /// <summary>
    /// The part of a window that gets the mouse and touches, for <see cref="XShapeCombineRectangles"/>.
    /// </summary>
    public const int ShapeInput = 2;

    /// <summary>
    /// Replaces the shape a window had.
    /// </summary>
    public const int ShapeSet = 0;

    [DllImport("libXext.so.6")]
    public static extern void XShapeCombineRectangles(nint display, nint window, int kind, int x, int y, nint rectangles, int count, int operation, int ordering);

    [DllImport("libXext.so.6")]
    public static extern void XShapeCombineMask(nint display, nint window, int kind, int x, int y, nint mask, int operation);

    [DllImport(LibX11)]
    public static extern int XGetInputFocus(nint display, out nint focus, out int revertTo);

    [DllImport(LibX11)]
    public static extern int XSetInputFocus(nint display, nint window, int revertTo, nint time);

    [DllImport(LibX11)]
    public static extern int XQueryTree(nint display, nint window, out nint root, out nint parent, out nint children, out uint childCount);

    [DllImport(LibX11)]
    public static extern int XRaiseWindow(nint display, nint window);

    [DllImport(LibX11)]
    public static extern bool XQueryPointer(nint display, nint window, out nint rootReturn, out nint childReturn, out int rootX, out int rootY, out int windowX, out int windowY, out uint mask);

    [DllImport(LibX11)]
    public static extern nint XkbKeycodeToKeysym(nint display, uint keycode, int group, int level);

    [DllImport(LibX11)]
    public static extern int XPending(nint display);

    [DllImport(LibX11)]
    public static extern int XNextEvent(nint display, nint eventReturn);

    [DllImport(LibX11)]
    public static extern int XSync(nint display, bool discard);

    [DllImport(LibX11)]
    public static extern nint XSetErrorHandler(ErrorHandler? handler);

    [StructLayout(LayoutKind.Sequential)]
    public struct XClassHint
    {
        public nint ResName;
        public nint ResClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XSetWindowAttributes
    {
        public nint BackgroundPixmap;
        public nuint BackgroundPixel;
        public nint BorderPixmap;
        public nuint BorderPixel;
        public int BitGravity;
        public int WinGravity;
        public int BackingStore;
        public nuint BackingPlanes;
        public nuint BackingPixel;
        public int SaveUnder;
        public nint EventMask;
        public nint DoNotPropagateMask;
        public int OverrideRedirect;
        public nint Colormap;
        public nint Cursor;
    }

    /// <summary>
    /// Offsets of the XEvent fields read by Sidekick, on 64-bit systems.
    /// </summary>
    public static class EventOffsets
    {
        public const int Type = 0;
        public const int PropertyAtom = 40;
    }
}
