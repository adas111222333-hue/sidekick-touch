using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Sidekick.Builds.Games;

/// <summary>
/// Finds Path of Exile 2 on this computer: where it is installed and where it keeps its documents. On Linux the game runs in a Proton or Wine prefix,
/// a folder that looks like a Windows disk.
/// </summary>
internal sealed partial class GameFolders(BuildsOptions options)
{
    /// <summary>The number of Path of Exile 2 on Steam.</summary>
    public const string SteamAppId = "2694490";

    private const string GameName = "Path of Exile 2";

    /// <summary>All log files of the game, the last written first.</summary>
    public IReadOnlyList<string> FindLogFiles() => FindInstallFolders()
        .Select(FindLogIn)
        .OfType<string>()
        .Distinct()
        .OrderByDescending(File.GetLastWriteTimeUtc)
        .ToList();

    /// <summary>The log file for a path the player gave: the file, the logs folder or the folder of the game.</summary>
    /// <param name="path">The path.</param>
    public static string? FindLogIn(string path)
    {
        try
        {
            path = path.Trim().Trim('"');
            if (File.Exists(path)) return path;

            // Client.txt holds everything since the game was installed, LatestClient.txt only the last start.
            foreach (var name in (string[])["Client.txt", "LatestClient.txt"])
            {
                var file = Path.Combine(path, "logs", name);
                if (File.Exists(file)) return file;

                file = Path.Combine(path, name);
                if (File.Exists(file)) return file;
            }
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // Not a path.
        }

        return null;
    }

    /// <summary>The folders "My Games/Path of Exile 2" of every installed game, with a name for the player.</summary>
    public IReadOnlyList<(string Path, string Name)> FindDocumentFolders()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (OperatingSystem.IsWindows())
        {
            var documents = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", GameName);
            if (Directory.Exists(documents)) result.TryAdd(documents, "Windows");
        }

        foreach (var (prefix, name) in FindPrefixes())
        {
            foreach (var user in GetFolders(Path.Combine(prefix, "drive_c", "users")).Where(x => Path.GetFileName(x) != "Public"))
            {
                foreach (var documents in (string[])["Documents", "My Documents"])
                {
                    var folder = Path.Combine(user, documents, "My Games", GameName);
                    if (Directory.Exists(folder)) result.TryAdd(GetRealPath(folder), name);
                }
            }
        }

