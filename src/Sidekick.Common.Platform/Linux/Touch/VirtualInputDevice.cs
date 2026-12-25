using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// A virtual mouse or keyboard made with uinput. The desktop can't tell it from a plugged in device, so it needs no
/// permission prompt and works for every game window. Desktops with Steam's udev rules (like Bazzite and SteamOS) give the
/// user access to uinput, since Steam Input needs it too.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal sealed class VirtualInputDevice : IDisposable
{
    /// <summary>
    /// The range of the mouse axes. The desktop stretches it over all screens together.
    /// </summary>
    public const int AxisMaximum = 32767;

    private readonly Lock sync = new();

    private int fd;

    private VirtualInputDevice(int fd)
    {
        this.fd = fd;
    }

    /// <summary>
    /// Gets a value indicating whether the user may create devices.
    /// </summary>
    public static bool IsAllowed => X11.Libc.access(UInput.DevicePath, X11.Libc.W_OK) == 0;

    /// <summary>
    /// Creates a mouse that is placed at absolute positions, like the mouse of a virtual machine.
    /// </summary>
    public static VirtualInputDevice CreateMouse() => Create("Sidekick Touch mouse", 0x5301, fd =>
    {
        Check(UInput.ioctl(fd, UInput.SetEventBit, UInput.EventKey));
        foreach (var button in new[] { UInput.ButtonLeft, UInput.ButtonRight, UInput.ButtonMiddle })
        {
            Check(UInput.ioctl(fd, UInput.SetKeyBit, button));
        }

        Check(UInput.ioctl(fd, UInput.SetEventBit, UInput.EventAbsolute));
        foreach (var code in new[] { UInput.AbsoluteX, UInput.AbsoluteY })
        {
            Check(UInput.ioctl(fd, UInput.SetAbsoluteBit, code));
            var axis = new UInput.AbsoluteAxis
            {
                Code = code,
                Maximum = AxisMaximum,
            };
            Check(UInput.ioctl(fd, UInput.AbsoluteSetup, ref axis));
        }
    });

    /// <summary>
    /// Creates a keyboard. It has all the keys of a regular one, since udev only treats a device as a keyboard then.
    /// </summary>
    public static VirtualInputDevice CreateKeyboard() => Create("Sidekick Touch keyboard", 0x5302, fd =>
    {
        Check(UInput.ioctl(fd, UInput.SetEventBit, UInput.EventKey));
        for (var key = 1; key <= 111; key++)
        {
            Check(UInput.ioctl(fd, UInput.SetKeyBit, key));
        }
    });

    private static VirtualInputDevice Create(string name, ushort product, Action<int> configure)
    {
        var fd = UInput.open(UInput.DevicePath, UInput.OpenWriteOnly | UInput.OpenNonBlocking | UInput.OpenCloseOnExec);
        Check(fd);
        try
        {
            configure(fd);
            var description = new UInput.DeviceDescription
            {
                BusType = UInput.BusVirtual,
                Vendor = 0x534B,
                Product = product,
                Version = 1,
                Name = name,
            };
            Check(UInput.ioctl(fd, UInput.DeviceSetup, ref description));
            Check(UInput.ioctl(fd, UInput.DeviceCreate, 0));
            return new VirtualInputDevice(fd);
        }
        catch
        {
            _ = UInput.close(fd);
            throw;
        }
    }

    /// <summary>
    /// Places the mouse.
    /// </summary>
    public void Move(int x, int y) => Send(
        (UInput.EventAbsolute, UInput.AbsoluteX, x),
        (UInput.EventAbsolute, UInput.AbsoluteY, y));

    /// <summary>
    /// Presses or releases one key.
    /// </summary>
    public void Key(ushort key, bool isDown) => Send((UInput.EventKey, key, isDown ? 1 : 0));

    private void Send(params (ushort Type, ushort Code, int Value)[] values)
    {
        var events = values
            .Append((Type: UInput.EventSync, Code: UInput.SyncReport, Value: 0))
            .Select(value => new UInput.InputEvent
            {
                Type = value.Type,
                Code = value.Code,
                Value = value.Value,
            })
            .ToArray();
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(fd < 0, this);
            Check(UInput.write(fd, events, events.Length * Marshal.SizeOf<UInput.InputEvent>()));
        }
    }

    private static void Check(nint result)
    {
        if (result < 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (sync)
        {
            if (fd < 0)
            {
                return;
            }

            _ = UInput.ioctl(fd, UInput.DeviceDestroy, 0);
            _ = UInput.close(fd);
            fd = -1;
        }
    }
}
