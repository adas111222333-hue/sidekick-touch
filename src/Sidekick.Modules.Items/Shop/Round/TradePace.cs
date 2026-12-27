using Sidekick.Apis.Common.Limiter;
using Sidekick.Apis.Poe.Trade.Clients;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// Waits until the trade site allows more searches. The client of the trade site waits as well, but its requests give up after a while, and the longest
/// limit lasts five minutes. So work with many searches waits here, where the player can see and stop it.
/// </summary>
/// <param name="limits">Counts what was asked for.</param>
public sealed class TradePace(ApiLimiterProvider limits)
{
    /// <summary>
    /// Limits that end sooner than this are left to the client.
    /// </summary>
    private const int LongPeriod = 30;

    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Whether there is room for more requests now.
    /// </summary>
    /// <param name="requests">How many are needed.</param>
    public bool HasRoom(int requests)
    {
        var handler = limits.Get(TradeApiHandler.ClientName);

        // One answer is enough to know the limits after signing in, so it doesn't wait for more room than that.
        if (handler.MayHaveChanged) requests = 1;

        return handler.Rules
            .Where(x => x.TimePeriod > LongPeriod)
            .All(x => x.MaxHitCount - x.CurrentHitCount >= Math.Min(requests, x.MaxHitCount));
    }

    /// <summary>
    /// Waits until there is room.
    /// </summary>
    /// <param name="requests">How many requests are needed.</param>
    /// <param name="onWaiting">Called every second while it waits.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    public async Task WaitAsync(int requests, Action? onWaiting = null, CancellationToken cancellationToken = default)
    {
        while (!HasRoom(requests))
        {
            onWaiting?.Invoke();
            await Task.Delay(Step, cancellationToken);
        }
    }
}
