using System.Text.RegularExpressions;

namespace Sidekick.Modules.Builds;

/// <summary>
/// The folder where browsers put what the player downloads.
/// </summary>
public static partial class Downloads
{
    /// <summary>
    /// Gets the folder. On Linux it can have another name or place, which is in a file of the desktop.
    /// </summary>
    public static string Folder
    {
        get
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var fallback = Path.Combine(home, "Downloads");
            try
            {
                var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "user-dirs.dirs");
                if (OperatingSystem.IsLinux() && File.Exists(settings) && FolderExpression().Match(File.ReadAllText(settings)) is { Success: true } match)
                {
                    var folder = match.Groups[1].Value.Replace("$HOME", home, StringComparison.Ordinal);
                    if (Directory.Exists(folder)) return folder;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Then it is most likely the usual one.
            }

            return Directory.Exists(fallback) ? fallback : home;
        }
    }

    [GeneratedRegex(@"^\s*XDG_DOWNLOAD_DIR=""([^""]+)""", RegexOptions.Multiline)]
    private static partial Regex FolderExpression();
}
