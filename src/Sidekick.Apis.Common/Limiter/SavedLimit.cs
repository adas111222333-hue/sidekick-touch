namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// One limit with the requests that still count.
/// </summary>
/// <param name="Policy">What the limit is for.</param>
/// <param name="Name">Who is counted.</param>
/// <param name="MaxHitCount">How many requests are allowed.</param>
/// <param name="TimePeriod">In how many seconds.</param>
/// <param name="BlockedUntil">Until when the site refuses everything, in seconds since 1970, or null.</param>
/// <param name="Hits">When the requests were made, in seconds since 1970, the oldest first.</param>
public sealed record SavedLimit(string Policy, string Name, int MaxHitCount, int TimePeriod, long? BlockedUntil, IReadOnlyList<long> Hits);
