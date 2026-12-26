using System.Runtime.InteropServices;
using Sidekick.Common.Platform.Linux.Touch;
using Sidekick.Common.Platform.Linux.Wayland;
using Xunit;

namespace Sidekick.Common.Platform.Tests;

public class TouchTests
{
    private static readonly TouchArea Screen = new(0, 0, 1000, 800);

    [Fact]
    public void Around_CoversEverythingButTheHole()
    {
        var hole = new TouchArea(200, 100, 500, 600);

        var parts = Screen.Around(hole);

        Assert.Equal(4, parts.Count);
        foreach (var (x, y) in new[] { (0, 0), (999, 799), (450, 99), (450, 700), (199, 400), (700, 400) })
        {
            Assert.Single(parts, part => part.Contains(x, y));
        }

        foreach (var (x, y) in new[] { (200, 100), (699, 699), (450, 400) })
        {
            Assert.DoesNotContain(parts, part => part.Contains(x, y));
        }
    }

    [Theory]
    [InlineData(0, 0, 1000, 800, 0)]
    [InlineData(-50, -50, 300, 300, 2)]
    [InlineData(-50, -50, 2000, 2000, 0)]
    [InlineData(0, 700, 1000, 300, 1)]
    public void Around_LeavesOutPartsOffScreen(int x, int y, int width, int height, int expected)
    {
        var parts = Screen.Around(new TouchArea(x, y, width, height));

        Assert.Equal(expected, parts.Count);
        Assert.All(parts, part => Assert.False(part.IsEmpty));
    }

    [Theory]
    [InlineData(0, 0, 2560, 6)]
    [InlineData(2559, 0, 2560, 32761)]
    [InlineData(1280, 0, 2560, 16390)]
    [InlineData(1920, 1920, 2560, 6)]
    [InlineData(-500, 0, 2560, 0)]
    [InlineData(5000, 0, 2560, 32767)]
    [InlineData(100, 0, 0, 0)]
    public void ToAxis_StretchesTheDesktopOverTheAxis(int pixel, int start, int length, int expected)
    {
#pragma warning disable CA1416 // Only calculates, so it runs everywhere.
        Assert.Equal(expected, LinuxTouchPlatform.ToAxis(pixel, start, length));
#pragma warning restore CA1416
    }

    /// <summary>
    /// The kernel rejects anything that differs from linux/uinput.h and linux/input.h.
    /// </summary>
    [Fact]
    public void Structures_HaveTheSizesOfTheKernel()
    {
#pragma warning disable CA1416 // Only the layout matters.
        Assert.Equal(92, Marshal.SizeOf<UInput.DeviceDescription>());
        Assert.Equal(28, Marshal.SizeOf<UInput.AbsoluteAxis>());
        Assert.Equal(24, Marshal.SizeOf<UInput.InputEvent>());
#pragma warning restore CA1416
    }

    [Theory]
    [InlineData(2560, 1600, 1280, 800)]
    [InlineData(2560, 1600, 1707, 1067)]
    [InlineData(1920, 1200, 1920, 1200)]
    public void WaylandTouchMap_CoversEveryPixelAndFindsItAgain(int pixelWidth, int pixelHeight, int unitWidth, int unitHeight)
    {
        var map = new WaylandTouchMap(new TouchArea(0, 0, pixelWidth, pixelHeight), new TouchArea(0, 0, unitWidth, unitHeight));
        var button = new TouchArea(1459, 45, 129, 127);

        var units = map.ToUnits(button);

        var topLeft = map.ToPixels(units.X, units.Y);
        var bottomRight = map.ToPixels(units.Right, units.Bottom);
        var step = (double)pixelWidth / unitWidth;
        Assert.InRange(topLeft.X, button.X - step, button.X + 0.01);
        Assert.InRange(topLeft.Y, button.Y - step, button.Y + 0.01);
        Assert.InRange(bottomRight.X, button.Right - 0.01, button.Right + step);
        Assert.InRange(bottomRight.Y, button.Bottom - 0.01, button.Bottom + step);
    }

    [Fact]
    public void WaylandTouchMap_JoinsScreensNextToEachOther()
    {
        var all = WaylandTouchMap.Join([new TouchArea(0, 0, 1280, 800), new TouchArea(1280, -200, 1920, 1080)]);

        Assert.Equal(new TouchArea(0, -200, 3200, 1080), all);
        Assert.False(new WaylandTouchMap(all, WaylandTouchMap.Join([])).IsUsable);
    }

    [Fact]
    public void WaylandReader_ReadsValuesInOrder()
    {
        byte[] data = [7, 0, 0, 0, 5, 0, 0, 0, (byte)'s', (byte)'e', (byte)'a', (byte)'t', 0, 0, 0, 0, 0x80, 1, 0, 0];
        var reader = new WaylandReader(data);

        Assert.Equal(7u, reader.ReadUInt());
        Assert.Equal("seat", reader.ReadString());
        Assert.Equal(1.5, reader.ReadFixed());
    }
}
