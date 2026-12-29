using Microsoft.Extensions.Logging;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// Works through a list that needs the trade site for every entry: one after the other, within its limits, and until the player stops it or closes the page.
/// </summary>
/// <param name="pace">Waits for the limits.</param>
/// <param name="logger">The logger.</param>
public sealed class ShopRunner(TradePace pace, ILogger<ShopRunner> logger) : IDisposable
{
    /// <summary>
    /// About what one entry needs: two or three searches and as many times the items of them.
    /// </summary>
    private const int UsualRequests = 5;

    private CancellationTokenSource? source;

    /// <summary>
    /// Raised when anything here changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Whether it is working.
    /// </summary>
    public bool IsRunning { get; private set; }

    /// <summary>
    /// Whether it waits until the trade site allows more searches.
    /// </summary>
    public bool IsWaiting { get; private set; }

    /// <summary>
    /// How many entries are done.
    /// </summary>
    public int Done { get; private set; }

    /// <summary>
    /// How many entries there are.
    /// </summary>
    public int Total { get; private set; }

    /// <summary>
    /// What it looks for now, or null.
    /// </summary>
    public string? Current { get; private set; }

    /// <summary>
    /// Works through a list. Does nothing while it is still busy with another one.
    /// </summary>
    /// <param name="entries">The list.</param>
    /// <param name="getName">Gets what an entry is called.</param>
    /// <param name="action">What to do with it.</param>
    /// <param name="isFree">Whether an entry doesn't need the trade site.</param>
    /// <param name="requests">About how many requests one entry needs.</param>
    /// <typeparam name="T">The type of the entries.</typeparam>
    public async Task RunAsync<T>(IReadOnlyList<T> entries, Func<T, string> getName, Func<T, CancellationToken, Task> action, Func<T, bool>? isFree = null, int requests = UsualRequests)
    {
        if (IsRunning || entries.Count == 0) return;

        using var own = new CancellationTokenSource();
        source = own;
        IsRunning = true;
        Done = 0;
        Total = entries.Count;
        try
        {
            foreach (var entry in entries)
            {
                Current = getName(entry);
                Changed?.Invoke();
                if (isFree?.Invoke(entry) != true)
                {
                    await pace.WaitAsync(requests, ShowWaiting, own.Token);
                    IsWaiting = false;
                    Changed?.Invoke();
                }

                await action(entry, own.Token);
                Done++;
            }
        }
        catch (OperationCanceledException)
        {
            // The player stopped it. What was found so far stays.
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Shop] The list could not be finished.");
        }
        finally
        {
            source = null;
            IsRunning = false;
            IsWaiting = false;
            Current = null;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Stops the work.
    /// </summary>
    public void Stop() => source?.Cancel();

    /// <inheritdoc/>
    public void Dispose()
    {
        Changed = null;
        Stop();
    }

    private void ShowWaiting()
    {
        if (IsWaiting) return;

        IsWaiting = true;
        Changed?.Invoke();
    }
}
