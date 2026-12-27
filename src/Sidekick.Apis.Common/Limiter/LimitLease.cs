namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// Allows one request. The next one waits until this is disposed.
/// </summary>
/// <param name="requests">Lets one request through at a time.</param>
public sealed class LimitLease(SemaphoreSlim requests) : IDisposable
{
    private int isDisposed;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) == 0) requests.Release();
    }
}
