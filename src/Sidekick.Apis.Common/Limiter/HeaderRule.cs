namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// A limit as the site describes it in an answer.
/// </summary>
/// <param name="Policy">What the limit is for.</param>
/// <param name="Name">Who is counted.</param>
/// <param name="CurrentHitCount">How many requests the site counts now.</param>
/// <param name="MaxHitCount">How many it allows.</param>
/// <param name="TimePeriod">In how many seconds.</param>
/// <param name="Penalty">For how many seconds it refuses everything from now on.</param>
internal sealed record HeaderRule(string Policy, string Name, int CurrentHitCount, int MaxHitCount, int TimePeriod, int Penalty)
{
    /// <summary>
    /// Whether this is about the same limit.
    /// </summary>
    /// <param name="rule">A known limit.</param>
    public bool IsFor(LimitRule rule) => rule.Name == Name && rule.Policy == Policy && rule.TimePeriod == TimePeriod && rule.MaxHitCount == MaxHitCount;
}
