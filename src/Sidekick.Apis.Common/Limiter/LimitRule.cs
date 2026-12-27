namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// One limit of a site, like 30 searches in 5 minutes. It remembers when each request was made, so the count goes down by itself as they get old. The
/// answers of the site correct it, since other programs and browsers on the same connection count as well.
/// </summary>
/// <param name="policy">What the limit is for, like searches.</param>
/// <param name="name">Who is counted: the connection or the account.</param>
/// <param name="maxHitCount">How many requests are allowed.</param>
/// <param name="timePeriod">In how many seconds.</param>
/// <param name="timeProvider">The clock.</param>
public class LimitRule(string policy, string name, int maxHitCount, int timePeriod, TimeProvider timeProvider)
{
    private readonly Lock hitsLock = new();

    /// <summary>
    /// When the requests that still count were made, the oldest first.
    /// </summary>
    private readonly List<DateTimeOffset> hits = [];

    private DateTimeOffset blockedUntil = DateTimeOffset.MinValue;

    public string Policy { get; } = policy;

    public string Name { get; } = name;

    public int MaxHitCount { get; } = maxHitCount;

    public int TimePeriod { get; } = timePeriod;

    /// <summary>
    /// Gets how many requests count right now. All of them, while the site wants a break.
    /// </summary>
    public int CurrentHitCount
    {
        get
        {
            lock (hitsLock)
            {
                return BlockedUntil != null ? MaxHitCount : CountHits();
            }
        }
    }

    /// <summary>
    /// Gets until when the site refuses everything, because there were too many requests. Null when it doesn't.
    /// </summary>
    public DateTimeOffset? BlockedUntil
    {
        get
        {
            lock (hitsLock)
            {
                return blockedUntil > timeProvider.GetUtcNow() ? blockedUntil : null;
            }
        }
    }

    public int Used => Math.Clamp(CurrentHitCount, 0, MaxHitCount);

    public double Ratio => Used / (double)MaxHitCount;

    /// <summary>
    /// Gets how long it takes until one more request is allowed.
    /// </summary>
    public TimeSpan GetWait()
    {
        lock (hitsLock)
        {
            var now = timeProvider.GetUtcNow();
            if (blockedUntil > now) return blockedUntil - now;
            if (CountHits() < MaxHitCount) return TimeSpan.Zero;

            // Once this one is too old, there is room again.
            return hits[^MaxHitCount] + TimeSpan.FromSeconds(TimePeriod) - now;
        }
    }

    /// <summary>
    /// Counts a request that is made now.
    /// </summary>
    public void Add()
    {
        lock (hitsLock)
        {
            hits.Add(timeProvider.GetUtcNow());
        }
    }

    /// <summary>
    /// Takes over what the site said with an answer.
    /// </summary>
    /// <param name="hitCount">How many requests it counts, with the one it just answered.</param>
    /// <param name="penalty">How long it wants a break.</param>
    public void Synchronize(int hitCount, TimeSpan penalty)
    {
        lock (hitsLock)
        {
            var now = timeProvider.GetUtcNow();
            if (penalty > TimeSpan.Zero) blockedUntil = now + penalty;

            CountHits();
            if (hits.Count > hitCount) hits.RemoveRange(0, hits.Count - Math.Max(0, hitCount));

            // The site counted the last one when it arrived there, which is later than it was sent.
            if (hits.Count > 0) hits[^1] = now;

            // Nobody knows how old the ones from elsewhere are.
            while (hits.Count < hitCount) hits.Add(now);
        }
    }

    public override string ToString()
    {
        return $"{Name} - {Policy} - {MaxHitCount} in {TimePeriod} seconds";
    }

    /// <summary>
    /// Forgets the requests that are too old, and counts the others.
    /// </summary>
    private int CountHits()
    {
        var oldest = timeProvider.GetUtcNow() - TimeSpan.FromSeconds(TimePeriod);
        hits.RemoveAll(x => x <= oldest);
        return hits.Count;
    }
}
