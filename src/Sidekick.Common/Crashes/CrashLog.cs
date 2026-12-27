using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Sidekick.Common.Crashes;

/// <summary>
/// Writes down what stopped working, each time in a file of its own. The normal log can't do that: whatever ends the app also ends the log,
/// and the log in the app starts empty again.
/// It uses nothing else of the app, because that is what may be broken.
/// </summary>
public static class CrashLog
{
    private const string Extension = ".txt";

    private const string Prefix = "crash-";

    private const string TimeFormat = "yyyyMMdd-HHmmss-fff";

    /// <summary>
    /// The oldest ones are deleted, so an error that comes again and again doesn't fill the disk.
    /// </summary>
    private const int MostFiles = 25;

    /// <summary>
    /// The same problem can come many times a second. Only the first one says something new.
    /// </summary>
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    private const int LogSize = 256 * 1024;

    private const int LogLines = 60;

    private static readonly Lock Gate = new();

    private static readonly DateTime StartedAt = DateTime.Now;

    private static readonly string? Version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

    private static DateTime lastTime;

    private static string? lastTitle;

    /// <summary>
    /// Raised after something was written down.
    /// </summary>
    public static event Action<CrashEntry>? Written;

    /// <summary>
    /// Gets what was written down last since the start, or null when nothing was.
    /// </summary>
    public static CrashEntry? Latest { get; private set; }

    /// <summary>
    /// Gets or sets what else is known about the system, like the graphics card.
    /// </summary>
    public static Func<string>? DescribeSystem { get; set; }

    /// <summary>
    /// Gets the folder with the files.
    /// </summary>
    public static string Folder => Directory.CreateDirectory(SidekickPaths.GetDataFilePath("crashes")).FullName;

    /// <summary>
    /// Writes down an error.
    /// </summary>
    /// <param name="title">What stopped, in a few words.</param>
    /// <param name="exception">The error.</param>
    public static CrashEntry? Write(string title, Exception exception) => Write($"{title}: {exception.GetBaseException().Message}", exception.ToString());

    /// <summary>
    /// Writes down that something stopped.
    /// </summary>
    /// <param name="title">What stopped, in a few words.</param>
    /// <param name="details">Everything that is known about it.</param>
    /// <param name="time">When it happened, or null for now.</param>
    /// <returns>What was written, or null when it wasn't: it was the same as just before, or the disk is full.</returns>
    public static CrashEntry? Write(string title, string details, DateTime? time = null)
    {
        CrashEntry entry;
        lock (Gate)
        {
            var now = DateTime.Now;
            if (title == lastTitle && now - lastTime < Pause)
            {
                return null;
            }

            (lastTime, lastTitle) = (now, title);
            try
            {
                title = title.ReplaceLineEndings(" ").Trim();
                entry = new CrashEntry(Path.Combine(Folder, $"{Prefix}{now.ToString(TimeFormat, CultureInfo.InvariantCulture)}{Extension}"), time ?? now, title);
                File.WriteAllText(entry.Path, Describe(entry, details));
                foreach (var old in Directory.EnumerateFiles(Folder, $"{Prefix}*{Extension}").OrderDescending().Skip(MostFiles))
                {
                    File.Delete(old);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        Latest = entry;
        Written?.Invoke(entry);
        return entry;
    }

    /// <summary>
    /// Gets what was written down, the last one first.
    /// </summary>
    public static IReadOnlyList<CrashEntry> GetAll()
    {
        try
        {
            return Directory.EnumerateFiles(Folder, $"{Prefix}*{Extension}").OrderDescending().Select(ReadEntry).OfType<CrashEntry>().ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// Reads the whole text about a crash.
    /// </summary>
    /// <param name="entry">The crash.</param>
    public static string Read(CrashEntry entry)
    {
        try
        {
            return File.ReadAllText(entry.Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Deletes everything that was written down.
    /// </summary>
    public static void Clear()
    {
        foreach (var entry in GetAll())
        {
            try
            {
                File.Delete(entry.Path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // It is shown again then.
            }
        }
    }

    /// <summary>
    /// Gets the last lines of the log file, also those from before the app was started again.
    /// </summary>
    /// <param name="until">The last moment that matters, or null for now.</param>
    public static string GetLastLines(DateTime? until = null)
    {
        try
        {
            var file = new DirectoryInfo(SidekickPaths.GetDataFilePath()).EnumerateFiles("Sidekick_log*.log").MaxBy(x => x.LastWriteTimeUtc);
            if (file == null)
            {
                return "There is no log.";
            }

            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Position = Math.Max(0, stream.Length - LogSize);
            using var reader = new StreamReader(stream);
            var lines = reader.ReadToEnd().Split('\n').Select(x => x.TrimEnd()).Where(x => x.Length > 0);
            if (until is { } last)
            {
                // The lines start with their time, so they can be compared like words. What belongs to a line above it has none.
                var text = last.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
                lines = lines.TakeWhile(x => !char.IsAsciiDigit(x[0]) || string.CompareOrdinal(x, 0, text, 0, text.Length) <= 0);
            }

            return string.Join('\n', lines.TakeLast(LogLines));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return e.Message;
        }
    }

    private static string Describe(CrashEntry entry, string details)
    {
        var text = new StringBuilder();
        text.AppendLine(entry.Title);
        text.AppendLine(CultureInfo.InvariantCulture, $"Time: {entry.Time:yyyy-MM-dd HH:mm:ss}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Sidekick: {Version}, running since {StartedAt:HH:mm:ss}");
        text.AppendLine(CultureInfo.InvariantCulture, $"System: {RuntimeInformation.OSDescription}");
        try
        {
            text.AppendLine(DescribeSystem?.Invoke());
        }
        catch (Exception e)
        {
            text.AppendLine(e.Message);
        }

        text.AppendLine().AppendLine("--- What happened ---").AppendLine(details.Trim());
        text.AppendLine().AppendLine("--- The last lines of the log ---").AppendLine(GetLastLines(entry.Time));
        return text.ToString();
    }

    private static CrashEntry? ReadEntry(string path)
    {
        try
        {
            using var reader = new StreamReader(path);
            var title = reader.ReadLine();
            var time = reader.ReadLine();
            return title != null && time != null && DateTime.TryParse(time[(time.IndexOf(' ') + 1)..], CultureInfo.InvariantCulture, out var at) ? new CrashEntry(path, at, title) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
