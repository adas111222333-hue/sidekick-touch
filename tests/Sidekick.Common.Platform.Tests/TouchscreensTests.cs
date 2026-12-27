using Sidekick.Common.Platform.Linux.Touch;
using Xunit;

namespace Sidekick.Common.Platform.Tests;

public class TouchscreensTests
{
    private const string Touchpad = """
                                    I: Bus=0018 Vendor=04f3 Product=31ad Version=0100
                                    N: Name="ELAN0504:01 04F3:31AD Touchpad"
                                    H: Handlers=mouse1 event7
                                    B: PROP=5
                                    B: EV=1b
                                    B: ABS=2e0800000000003
                                    """;

    private const string Touchscreen = """
                                       I: Bus=0018 Vendor=2808 Product=0101 Version=0100
                                       N: Name="FTS3528:00 2808:1015"
                                       B: PROP=2
                                       B: ABS=260800000000003
                                       """;

    private const string Pen = """
                               N: Name="Wacom Pen Display"
                               B: PROP=2
                               B: ABS=1000d000003
                               """;

    private const string Keyboard = """
                                    N: Name="AT Translated Set 2 keyboard"
                                    B: PROP=0
                                    B: EV=120013
                                    """;

    [Theory]
    [InlineData(Touchscreen, true)]
    [InlineData(Touchpad, false)]
    [InlineData(Pen, false)]
    [InlineData(Keyboard, false)]
    [InlineData("", false)]
    public void KnowsTouchscreens(string device, bool isTouchscreen) => Assert.Equal(isTouchscreen, Touchscreens.HasTouchscreen(device));

    [Fact]
    public void FindsItBetweenOtherDevices() => Assert.True(Touchscreens.HasTouchscreen($"{Keyboard}\n\n{Touchpad}\n\n{Touchscreen}\n\n{Pen}\n"));
}
