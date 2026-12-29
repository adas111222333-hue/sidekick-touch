using Sidekick.Apis.Common.Limiter;
using Sidekick.Apis.Poe.Trade.Clients;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// Waits until the trade site allows more searches. The client of the trade site waits as well, but its requests give up after a while, and some limits
/// last for minutes or hours. So work with many searches waits here, where the player can see and stop it.
/// </summary>
/// <param name="limits">Counts what was asked for.</param>
/// <param name="timeProvider">The clock, or null for the real one.</param>
public sealed class TradePace(ApiLimiterProvider limits, TimeProvider? timeProvider = null)
{
    /// <summary>
    /// Limits that end sooner than this are left to the client.
    /// </summary>
    private const int LongPeriod = 30;

    /// <summary>
    /// The trade site also counts for hours: 600 searches and 1000 pages of items in six of them.
    /// </summary>
    private const int LongestPeriod = 3600;

    /// <summary>
    /// How much of the longest limits stays for the player, whatever else is going on. Nobody should have to wait for hours to check one price.
    /// </summary>
    private const double PlayerShare = 0.12;

    /// <summary>
    /// How much of the longest limits may be used by work that never ends.
    /// </summary>
    private const double EndlessShare = 0.6;

    /// <summary>
    /// In which part of the period endless work would use up what is left for it, if it went on like now. It gets slower the less there is, so it starts
    /// quickly and never stops completely.
    /// </summary>
    private const double Horizon = 1 / 3d;

    private static readonly TimeSpan Step = TimeSpan.FromSeconds(1);

    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    /// <summary>
    /// Whether there is room for more requests now.
    /// </summary>
    /// <param name="requests">How many are needed.</param>
    /// <param name="isWork">Whether it is for a long list, which has to leave something for the player.</param>
    public bool HasRoom(int requests, bool isWork = false)
    {
        var handler = limits.Get(TradeApiHandler.ClientName);

        // One answer is enough to know the limits after signing in, so it doesn't wait for more room than that.
        if (handler.MayHaveChanged) requests = 1;

        return handler.Rules
            .Where(x => x.TimePeriod > LongPeriod)
            .All(x => x.MaxHitCount - x.CurrentHitCount >= (isWork && x.TimePeriod >= LongestPeriod ? Math.Max(requests, x.MaxHitCount * PlayerShare) : Math.Min(requests, x.MaxHitCount)));
    }

    /// <summary>
    /// Waits until there is room.
    /// </summary>
    /// <param name="requests">How many requests are needed.</param>
    /// <param name="onWaiting">Called every second while it waits.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <param name="isWork">Whether it is for a long list, which has to leave something for the player.</param>
    public async Task WaitAsync(int requests, Action? onWaiting = null, CancellationToken cancellationToken = default, bool isWork = false)
    {
        while (!HasRoom(requests, isWork))
        {
            onWaiting?.Invoke();
            await Task.Delay(Step, cancellationToken);
        }
    }

    /// <summary>
    /// Remembers what is used of the longest limits now.
    /// </summary>
    public PaceMark Mark() => new(clock.GetUtcNow(), GetLongest().ToDictionary(x => x.ToString(), x => x.CurrentHitCount));

    /// <summary>
    /// Waits until endless work may go on without taking the longest limits away from the player.
    /// </summary>
    /// <param name="last">What was used before the last step.</param>
    /// <param name="onWaiting">Called every second while it waits.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    public async Task WaitForShareAsync(PaceMark last, Action? onWaiting = null, CancellationToken cancellationToken = default)
    {
        // What the step used is known now. Later on, old requests stop counting.
        var used = GetLongest().ToDictionary(x => x.ToString(), x => Math.Max(0, x.CurrentHitCount - last.Used.GetValueOrDefault(x.ToString(), x.CurrentHitCount)));
        while (!HasShare(last.At, used))
        {
            onWaiting?.Invoke();
            await Task.Delay(Step, cancellationToken);
        }
    }

    private bool HasShare(DateTimeOffset since, Dictionary<string, int> used) => GetLongest().All(rule =>
    {
        var left = (rule.MaxHitCount * EndlessShare) - rule.CurrentHitCount;
        return left >= 1 && (clock.GetUtcNow() - since).TotalSeconds >= used.GetValueOrDefault(rule.ToString()) * rule.TimePeriod * Horizon / left;
    });

    private IEnumerable<LimitRule> GetLongest() => limits.Get(TradeApiHandler.ClientName).Rules.Where(x => x.TimePeriod >= LongestPeriod);
}
