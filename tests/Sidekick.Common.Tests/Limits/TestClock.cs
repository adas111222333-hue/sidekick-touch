namespace Sidekick.Common.Tests.Limits;

/// <summary>
/// A clock that only goes on when the test says so.
/// </summary>
internal sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = new(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => now;

    /// <summary>
    /// Waiting is over at once, and takes the clock with it.
    /// </summary>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        // The one that updates the pages repeats, and isn't needed here.
        if (period != Timeout.InfiniteTimeSpan) return System.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        Pass(dueTime);
        return System.CreateTimer(callback, state, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
    }

    public void Pass(TimeSpan time) => now += time;
}
