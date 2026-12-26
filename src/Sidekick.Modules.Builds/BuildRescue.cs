using System.Text;
using Sidekick.Common;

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
