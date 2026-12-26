using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using Tmds.DBus.Protocol;

namespace Sidekick.Common.Platform.Linux.Wayland;

/// <summary>
/// Brings the browser to the front on KDE after a link was opened. A browser that is running already only adds a tab, and KDE
/// doesn't let it come to the front by itself, so the link would open behind other windows or in a minimized one.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class KWinBrowserRaiser
{
    private const string ScriptName = "sidekick-browser";

    private const string KWinService = "org.kde.KWin";

    /// <summary>
    /// How long a running browser may take to get the link.
    /// </summary>
    private static readonly TimeSpan LinkDelay = TimeSpan.FromSeconds(0.7);

    /// <summary>
    /// How long to wait for the window of a browser that has to start first.
    /// </summary>
    private static readonly TimeSpan StartTime = TimeSpan.FromSeconds(15);

    private static readonly SemaphoreSlim Padlock = new(1, 1);

    /// <summary>
    /// For desktops that don't say which browser is used.
    /// </summary>
    private static readonly string[] KnownBrowsers = ["firefox", "chrome", "chromium", "brave", "vivaldi", "opera", "edge", "librewolf", "zen", "floorp", "falkon"];

    private const string Script = """
        var names = {names};
        function isBrowser(window) {
            var name = (String(window.desktopFileName) + " " + String(window.resourceClass)).toLowerCase();
            return window.normalWindow && names.some(function (x) { return name.indexOf(x) >= 0; });
        }
        function raise(window) {
            window.minimized = false;
            workspace.activeWindow = window;
        }
        workspace.windowAdded.connect(function (window) {
            if (isBrowser(window)) raise(window);
        });
        var browsers = workspace.stackingOrder.filter(isBrowser);
        if (browsers.length > 0) raise(browsers[browsers.length - 1]);
        """;

    /// <summary>
    /// Brings the browser to the front, or its window as soon as it opens one. Does nothing outside of KDE.
    /// </summary>
    public static async Task RaiseAsync()
    {
        // Only the user can read the runtime directory, so nobody else can change the script.
        var folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (!WaylandSession.IsKde || DBusAddress.Session == null || string.IsNullOrEmpty(folder) || !await Padlock.WaitAsync(StartTime))
        {
            return;
        }

        var path = Path.Combine(folder, $"{ScriptName}-{Environment.ProcessId}.js");
        try
        {
            var names = await GetBrowserNamesAsync();
            await Task.Delay(LinkDelay);
            await File.WriteAllTextAsync(path, Script.Replace("{names}", JsonSerializer.Serialize(names)));

            using var bus = new DBusConnection(DBusAddress.Session);
            await bus.ConnectAsync();
            await CallAsync(bus, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", ScriptName);
            var id = await LoadAsync(bus, path);
            if (id < 0)
            {
                throw new InvalidOperationException("KWin refused to load the script.");
            }

            await CallAsync(bus, $"/Scripting/Script{id}", "org.kde.kwin.Script", "run");
            await Task.Delay(StartTime);
            await CallAsync(bus, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", ScriptName);
        }
        finally
        {
            File.Delete(path);
            Padlock.Release();
        }
    }

    /// <summary>
    /// Gets how the windows of the default browser are called: "org.mozilla.firefox.desktop" has windows named like that, or only "firefox".
    /// </summary>
    private static async Task<string[]> GetBrowserNamesAsync()
    {
        try
        {
            using var process = Process.Start(XdgOpen.CreateStartInfo("xdg-settings", ["get", "default-web-browser"], isRead: true));
            if (process == null)
            {
                return KnownBrowsers;
            }

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var name = (await process.StandardOutput.ReadToEndAsync(timeout.Token)).Trim().ToLowerInvariant();
            const string Ending = ".desktop";
            if (!name.EndsWith(Ending, StringComparison.Ordinal) || name.Length == Ending.Length)
            {
                return KnownBrowsers;
            }

            name = name[..^Ending.Length];
            return new[] { name, name.Split('.')[^1] }.Concat(KnownBrowsers.Where(name.Contains)).Distinct().ToArray();
        }
        catch (Exception)
        {
            // Without this program, most browsers are still known.
            return KnownBrowsers;
        }
    }

    private static Task<int> LoadAsync(DBusConnection bus, string path)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: KWinService, path: "/Scripting", @interface: "org.kde.kwin.Scripting", member: "loadScript", signature: "ss");
        writer.WriteString(path);
        writer.WriteString(ScriptName);
        return bus.CallMethodAsync(writer.CreateMessage(), (message, _) => message.GetBodyReader().ReadInt32());
    }

    private static Task CallAsync(DBusConnection bus, string path, string type, string method, string? argument = null)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: KWinService, path: path, @interface: type, member: method, signature: argument == null ? null : "s");
        if (argument != null)
        {
            writer.WriteString(argument);
        }

        return bus.CallMethodAsync(writer.CreateMessage());
    }
}
