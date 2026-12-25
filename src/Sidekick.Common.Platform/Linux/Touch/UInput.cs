using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// The parts of linux/uinput.h and linux/input-event-codes.h needed to create a virtual mouse and keyboard. The layouts
/// are those of 64-bit Linux, the only one Sidekick runs on.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class UInput
{
    public const string DevicePath = "/dev/uinput";

    private const string LibraryName = "libc";

    public const int OpenWriteOnly = 0x1;
    public const int OpenNonBlocking = 0x800;
    public const int OpenCloseOnExec = 0x80000;

    public const ushort EventSync = 0x00;
    public const ushort EventKey = 0x01;
    public const ushort EventAbsolute = 0x03;

    public const ushort SyncReport = 0;
    public const ushort AbsoluteX = 0x00;
    public const ushort AbsoluteY = 0x01;
    public const ushort ButtonLeft = 0x110;
    public const ushort ButtonRight = 0x111;
    public const ushort ButtonMiddle = 0x112;

    public const ushort KeyLeftCtrl = 29;
    public const ushort KeyLeftAlt = 56;
    public const ushort KeyC = 46;

    public const ushort BusVirtual = 0x06;

    // _IO/_IOW values of linux/uinput.h.
    public const uint DeviceCreate = 0x5501;
    public const uint DeviceDestroy = 0x5502;
    public const uint DeviceSetup = 0x405C5503;
    public const uint AbsoluteSetup = 0x401C5504;
    public const uint SetEventBit = 0x40045564;
    public const uint SetKeyBit = 0x40045565;
    public const uint SetAbsoluteBit = 0x40045567;

    [DllImport(LibraryName, SetLastError = true)]
    public static extern int open(string path, int flags);

    [DllImport(LibraryName, SetLastError = true)]
    public static extern int close(int fd);

    [DllImport(LibraryName, SetLastError = true)]
    public static extern int ioctl(int fd, nuint request, nint value);

    [DllImport(LibraryName, SetLastError = true)]
    public static extern int ioctl(int fd, nuint request, ref DeviceDescription description);

    [DllImport(LibraryName, SetLastError = true)]
    public static extern int ioctl(int fd, nuint request, ref AbsoluteAxis axis);

    [DllImport(LibraryName, SetLastError = true)]
    public static extern nint write(int fd, [In] InputEvent[] events, nint count);

    /// <summary>
    /// struct uinput_setup.
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DeviceDescription
    {
        public ushort BusType;
        public ushort Vendor;
        public ushort Product;
        public ushort Version;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string Name;

        public uint ForceFeedbackEffects;
    }

    /// <summary>
    /// struct uinput_abs_setup. The two bytes after the code are padding.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AbsoluteAxis
    {
        public ushort Code;
        public ushort Padding;
        public int Value;
        public int Minimum;
        public int Maximum;
        public int Fuzz;
        public int Flat;
        public int Resolution;
    }

    /// <summary>
    /// struct input_event. The kernel fills in the time.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct InputEvent
    {
        public long Seconds;
        public long Microseconds;
        public ushort Type;
        public ushort Code;
        public int Value;
    }
}