        return result.Select(x => (x.Key, x.Value)).ToList();
    }

    /// <summary>All Steam library folders (those with a "steamapps" folder in them).</summary>
    public IReadOnlyList<string> FindSteamLibraries()
    {
        var result = new List<string>();
        foreach (var root in GetSteamRoots())
        {
            Add(root);
            foreach (var file in (string[])[Path.Combine(root, "steamapps", "libraryfolders.vdf"), Path.Combine(root, "config", "libraryfolders.vdf")])
            {
                foreach (var library in ReadLibraryFolders(file)) Add(library);
            }
        }

        // An SD card that Steam doesn't list, because it was put in after the start.
        foreach (var disk in GetExternalDisks())
        {
            Add(disk);
            Add(Path.Combine(disk, "SteamLibrary"));
        }

        return result;

        void Add(string folder)
        {
            if (!Exists(Path.Combine(folder, "steamapps"))) return;

            var real = GetRealPath(folder);
            if (!result.Contains(real)) result.Add(real);
        }
    }

    /// <summary>Reads the library folders out of Steam's file.</summary>
    /// <param name="content">The content of libraryfolders.vdf.</param>
    internal static IEnumerable<string> ParseLibraryFolders(string content) => LibraryPathExpression().Matches(content).Select(x => x.Groups[1].Value.Replace(@"\\", @"\"));

    private IEnumerable<string> FindInstallFolders()
    {
        foreach (var library in FindSteamLibraries())
        {
            yield return Path.Combine(library, "steamapps", "common", GameName);

            var manifest = Path.Combine(library, "steamapps", $"appmanifest_{SteamAppId}.acf");
            if (ReadText(manifest) is { } text && InstallFolderExpression().Match(text) is { Success: true } match) yield return Path.Combine(library, "steamapps", "common", match.Groups[1].Value);
        }

        foreach (var (prefix, _) in FindPrefixes())
        {
            foreach (var folder in GetStandaloneFolders(Path.Combine(prefix, "drive_c"))) yield return folder;
        }

        // Epic Games through Heroic.
        foreach (var folder in GetFolders(Path.Combine(options.HomeFolder, "Games", "Heroic")).Where(x => Path.GetFileName(x).Replace(" ", "").StartsWith("PathOfExile2", StringComparison.OrdinalIgnoreCase))) yield return folder;

        if (!OperatingSystem.IsWindows()) yield break;

        foreach (var drive in Environment.GetLogicalDrives())
        {
            foreach (var folder in GetStandaloneFolders(drive)) yield return folder;
            yield return Path.Combine(drive, "SteamLibrary", "steamapps", "common", GameName);
        }
    }

    private static IEnumerable<string> GetStandaloneFolders(string disk) =>
    [
        Path.Combine(disk, "Program Files (x86)", "Grinding Gear Games", GameName),
        Path.Combine(disk, "Program Files", "Grinding Gear Games", GameName),
        Path.Combine(disk, "Grinding Gear Games", GameName),
        Path.Combine(disk, "Program Files", "Epic Games", "PathOfExile2"),
        Path.Combine(disk, "Games", GameName),
        Path.Combine(disk, GameName),
    ];

    /// <summary>All Proton and Wine prefixes that could hold the game, Steam's own one first.</summary>
    private IEnumerable<(string Path, string Name)> FindPrefixes()
    {
        if (OperatingSystem.IsWindows()) yield break;

        // A game that isn't from Steam but was added to it has a random number, so all of them have to be looked at.
        foreach (var library in FindSteamLibraries())
        {
            foreach (var folder in GetFolders(Path.Combine(library, "steamapps", "compatdata")).OrderByDescending(x => Path.GetFileName(x) == SteamAppId))
            {
                yield return (Path.Combine(folder, "pfx"), Path.GetFileName(folder) == SteamAppId ? "Steam" : "Steam (added game)");
            }
        }

        yield return (Path.Combine(options.HomeFolder, ".wine"), "Wine");

        var games = Path.Combine(options.HomeFolder, "Games");
        foreach (var folder in GetFolders(games)) yield return (folder, "Lutris");
        foreach (var folder in GetFolders(Path.Combine(games, "Heroic", "Prefixes")).Concat(GetFolders(Path.Combine(games, "Heroic", "Prefixes", "default"))))
        {
            yield return (folder, "Heroic");
            yield return (Path.Combine(folder, "pfx"), "Heroic");
        }

        foreach (var data in (string[])[".local/share/bottles/bottles", ".var/app/com.usebottles.bottles/data/bottles/bottles"])
        {
            foreach (var folder in GetFolders(Path.Combine(options.HomeFolder, data))) yield return (folder, "Bottles");
        }
    }

    private IEnumerable<string> GetSteamRoots()
    {
        if (OperatingSystem.IsWindows())
        {
            if (GetSteamFolderFromRegistry() is { } folder) yield return folder;
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            yield break;
        }

        foreach (var folder in (string[])
                 [
                     ".local/share/Steam",
                     ".steam/steam",
                     ".steam/root",
                     ".steam/debian-installation",
                     ".var/app/com.valvesoftware.Steam/.local/share/Steam",
                     ".var/app/com.valvesoftware.Steam/data/Steam",
                     "snap/steam/common/.local/share/Steam",
                 ])
        {
            yield return Path.Combine(options.HomeFolder, folder);
        }
    }

    [SupportedOSPlatform("windows")]
    private static string? GetSteamFolderFromRegistry()
    {
        try
        {
            return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        }
        catch (Exception e) when (e is System.Security.SecurityException or IOException)
        {
            return null;
        }
    }

    /// <summary>Where Linux systems mount SD cards and other disks.</summary>
    private static IEnumerable<string> GetExternalDisks()
    {
        if (OperatingSystem.IsWindows()) return [];

        return ((string[])["/run/media", "/media", "/mnt", "/var/mnt"]).SelectMany(x => GetFolders(x).SelectMany(folder => GetFolders(folder).Prepend(folder)));
    }

    private static IEnumerable<string> ReadLibraryFolders(string file) => ReadText(file) is { } text ? ParseLibraryFolders(text) : [];

    private static string? ReadText(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool Exists(string folder) => Directory.Exists(folder);

    private static string[] GetFolders(string folder)
    {
        try
        {
            return Directory.Exists(folder) ? Directory.GetDirectories(folder) : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// The path without links. "~/.steam/steam" and "~/.local/share/Steam" are the same folder, and on Bazzite "/home" is a link itself.
    /// </summary>
    private static string GetRealPath(string path)
    {
        if (OperatingSystem.IsWindows()) return Path.GetFullPath(path);

        try
        {
            var result = "/";
            foreach (var part in Path.GetFullPath(path).Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                result = Path.Combine(result, part);
                if (new DirectoryInfo(result).ResolveLinkTarget(true) is { } target) result = target.FullName;
            }

            return result;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return path;
        }
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex LibraryPathExpression();

    [GeneratedRegex("\"installdir\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex InstallFolderExpression();
}
