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

    /// <summary>
    /// How many requests are left for the player, who can check a price meanwhile.
    /// </summary>
    private const int UsualReserve = 4;

    /// <summary>
    /// How long it rests when there is nothing to do.
    /// </summary>
    private static readonly TimeSpan Rest = TimeSpan.FromSeconds(10);

    private CancellationTokenSource? source;

    private PaceMark? mark;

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
    /// Whether there is nothing to do right now, so that it only waits for something new.
    /// </summary>
    public bool IsResting { get; private set; }

    /// <summary>
    /// How many entries are done.
    /// </summary>
    public int Done { get; private set; }

    /// <summary>
    /// How many entries there are, or 0 when it goes on until it is stopped.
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
        if (entries.Count == 0) return;

        await RunAsync(entries.Count, async token =>
        {
            foreach (var entry in entries) await DoAsync(getName(entry), isFree?.Invoke(entry) == true ? 0 : requests + UsualReserve, x => action(entry, x), token);
        });
    }

    /// <summary>
    /// Does one thing after the other until it is stopped. Does nothing while it is still busy with something else.
    /// </summary>
    /// <param name="getNext">Gets what to do next, or null when there is nothing right now.</param>
    /// <param name="getName">Gets what it is called.</param>
    /// <param name="action">What to do with it.</param>
    /// <param name="requests">About how many requests it needs.</param>
    /// <param name="reserve">How many requests are left for everything else the player does.</param>
    /// <typeparam name="T">The type of the entries.</typeparam>
    public Task RunEndlessAsync<T>(Func<CancellationToken, Task<T?>> getNext, Func<T, string> getName, Func<T, CancellationToken, Task> action, int requests, int reserve)
        where T : class => RunAsync(0, async token =>
    {
        mark = pace.Mark();
        while (true)
        {
            var entry = await getNext(token);
            token.ThrowIfCancellationRequested();
            IsResting = entry == null;
            if (entry != null)
            {
                await DoAsync(getName(entry), requests + reserve, x => action(entry, x), token, isEndless: true);
                continue;
            }

            Current = null;
            Changed?.Invoke();
            await Task.Delay(Rest, token);
        }
    });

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

    private async Task DoAsync(string name, int requests, Func<CancellationToken, Task> action, CancellationToken cancellationToken, bool isEndless = false)
    {
        Current = name;
        Changed?.Invoke();
        if (isEndless)
        {
            await pace.WaitForShareAsync(mark ?? pace.Mark(), ShowWaiting, cancellationToken);
            mark = pace.Mark();
        }

        if (requests > 0)
        {
            await pace.WaitAsync(requests, ShowWaiting, cancellationToken, isWork: true);
            IsWaiting = false;
            Changed?.Invoke();
        }

        await action(cancellationToken);
        Done++;
    }

    private async Task RunAsync(int total, Func<CancellationToken, Task> work)
    {
        if (IsRunning) return;

        using var own = new CancellationTokenSource();
        source = own;
        IsRunning = true;
        Done = 0;
        Total = total;
        try
        {
            await work(own.Token);
        }
        catch (OperationCanceledException)
        {
            // The player stopped it. What was found so far stays.
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Shop] The work could not be finished.");
        }
        finally
        {
            source = null;
            IsRunning = false;
            IsWaiting = false;
            IsResting = false;
            Current = null;
            Changed?.Invoke();
        }
    }

    private void ShowWaiting()
    {
        if (IsWaiting) return;

        IsWaiting = true;
        Changed?.Invoke();
    }
}
