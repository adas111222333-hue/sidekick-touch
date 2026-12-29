using System.Collections.Concurrent;
using Sidekick.Common.Exceptions;

namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// Keeps the requests to a site within the limits it tells with every answer.
/// </summary>
/// <param name="timeProvider">The clock, or null for the real one.</param>
public sealed class LimitHandler(TimeProvider? timeProvider = null)
{
    /// <summary>
    /// A request that waits longer than this looks like it hangs, and gives up soon after.
    /// </summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(65);

    /// <summary>
    /// Timers can be a bit early.
    /// </summary>
    private static readonly TimeSpan Margin = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    private readonly Lock rulesLock = new();

    private readonly SemaphoreSlim requests = new(1, 1);

    /// <summary>
    /// The policy each part of the site answered with. Loading items has other limits than searching.
    /// </summary>
    private readonly ConcurrentDictionary<string, string> policies = new();

    private ITimer? timer;

    private int shownHits;

    /// <summary>
    /// Raised when the limits or the counts changed, also when requests get too old to count.
    /// </summary>
    public event Action? OnChange;

    /// <summary>
    /// Gets the limits the site told about. Replaced instead of changed, since requests and pages go through it at the same time.
    /// </summary>
    public IReadOnlyList<LimitRule> Rules { get; private set; } = [];

    /// <summary>
    /// Gets whether the site may have other limits by now, which only its next answer tells.
    /// </summary>
    public bool MayHaveChanged { get; private set; }

    /// <summary>
    /// Called when the player signed in. The known limits stay until the next answer, so that they are never exceeded.
    /// </summary>
    public void ExpectChange()
    {
        MayHaveChanged = true;
        OnChange?.Invoke();
    }

