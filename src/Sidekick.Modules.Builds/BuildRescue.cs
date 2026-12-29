using System.IO.Compression;
using System.Text;
using Sidekick.Common;
using Sidekick.Common.Crashes;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Gets the player out when the build pages can't be opened because of something in the saved files. It uses nothing else of the build
/// helper, since that is what may be broken.
/// </summary>
public static class BuildRescue
{
    /// <summary>
    /// How much of the log is read to find the last error.
    /// </summary>
    private const int LogSize = 512 * 1024;

    private const int MostErrors = 3;

    private const int MostLines = 14;

    /// <summary>
    /// A page that is still opening after this time didn't make it.
    /// </summary>
    private static readonly TimeSpan OpeningTime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Is there as long as a build page opens, so the next start knows when that never finished.
    /// </summary>
    private static string OpeningPath => SidekickPaths.GetDataFilePath("build-opening");

    /// <summary>
    /// Is there while the pages are shown in the simple way.
    /// </summary>
    private static string SimplePath => SidekickPaths.GetDataFilePath("build-simple");

    /// <summary>
    /// Gets a value indicating whether the build pages leave out pictures and motion, because the browser got stuck with them.
    /// </summary>
    public static bool IsSimple { get; private set; } = WasSimple();

    private static string Version => typeof(BuildRescue).Assembly.ManifestModule.ModuleVersionId.ToString();

    /// <summary>
    /// A new version may have solved the problem, so it starts with everything again.
    /// </summary>
    private static bool WasSimple()
    {
        try
        {
            if (!File.Exists(SimplePath)) return false;
            if (File.ReadAllText(SimplePath) == Version) return true;

            File.Delete(SimplePath);
            File.Delete(OpeningPath);
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Turns the simple way on or off, also for the next start.
    /// </summary>
    /// <param name="isSimple">Whether to leave out pictures and motion.</param>
    public static void SetSimple(bool isSimple)
    {
        IsSimple = isSimple;
        Try(() =>
        {
            if (isSimple) File.WriteAllText(SimplePath, Version);
            else File.Delete(SimplePath);
        });
    }

    /// <summary>
    /// Decides how to go on after a page was stuck: first the same page in the simple way, and then the help.
    /// </summary>
    /// <param name="page">The address of the page.</param>
    /// <returns>The page to show now.</returns>
    public static string OnStuck(string page)
    {
        if (!page.StartsWith("/build", StringComparison.Ordinal) && !page.StartsWith("/gear", StringComparison.Ordinal) && !page.StartsWith("/now", StringComparison.Ordinal)) return page;

        if (IsSimple) return "/build-help";

        SetSimple(true);
        Finish();
        return page;
    }

    /// <summary>
    /// Puts what is needed to find a problem into one file: the logs and the builds. The settings stay out, the sign-in is in there.
    /// </summary>
    /// <returns>The path of the file.</returns>
    public static string SaveReport()
    {
        var folder = new DirectoryInfo(SidekickPaths.GetDataFilePath());
        var path = Path.Combine(Downloads.Folder, $"Sidekick-report-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var logs = folder.EnumerateFiles("Sidekick_log*.log").OrderByDescending(x => x.LastWriteTimeUtc).Take(2);
        var builds = folder.EnumerateDirectories().Where(x => x.Name == "builds" || x.Name.StartsWith("backup-", StringComparison.Ordinal))
            .OrderByDescending(x => x.Name).Take(4)
            .SelectMany(x => x.EnumerateFiles("*.json", SearchOption.AllDirectories)).Where(x => x.Name != "recent-items.json");
        foreach (var file in logs.Concat(CrashLog.GetAll().Select(x => new FileInfo(x.Path))).Concat(builds))
        {
            // The log is still being written.
            using var source = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var target = zip.CreateEntry(Path.GetRelativePath(folder.FullName, file.FullName)).Open();
            source.CopyTo(target);
        }

        return path;
    }

    /// <summary>
    /// Whether the last try to open a build page never finished.
    /// </summary>
    public static bool HasFailed()
    {
        try
        {
            return File.Exists(OpeningPath) && DateTime.UtcNow - File.GetLastWriteTimeUtc(OpeningPath) > OpeningTime;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Remembers that a build page starts to open.
    /// </summary>
    public static void Start() => Try(() =>
    {
        if (!File.Exists(OpeningPath)) File.WriteAllText(OpeningPath, string.Empty);
    });

    /// <summary>
    /// The page is there, or the player wants to try it again.
    /// </summary>
    public static void Finish() => Try(() => File.Delete(OpeningPath));

    /// <summary>
    /// Gets the last errors of the log, or null when there are none.
    /// </summary>
    public static string? GetLastErrors()
    {
        try
        {
            var log = new DirectoryInfo(SidekickPaths.GetDataFilePath()).EnumerateFiles("Sidekick_log*.log").MaxBy(x => x.LastWriteTimeUtc);
            if (log == null) return null;

            using var stream = new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Position = Math.Max(0, stream.Length - LogSize);
            using var reader = new StreamReader(stream);
            return FindErrors(reader.ReadToEnd());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? FindErrors(string log)
    {
        var errors = new List<StringBuilder>();
        var lines = 0;
        var isError = false;
        foreach (var line in log.Split('\n'))
        {
            // Entries start with their time, and what belongs to them follows on more lines.
            if (line.Length > 30 && char.IsAsciiDigit(line[0]) && line.Contains(" ["))
            {
                isError = line.Contains(" [ERR] ") || line.Contains(" [FTL] ");
                lines = 0;
                if (isError) errors.Add(new StringBuilder());
            }

            if (isError && lines++ < MostLines) errors[^1].AppendLine(line.TrimEnd());
        }

        return errors.Count == 0 ? null : string.Join('\n', errors.TakeLast(MostErrors)).Trim();
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // This only helps after another problem, so it must not make a new one.
        }
    }
}
