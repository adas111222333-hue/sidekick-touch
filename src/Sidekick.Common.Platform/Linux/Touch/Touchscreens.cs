using System.Globalization;

namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// Finds out whether the computer has a touchscreen, from the list of input devices that the kernel lets every program read.
/// </summary>
/// <remarks>
/// Not marked with <c>[SupportedOSPlatform]</c> on purpose, so it can be tested everywhere.
/// </remarks>
internal static class Touchscreens
{
    private const string DeviceList = "/proc/bus/input/devices";

    /// <summary>
    /// The bit for devices that are touched right where something is shown (INPUT_PROP_DIRECT). Touchpads don't have it.
    /// </summary>
    private const int IsDirect = 1;

    /// <summary>
    /// The axis with the place of a finger (ABS_MT_POSITION_X). Pens on a screen don't have it.
    /// </summary>
    private const int FingerPosition = 0x35;

    private const int BitsPerGroup = 64;

    /// <summary>
    /// Whether there is a touchscreen now. True when nobody knows, since the buttons are easier to turn off than to find.
    /// </summary>
    public static bool IsConnected()
    {
        try
        {
            return HasTouchscreen(File.ReadAllText(DeviceList));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <summary>
    /// Whether there is a touchscreen in a list of devices.
    /// </summary>
    /// <param name="devices">The text of the kernel, with an empty line between the devices.</param>
    internal static bool HasTouchscreen(string devices) => devices.ReplaceLineEndings("\n").Split("\n\n")
        .Select(x => x.Split('\n'))
        .Any(x => HasBit(x, "B: PROP=", IsDirect) && HasBit(x, "B: ABS=", FingerPosition));

    /// <summary>
    /// The kernel writes long numbers in groups of 64 bits, the highest first.
    /// </summary>
    private static bool HasBit(string[] device, string name, int bit)
    {
        var groups = device.FirstOrDefault(x => x.StartsWith(name, StringComparison.Ordinal))?[name.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        var group = groups.Length - 1 - (bit / BitsPerGroup);
        return group >= 0 && ulong.TryParse(groups[group], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits) && (bits >> (bit % BitsPerGroup) & 1) == 1;
    }
}
