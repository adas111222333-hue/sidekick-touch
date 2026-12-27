using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

namespace Sidekick.Common.Platform.Linux.Crashes;

/// <summary>
/// Asks the system why a program crashed. Bazzite, CachyOS and most others keep that with systemd: the signal, and in which library it happened.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
public static class CrashDetails
{
    private const string Program = "coredumpctl";

    /// <summary>
    /// The first lines have the reason and the thread that crashed. After them come all the other threads.
    /// </summary>
    private const int MostLines = 90;

    private const int Tries = 6;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static readonly TimeSpan BetweenTries = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Describes the graphics card, its driver and the desktop, which decide about a lot of crashes.
    /// </summary>
    public static string DescribeSystem()
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Distribution: {ReadValue("/etc/os-release", "PRETTY_NAME=")}, {Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")}, {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE")}");
        text.Append("Graphics: ");
        foreach (var card in Directory.Exists("/sys/class/drm") ? Directory.EnumerateDirectories("/sys/class/drm", "card?") : [])
        {
            text.Append(CultureInfo.InvariantCulture, $"{ReadValue($"{card}/device/uevent", "DRIVER=")} {ReadValue($"{card}/device/uevent", "PCI_ID=")}; ");
        }

        text.AppendLine(ReadValue("/proc/driver/nvidia/version", "NVRM version:"));
        text.Append(CultureInfo.InvariantCulture, $"Memory: {ReadValue("/proc/meminfo", "MemAvailable:")} of {ReadValue("/proc/meminfo", "MemTotal:")} free, Sidekick uses {Environment.WorkingSet / 1024 / 1024} MB");
        return text.ToString();
    }

    /// <summary>
    /// Gets what the system knows about a crash.
    /// </summary>
    /// <param name="match">The number of the process, or its name.</param>
    /// <param name="since">Older crashes don't count.</param>
    /// <returns>The reason with the functions that ran, or null when the system knows nothing.</returns>
    public static async Task<string?> FindAsync(string match, DateTime since)
    {
        if (!PathHelper.IsAvailable(Program))
        {
            return null;
        }

        for (var i = 0; i < Tries; i++)
        {
            // Writing it down takes the system a few seconds.
            if (i > 0) await Task.Delay(BetweenTries);

            var output = await RunAsync(["info", "--no-pager", "-1", "--since", since.AddSeconds(-1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), match]);
            if (output?.Contains("Signal:", StringComparison.Ordinal) == true)
            {
                return Shorten(output);
            }
        }

        return null;
    }

    /// <summary>
    /// Leaves out the threads that only waited.
    /// </summary>
    /// <param name="output">The answer of the system.</param>
    internal static string Shorten(string output)
    {
        var result = new List<string>();
        var threads = 0;
        foreach (var line in output.Split('\n').Select(x => x.TrimEnd()).Where(x => x.Length > 0))
        {
            // The list of all loaded libraries is longer than everything else, and the functions below have their library as well.
            var text = line.Trim();
            if (text.StartsWith("Module ", StringComparison.Ordinal) || text.StartsWith("Command Line:", StringComparison.Ordinal) || text.StartsWith("Environment:", StringComparison.Ordinal)) continue;
            if (text.StartsWith("Stack trace of thread", StringComparison.Ordinal) && ++threads > 2) break;

            result.Add(text);
            if (result.Count == MostLines) break;
        }

        return string.Join('\n', result);
    }

    private static async Task<string?> RunAsync(string[] arguments)
    {
        try
        {
            using var process = Process.Start(XdgOpen.CreateStartInfo(Program, arguments, isRead: true));
            if (process == null)
            {
                return null;
            }

            using var cancellation = new CancellationTokenSource(Timeout);
            try
            {
                var output = await process.StandardOutput.ReadToEndAsync(cancellation.Token);
                await process.WaitForExitAsync(cancellation.Token);
                return output;
            }
            catch (OperationCanceledException)
            {
                process.Kill();
                return null;
            }
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static string ReadValue(string path, string name)
    {
        try
        {
            return File.ReadLines(path).FirstOrDefault(x => x.StartsWith(name, StringComparison.Ordinal))?[name.Length..].Trim(' ', '"', '\t') ?? string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }
}