    /// <summary>
    /// Waits until a request is allowed, and counts it.
    /// </summary>
    /// <param name="uri">Where it goes. Without it, or for a new part of the site, all of the limits count.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>Has to be disposed after the answer was handled.</returns>
    /// <exception cref="SidekickException">When it would take too long.</exception>
    public async Task<LimitLease> Lease(Uri? uri = null, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var wait = GetWait(uri);
            if (wait > LongestWait) throw new SidekickException(Explain(uri, wait));

            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait + Margin, clock, cancellationToken);
                continue;
            }

            // The request before this one can use up what was left.
            await requests.WaitAsync(cancellationToken);
            if (GetWait(uri) > TimeSpan.Zero)
            {
                requests.Release();
                continue;
            }

            if (policies.TryGetValue(GetPart(uri), out var policy))
            {
                foreach (var rule in Rules.Where(x => x.Policy == policy)) rule.Add();
                Show();
            }

            return new LimitLease(requests);
        }
    }

    /// <summary>
    /// Takes over the limits from an answer. Also for the ones that refuse, since those tell how long to wait.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="uri">Where the request went.</param>
    public void HandleResponse(HttpResponseMessage response, Uri? uri = null)
    {
        var headerRules = Read(response);
        if (headerRules.Count == 0) return;

        policies[GetPart(uri)] = headerRules[0].Policy;
        lock (rulesLock)
        {
            // The site has other limits for players who signed in. The ones from before would still hold the requests back.
            var known = Rules.Where(x => headerRules.All(y => y.Policy != x.Policy) || headerRules.Any(y => y.IsFor(x))).ToList();
            known.AddRange(headerRules.Where(x => !known.Any(x.IsFor)).Select(x => new LimitRule(x.Policy, x.Name, x.MaxHitCount, x.TimePeriod, clock)));
            Rules = known;
            MayHaveChanged = false;
        }

        foreach (var headerRule in headerRules)
        {
            Rules.FirstOrDefault(headerRule.IsFor)?.Synchronize(headerRule.CurrentHitCount, TimeSpan.FromSeconds(headerRule.Penalty));
        }

        Show();
    }

    /// <summary>
    /// Goes on with the limits from before a restart.
    /// </summary>
    /// <param name="saved">The limits as they were.</param>
    public void Restore(SavedLimits saved)
    {
        foreach (var (part, policy) in saved.Policies) policies.TryAdd(part, policy);
        lock (rulesLock)
        {
            if (Rules.Count > 0) return;

            Rules = saved.Rules.Where(x => x is { MaxHitCount: > 0, TimePeriod: > 0 }).Select(x =>
            {
                var rule = new LimitRule(x.Policy, x.Name, x.MaxHitCount, x.TimePeriod, clock);
                rule.Restore(x);
                return rule;
            }).ToList();
        }

        Show();
    }

    /// <summary>
    /// Gets everything that is needed to go on after a restart.
    /// </summary>
    public SavedLimits Save() => new(new Dictionary<string, string>(policies), Rules.Select(x => x.Save()).ToList());

    /// <summary>
    /// Gets how long a request has to wait.
    /// </summary>
    private TimeSpan GetWait(Uri? uri) => GetRules(uri).Select(x => x.GetWait()).DefaultIfEmpty(TimeSpan.Zero).Max();

    private IEnumerable<LimitRule> GetRules(Uri? uri)
    {
        var isKnown = policies.TryGetValue(GetPart(uri), out var policy);
        return Rules.Where(x => !isKnown || x.Policy == policy);
    }

    /// <summary>
    /// Says why it has to wait. Without the reason, a wait of hours looks like something is broken.
    /// </summary>
    private string Explain(Uri? uri, TimeSpan wait)
    {
        var minutes = (int)Math.Ceiling(wait.TotalMinutes);
        var time = minutes >= 90 ? $"about {Math.Round(wait.TotalHours):0} hours" : minutes == 1 ? "a minute" : $"{minutes} minutes";
        return GetRules(uri).MaxBy(x => x.GetWait()) is { BlockedUntil: null, TimePeriod: >= 3600 } rule
            ? $"The site allows {rule.MaxHitCount} requests in {rule.TimePeriod / 3600} hours, and they are used up. Try again in {time}."
            : $"The site only allows a few requests and wants a break. Try again in {time}.";
    }

    /// <summary>
    /// Gets the part of the site, like /api/trade2/search. The league or the items come after it.
    /// </summary>
    private static string GetPart(Uri? uri) => uri is not { IsAbsoluteUri: true } ? string.Empty : string.Concat(uri.Segments.Take(4)).TrimEnd('/');

    private static List<HeaderRule> Read(HttpResponseMessage response)
    {
        var result = new List<HeaderRule>();
        var policy = GetHeader("X-Rate-Limit-Policy") ?? "default";
        foreach (var name in (GetHeader("X-Rate-Limit-Rules") ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var limits = (GetHeader($"X-Rate-Limit-{name}") ?? string.Empty).Split(',');
            var states = (GetHeader($"X-Rate-Limit-{name}-State") ?? string.Empty).Split(',');
            foreach (var (limit, state) in limits.Zip(states))
            {
                // Requests, seconds and the penalty in seconds. The state has the same order, with the penalty that is still left.
                if (limit.Split(':') is [var max, var period, _]
                    && state.Split(':') is [var current, _, var left]
                    && int.TryParse(max, out var maxHitCount)
                    && maxHitCount > 0
                    && int.TryParse(period, out var timePeriod)
                    && int.TryParse(current, out var hitCount)
                    && int.TryParse(left, out var penalty))
                {
                    result.Add(new HeaderRule(policy, name, hitCount, maxHitCount, timePeriod, penalty));
                }
            }
        }

        return result;

        string? GetHeader(string key) => response.Headers.TryGetValues(key, out var values) ? values.FirstOrDefault() : null;
    }

    /// <summary>
    /// Tells the pages about new counts, and looks every second if they went down until nothing is left to count.
    /// </summary>
    private void Show()
    {
        lock (rulesLock)
        {
            timer ??= clock.CreateTimer(_ => ShowOlder(), null, Tick, Tick);
            timer.Change(Tick, Tick);
            shownHits = Rules.Sum(x => x.Used);
        }

        OnChange?.Invoke();
    }

    private void ShowOlder()
    {
        lock (rulesLock)
        {
            var hits = Rules.Sum(x => x.Used);
            if (hits == 0) timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            if (hits == shownHits) return;

            shownHits = hits;
        }

        // Never with the lock: the pages read the counts while they draw.
        OnChange?.Invoke();
    }
}
