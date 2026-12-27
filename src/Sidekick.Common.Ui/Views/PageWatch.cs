using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Sidekick.Common.Crashes;

namespace Sidekick.Common.Ui.Views;

/// <summary>
/// Notices when the browser that shows a page hangs or crashed, and restarts it. A script in the page can't do that, because it hangs
/// as well. Each page has its own watch.
/// </summary>
public sealed class PageWatch(IJSRuntime jsRuntime, IViewLocator viewLocator, CurrentView currentView, NavigationManager navigationManager, ILogger<PageWatch> logger) : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How long an answer may take. The slowest pages need less than a second.
    /// </summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long a window may take to come up with its next page after it lost one.
    /// </summary>
    private static readonly TimeSpan ReloadTime = TimeSpan.FromSeconds(8);

    /// <summary>
    /// The watch of the last page in each kind of window.
    /// </summary>
    private static readonly Dictionary<SidekickViewType, PageWatch> Latest = [];

    /// <summary>
    /// A page that crashes again right after it came back would do that forever.
    /// </summary>
    private static readonly TimeSpan CrashMemory = TimeSpan.FromMinutes(1);

    private const int CrashesOfOnePage = 3;

    private const int MostCrashes = 6;

    private const string SafePage = "/item";

    /// <summary>
    /// The name of the part of an address that says in which window a page comes back.
    /// </summary>
    public const string ViewParameter = "sidekick-view";

    private static readonly List<DateTime> Crashes = [];

    private readonly CancellationTokenSource cancellation = new();

    private string page = "/item";

    /// <summary>
    /// Gets or sets what decides which page to show after one was stuck.
    /// </summary>
    public static Func<string, string>? Stuck { get; set; }

    private bool IsShown => viewLocator.IsOpened(currentView.CurrentViewType);

    /// <summary>
    /// Whether the page answers.
    /// </summary>
    /// <param name="jsRuntime">The scripts of the page.</param>
    /// <param name="patience">How long to wait.</param>
    /// <returns>True when it answered, false when not, and null when its window is gone.</returns>
    public static async Task<bool?> AnswersAsync(IJSRuntime jsRuntime, TimeSpan patience)
    {
        try
        {
            return await jsRuntime.InvokeAsync<bool>("sidekick.app.navigationManager.isAlive", patience);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception e) when (e is JSDisconnectedException or ObjectDisposedException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Decides how to go on after the browser of a page crashed.
    /// </summary>
    /// <param name="type">The kind of window.</param>
    /// <returns>The page that crashed, and the one to show now, or null to give up.</returns>
    public static (string Page, string? Next) GetPageAfterCrash(SidekickViewType type)
    {
        lock (Latest)
        {
            var now = DateTime.UtcNow;
            Crashes.RemoveAll(x => now - x > CrashMemory);
            Crashes.Add(now);

            var page = Latest.GetValueOrDefault(type)?.page ?? (type == SidekickViewType.Splash ? "/" : SafePage);
            return Crashes.Count switch
            {
                > MostCrashes => (page, null),
                > CrashesOfOnePage => (page, type == SidekickViewType.Splash ? page : SafePage),
                _ => (page, Stuck?.Invoke(page) ?? page),
            };
        }
    }

    /// <summary>
    /// Starts to watch, once the page is there.
    /// </summary>
    public void Start()
    {
        if (!viewLocator.CanRestart || currentView.CurrentViewType == SidekickViewType.Splash) return;

        page = GetPage(navigationManager.Uri);
        navigationManager.LocationChanged += OnLocationChanged;
        lock (Latest) Latest[currentView.CurrentViewType] = this;
        _ = WatchAsync();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        navigationManager.LocationChanged -= OnLocationChanged;
        cancellation.Cancel();
    }

    private void OnLocationChanged(object? sender, Microsoft.AspNetCore.Components.Routing.LocationChangedEventArgs e) => page = GetPage(e.Location);

    private static string GetPage(string uri)
    {
        var address = new Uri(uri);
        var query = string.Join('&', address.Query.TrimStart('?').Split('&').Where(x => x.Length > 0 && !x.StartsWith($"{ViewParameter}=", StringComparison.Ordinal)));
        return query.Length == 0 ? address.AbsolutePath : $"{address.AbsolutePath}?{query}";
    }

    /// <summary>
    /// Adds the window to the address of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="type">The kind of window.</param>
    public static string WithView(string page, SidekickViewType type) => $"{page}{(page.Contains('?') ? '&' : '?')}{ViewParameter}={type}";

    private async Task WatchAsync()
    {
        try
        {
            while (true)
            {
                await Task.Delay(Interval, cancellation.Token).ConfigureAwait(false);
                if (!IsShown) continue;

                var answer = await AnswersAsync(jsRuntime, Patience).ConfigureAwait(false);
                if (answer == true) continue;

                // After the device slept, all the time seems to be over at once. So the page gets a second chance.
                if (answer == false) answer = await AnswersAsync(jsRuntime, Patience).ConfigureAwait(false);
                if (answer == true || !IsShown) continue;

                if (answer == null)
                {
                    // The window went on to another page, or its browser is gone. Only then no other page comes up.
                    await Task.Delay(ReloadTime).ConfigureAwait(false);
                }

                bool isLatest;
                lock (Latest) isLatest = Latest.GetValueOrDefault(currentView.CurrentViewType) == this;
                if (isLatest && IsShown) Restart(answer == null ? "crashed" : "hangs");
                return;
            }
        }
        catch (OperationCanceledException)
        {
            // The page is closed.
        }
        catch (Exception e)
        {
            logger.LogError(e, "[PageWatch] Could not watch the page.");
        }
    }

    private void Restart(string what)
    {
        var processes = Describe();
        logger.LogError("[PageWatch] The browser of the page {Page} {What}. {Processes}", page, what, processes);
        CrashLog.Write($"The page {page} {(what == "hangs" ? "stopped answering" : "stopped")}", processes);
        viewLocator.Restart(currentView.CurrentViewType, Stuck?.Invoke(page) ?? page);
    }

    /// <summary>
    /// What the browser processes do, for the log: a busy one is in a loop, a sleeping one waits for something.
    /// </summary>
    private static string Describe()
    {
        try
        {
            var before = GetTimes();
            Thread.Sleep(500);
            return string.Join(", ", GetTimes().Select(x => $"{x.Value.Name}: {x.Value.State}, {(before.TryGetValue(x.Key, out var old) ? (x.Value.Time - old.Time) * 2 : 0)}% busy, waits in {x.Value.Wait}, {x.Value.Memory} MB"));
        }
        catch (Exception e)
        {
            return e.Message;
        }

        static Dictionary<int, (string Name, string State, long Time, string Wait, long Memory)> GetTimes()
        {
            var result = new Dictionary<int, (string, string, long, string, long)>();
            foreach (var folder in Directory.EnumerateDirectories("/proc").Where(x => int.TryParse(Path.GetFileName(x), out _)))
            {
                try
                {
                    var name = File.ReadAllText($"{folder}/comm").Trim();
                    if (!name.StartsWith("WebKit", StringComparison.Ordinal)) continue;

                    // The name comes in brackets first, and the memory is counted in pages of 4 KB.
                    var stat = File.ReadAllText($"{folder}/stat");
                    var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
                    var memory = long.Parse(File.ReadAllText($"{folder}/statm").Split(' ')[1]) / 256;
                    result[int.Parse(Path.GetFileName(folder))] = (name, fields[0], long.Parse(fields[11]) + long.Parse(fields[12]), File.ReadAllText($"{folder}/wchan"), memory);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException)
                {
                    // It just ended.
                }
            }

            return result;
        }
    }
}
