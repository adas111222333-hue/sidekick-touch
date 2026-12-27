using System.Diagnostics;
using Sidekick.Common.Platform.Linux.Wayland;

namespace Sidekick.Common.Platform.Linux;

/// <summary>
/// Opens files, folders and URLs with the desktop's default program through xdg-open.
/// The AppImage points LD_LIBRARY_PATH and similar variables at its bundled libraries, which are older than the system's,
/// so a browser or file manager started with them crashes before it shows a window. xdg-open is started directly,
/// because .NET's shell execute can't change the environment of the program it starts.
/// </summary>
/// <remarks>
/// Not marked with <c>[SupportedOSPlatform]</c> on purpose, so <see cref="RemoveAppImageVariables"/> can be tested on the Windows CI.
/// </remarks>
public static class XdgOpen
{
    /// <summary>
    /// Variables the AppImage runtime and its GTK hook set for Sidekick only. The hook overwrites GDK_BACKEND and GTK_THEME,
    /// so the user's own values are already lost, and passing them on would force the opened program to X11 and Adwaita.
    /// The fonts are set by <see cref="WebKit.EmojiFont"/>, and the others keep the bundled browser away from the graphics card. The player's
    /// own browser would be slow with them.
    /// </summary>
    private static readonly string[] AppImageOnlyVariables = ["APPIMAGE", "ARGV0", "OWD", "GDK_BACKEND", "GTK_THEME", "FONTCONFIG_FILE", "LIBGL_ALWAYS_SOFTWARE", "WEBKIT_DISABLE_COMPOSITING_MODE", "WEBKIT_DISABLE_DMABUF_RENDERER"];

    /// <summary>
    /// Opens the target with the default program, from the home folder and with the real WAYLAND_DISPLAY when it is known.
    /// Without xdg-open, falls back to .NET's shell execute, which tries other openers too.
    /// </summary>
    public static void Start(string target)
    {
        if (!PathHelper.IsAvailable("xdg-open"))
        {
            using var _ = Process.Start(new ProcessStartInfo
            {
                FileName = target,
                UseShellExecute = true,
            });
            return;
        }

        using var process = Process.Start(CreateStartInfo("xdg-open", [target]));
    }

    /// <summary>
    /// How long to wait for the answer. A browser that has to start first can hold xdg-open for as long as it runs, and that is fine.
    /// </summary>
    private static readonly TimeSpan AnswerTime = TimeSpan.FromSeconds(6);

    /// <summary>
    /// Opens the target from the session of the desktop, with its environment and not that of Sidekick.
    /// </summary>
    /// <param name="target">What to open.</param>
    /// <returns>Whether it worked, and what was said about it.</returns>
    public static Task<(bool IsOpen, string Message)> TryStartInSessionAsync(string target) => PathHelper.IsAvailable("systemd-run") && PathHelper.IsAvailable("xdg-open")
        ? RunAsync("systemd-run", ["--user", "--quiet", "--collect", "--wait", "--property=KillMode=process", "xdg-open", target])
        : Task.FromResult((false, "This system has no systemd-run."));

    /// <summary>
    /// Opens the target like <see cref="Start"/>, and says whether that worked.
    /// </summary>
    /// <param name="target">What to open.</param>
    /// <returns>Whether it worked, and what was said about it.</returns>
    public static Task<(bool IsOpen, string Message)> TryStartAsync(string target)
    {
        if (PathHelper.IsAvailable("xdg-open")) return RunDirectlyAsync(target);

        Start(target);
        return Task.FromResult((true, string.Empty));
    }

    /// <summary>
    /// What a browser says goes to a file. It would die when it writes to Sidekick after Sidekick was closed.
    /// </summary>
    private static async Task<(bool IsOpen, string Message)> RunDirectlyAsync(string target)
    {
        var file = Path.GetTempFileName();
        try
        {
            var (isOpen, message) = await RunAsync("sh", ["-c", "exec xdg-open \"$1\" >/dev/null 2>\"$2\"", "sh", target, file]);
            var said = string.Join(' ', (await File.ReadAllLinesAsync(file)).Take(5)).Trim();
            return (isOpen, $"{message} {said}".Trim());
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static async Task<(bool IsOpen, string Message)> RunAsync(string program, string[] arguments)
    {
        var startInfo = CreateStartInfo(program, arguments);
        startInfo.RedirectStandardError = true;
        using var process = Process.Start(startInfo);
        if (process == null) return (false, $"{program} did not start.");

        var said = new System.Text.StringBuilder();
        process.ErrorDataReceived += (_, e) =>
        {
            lock (said)
            {
                if (!string.IsNullOrWhiteSpace(e.Data) && said.Length < 600) said.Append(e.Data.Trim()).Append(' ');
            }
        };
        process.BeginErrorReadLine();
        using var timeout = new CancellationTokenSource(AnswerTime);
        try
        {
            // The browser can keep the output open, so only the program itself counts.
            while (!process.HasExited) await Task.Delay(50, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            return (true, GetSaid());
        }

        return (process.ExitCode == 0, process.ExitCode == 0 ? GetSaid() : $"{program} ended with {process.ExitCode}. {GetSaid()}");

        string GetSaid()
        {
            lock (said)
            {
                return said.ToString().Trim();
            }
        }
    }

    /// <summary>
    /// Prepares the start of a program of the desktop, without everything that is only for Sidekick.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="isRead">Whether its output is read.</param>
    internal static ProcessStartInfo CreateStartInfo(string program, string[] arguments, bool isRead = false)
    {
        var startInfo = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = isRead,
            // The AppImage runs from its mount folder, which disappears when Sidekick quits, while the opened program keeps running.
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };

        // Avalonia replaces WAYLAND_DISPLAY with a fake value, see WaylandSession. The web host never reads the real one.
        if (WaylandSession.Display != null)
        {
            startInfo.Environment["WAYLAND_DISPLAY"] = WaylandSession.Display;
        }

        var appDir = Environment.GetEnvironmentVariable("APPDIR");
        if (!string.IsNullOrEmpty(appDir))
        {
            RemoveAppImageVariables(startInfo.Environment, appDir);
        }

        return startInfo;
    }

    /// <summary>
    /// Removes the variables only the AppImage sets, and every path inside the AppImage's folder from the others.
    /// Variables left without paths are dropped. Paths the user had set before the AppImage started are kept.
    /// </summary>
    public static void RemoveAppImageVariables(IDictionary<string, string?> environment, string appDir)
    {
        var root = appDir.TrimEnd('/');
        if (root.Length == 0)
        {
            return;
        }

        foreach (var name in AppImageOnlyVariables)
        {
            environment.Remove(name);
        }

        foreach (var (name, value) in environment.ToList())
        {
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            var parts = value.Split(':');
            var kept = parts.Where(part => !IsInside(part, root)).ToArray();
            if (kept.Length == parts.Length)
            {
                continue;
            }

            if (kept.All(string.IsNullOrEmpty))
            {
                environment.Remove(name);
            }
            else
            {
                environment[name] = string.Join(':', kept);
            }
        }
    }

    private static bool IsInside(string path, string root) => path == root || path.StartsWith(root + "/", StringComparison.Ordinal);
}
