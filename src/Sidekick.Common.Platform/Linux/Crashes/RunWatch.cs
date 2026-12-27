using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using Sidekick.Common.Crashes;
using Sidekick.Common.Platform.Linux.X11;

namespace Sidekick.Common.Platform.Linux.Crashes;

/// <summary>
/// Finds out at the next start that the last run crashed. A crash in a native library ends the process at once, so the run itself can't write
/// anything down any more.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public static class RunWatch
{
    private const string RecordPrefix = "running-";

    private const string OutputPrefix = "output-";

    private const int ErrorOutput = 2;

    /// <summary>
    /// What libraries say goes into a file, and some never stop talking.
    /// </summary>
    private const long MostOutput = 4 * 1024 * 1024;

    private const int ShownOutput = 6 * 1024;

    private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(5);

    private static readonly List<(RunRecord Run, string Output)> Lost = [];

    private static string? recordPath;

    private static string? outputPath;

    private static Timer? cleanup;

    /// <summary>
    /// Gets or sets the requests to quit that are listened to. They only work as long as something holds them.
    /// </summary>
    private static List<PosixSignalRegistration> Signals { get; set; } = [];

    /// <summary>
    /// Looks for a run that crashed, and starts to watch this one. Must run before any native library is loaded.
    /// </summary>
    public static void Start()
    {
        try
        {
            FindLost();

            var id = Environment.ProcessId;
            recordPath = Path.Combine(CrashLog.Folder, $"{RecordPrefix}{id}.json");
            outputPath = Path.Combine(CrashLog.Folder, $"{OutputPrefix}{id}{".log"}");
            var version = typeof(RunWatch).Assembly.GetName().Version?.ToString();
            File.WriteAllText(recordPath, JsonSerializer.Serialize(new RunRecord(id, GetBoot(), version, DateTime.Now, GetStartTicks(id) ?? string.Empty)));
            RedirectErrors();

            AppDomain.CurrentDomain.ProcessExit += (_, _) => Stop();

            // Logging out and shutting down ask every program to quit, and don't wait for long.
            Signals = [.. new[] { PosixSignal.SIGTERM, PosixSignal.SIGHUP, PosixSignal.SIGINT }.Select(x => PosixSignalRegistration.Create(x, _ => Stop()))];
            cleanup = new Timer(_ => ShortenOutput(), null, CleanupInterval, CleanupInterval);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Sidekick works without it.
        }
    }

    /// <summary>
    /// Writes down the runs that crashed before this one. The system needs a moment to answer, so this is for the background.
    /// </summary>
    public static async Task ReportLostAsync()
    {
        foreach (var (run, output) in Lost.ToList())
        {
            var reason = await CrashDetails.FindAsync(run.ProcessId.ToString(), run.StartedAt);
            var said = Tail(output);
            CrashLog.Write(
                "Sidekick crashed or was closed by force last time",
                $"The run from {run.StartedAt:yyyy-MM-dd HH:mm:ss} (version {run.Version}) ended without closing.\n\n{reason ?? "The system knows nothing about a crash. Then it was ended from outside, for example by the task manager, or because the memory was full."}\n\n--- What its libraries said last ---\n{(said.Length == 0 ? "Nothing." : said)}",
                GetLastWrite(output) ?? run.StartedAt);
            Delete(output);
        }

        Lost.Clear();
    }

    /// <summary>
    /// Gets what libraries and the browser wrote last, since that never gets into the log.
    /// </summary>
    public static string GetLastOutput() => outputPath == null ? string.Empty : Tail(outputPath);

    private static void Stop()
    {
        if (recordPath != null) Delete(recordPath);
        if (outputPath != null) Delete(outputPath);
    }

    private static void FindLost()
    {
        foreach (var path in Directory.EnumerateFiles(CrashLog.Folder, $"{RecordPrefix}*.json").ToList())
        {
            var run = Read(path);
            if (run != null && run.Boot == GetBoot() && GetStartTicks(run.ProcessId) == run.StartTicks)
            {
                // Another Sidekick that still runs.
                continue;
            }

            var output = Path.Combine(CrashLog.Folder, $"{OutputPrefix}{Path.GetFileNameWithoutExtension(path)[RecordPrefix.Length..]}.log");
            Delete(path);
            if (run != null && run.Boot == GetBoot())
            {
                // This run can get the same number.
                var kept = output + ".old";
                if (File.Exists(output)) File.Move(output, kept, overwrite: true);
                Lost.Add((run, kept));
            }
            else
            {
                Delete(output);
            }
        }
    }

    /// <summary>
    /// Sends everything that isn't for the log into a file: GTK, the browser and the runtime write there why they give up. In a terminal it stays visible.
    /// </summary>
    private static void RedirectErrors()
    {
        if (Libc.isatty(ErrorOutput) == 1)
        {
            return;
        }

        // Appending goes on at the end after the file was emptied.
        using SafeFileHandle file = File.OpenHandle(outputPath!, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        _ = Libc.dup2((int)file.DangerousGetHandle(), ErrorOutput);
    }

    private static void ShortenOutput()
    {
        try
        {
            if (outputPath != null && new FileInfo(outputPath) is { Exists: true, Length: > MostOutput })
            {
                using var stream = new FileStream(outputPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                stream.SetLength(0);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It is tried again later.
        }
    }

    private static string Tail(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Position = Math.Max(0, stream.Length - ShownOutput);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private static RunRecord? Read(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<RunRecord>(File.ReadAllText(path));
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetBoot()
    {
        try
        {
            return File.ReadAllText("/proc/sys/kernel/random/boot_id").Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Gets when a process was started, or null when it doesn't run.
    /// </summary>
    private static string? GetStartTicks(int id)
    {
        try
        {
            // The name comes in brackets first and can have anything in it. After it are the state and, as the 20th value, the start.
            var stat = File.ReadAllText($"/proc/{id}/stat");
            var values = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');

            // A crashed process stays in the list until the one that started it looked at it.
            return values[0] is "Z" or "X" ? null : values[19];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static DateTime? GetLastWrite(string path) => File.Exists(path) ? File.GetLastWriteTime(path) : null;

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next start tries it again.
        }
    }
}
