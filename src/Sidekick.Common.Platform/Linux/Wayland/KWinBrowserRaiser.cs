using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;

namespace Sidekick.Common.Platform.Linux.Wayland;

/// <summary>
/// Brings the browser to the front on KDE after a link was opened. A browser that is running already only adds a tab, and KDE
/// doesn't let it come to the front by itself, so the link would open behind other windows or in a minimized one.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class KWinBrowserRaiser
{
    private const string ScriptName = "sidekick-browser";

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
    /// Ends the wait for the link before this one.
    /// </summary>
    private static CancellationTokenSource? waiting;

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
        if (!KWinScript.IsAvailable)
        {
            return;
        }

        using var current = new CancellationTokenSource();
        if (Interlocked.Exchange(ref waiting, current) is { } last)
        {
            try
            {
                await last.CancelAsync();
            }
            catch (ObjectDisposedException)
            {
                // It was done already.
            }
        }

        if (!await Padlock.WaitAsync(StartTime))
        {
            return;
        }

        try
        {
            var names = await GetBrowserNamesAsync();
            await Task.Delay(LinkDelay);
            await KWinScript.RunAsync(ScriptName, Script.Replace("{names}", JsonSerializer.Serialize(names)), StartTime, current.Token);
        }
        finally
        {
            Interlocked.CompareExchange(ref waiting, null, current);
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
}
