namespace Sidekick.Modules.Items.Toolbox;

/// <summary>
/// Reads how full the battery is. A game in fullscreen covers the taskbar, so there is no other way to see it while playing.
/// </summary>
public static class Battery
{
    private const string PowerFolder = "/sys/class/power_supply";

    /// <summary>
    /// Gets the charge in percent and whether it is charging, or null without a battery and on other systems than Linux.
    /// </summary>
    public static (int Percent, bool IsCharging)? Read()
    {
        try
        {
            if (!Directory.Exists(PowerFolder))
            {
                return null;
            }

            // Controllers and mice have batteries there too. Only the one of the computer has no scope, or the scope "System".
            foreach (var folder in Directory.EnumerateDirectories(PowerFolder))
            {
                if (ReadText(folder, "type") == "Battery" && ReadText(folder, "scope") is null or "System" && int.TryParse(ReadText(folder, "capacity"), out var percent))
                {
                    return (Math.Clamp(percent, 0, 100), ReadText(folder, "status") is "Charging" or "Full" or "Not charging");
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Nothing to show then.
        }

        return null;
    }

    private static string? ReadText(string folder, string name)
    {
        var file = Path.Combine(folder, name);
        return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
    }
}
