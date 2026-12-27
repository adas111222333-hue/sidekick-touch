using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Import;
using Sidekick.Modules.Builds.Characters;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Gets a build from the player's own browser, for sites that don't accept the browser in the app. The player downloads the build or
/// saves the page there, and it is followed as soon as the file is in the download folder. Nothing here talks to the site.
/// </summary>
/// <param name="browser">Opens the player's browser.</param>
/// <param name="follower">Follows the build.</param>
/// <param name="screens">Comes back afterwards, where that is possible.</param>
/// <param name="logger">The logger.</param>
public sealed class GuidePageWatcher(OutsideBrowser browser, GuideFollower follower, IEnumerable<IPlayerScreen> screens, ILogger<GuidePageWatcher> logger) : IDisposable
{
    private const string ResultPage = "/build/next";

    private static readonly string[] FileTypes = [".build", ".zip", ".html", ".htm"];

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(20);

    private CancellationTokenSource? waiting;

    private Uri? page;

    /// <summary>
    /// Raised when waiting starts or ends, or when a file was no build.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets a value indicating whether a file is awaited.
    /// </summary>
    public bool IsWaiting => waiting != null;

    /// <summary>
    /// Gets what happened with the last file, or null.
    /// </summary>
    public FollowResult? Result { get; private set; }

    /// <summary>
    /// Opens a page in the player's browser and waits for the build.
    /// </summary>
    /// <param name="address">The page.</param>
    public async Task StartAsync(string address)
    {
        Stop();
        var cancellation = new CancellationTokenSource();
        waiting = cancellation;
        Result = null;
        page = new Uri(address);
        Changed?.Invoke();
        _ = WaitAsync(DateTime.UtcNow, cancellation);
        await OpenAsync();
    }

    /// <summary>
    /// Opens the page again.
    /// </summary>
    public Task OpenAsync() => page == null ? Task.CompletedTask : browser.OpenAsync(page);

    /// <summary>
    /// Stops waiting.
    /// </summary>
    public void Stop()
    {
        if (waiting is not { } cancellation) return;

        waiting = null;
        cancellation.Cancel();
        Changed?.Invoke();
    }

    /// <inheritdoc/>
    public void Dispose() => waiting?.Cancel();

    private async Task WaitAsync(DateTime start, CancellationTokenSource cancellation)
    {
        // The size at the last look, because a file is there before all of it is written.
        var sizes = new Dictionary<string, long>();
        var done = new HashSet<(string, long)>();
        var watch = Stopwatch.StartNew();
        try
        {
            while (watch.Elapsed < Patience)
            {
                await Task.Delay(CheckInterval, cancellation.Token);
                foreach (var file in GetNewFiles(start))
                {
                    var isComplete = file.Length > 0 && sizes.GetValueOrDefault(file.FullName) == file.Length;
                    sizes[file.FullName] = file.Length;
                    if (!isComplete || !done.Add((file.FullName, file.Length))) continue;

                    var result = await follower.FollowFilesAsync([file.FullName]);
                    if (cancellation.IsCancellationRequested) return;

                    Result = result;
                    logger.LogInformation("[Builds] A downloaded build was read: {Message}", result?.Message);
                    if (result is not { IsSuccess: true })
                    {
                        // It may be something else the player downloaded.
                        Changed?.Invoke();
                        continue;
                    }

                    Stop();
                    screens.FirstOrDefault()?.ComeBack(ResultPage);
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Builds] Could not wait for a downloaded build.");
        }

        if (waiting == cancellation) Stop();
    }

    private static List<FileInfo> GetNewFiles(DateTime start)
    {
        try
        {
            return new DirectoryInfo(Downloads.Folder).EnumerateFiles()
                .Where(x => x.LastWriteTimeUtc >= start && FileTypes.Contains(x.Extension, StringComparer.OrdinalIgnoreCase))
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
