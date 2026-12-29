namespace Sidekick.Builds.Advice;

/// <summary>
/// What one passive point is for. A point goes into the main tree, or it becomes a weapon set point, and then it takes one passive in each weapon set.
/// </summary>
/// <param name="Passives">One passive of the main tree, or up to one for each weapon set.</param>
/// <param name="Reason">Why it can't be taken yet, in a few words like "Level 35", or null when it can be taken now.</param>
public sealed record PassiveSpend(IReadOnlyList<PassiveAdvice> Passives, string? Reason = null)
{
    /// <summary>
    /// Whether the point goes into weapon sets, and not into the main tree.
    /// </summary>
    public bool IsForSets => Passives[0].Passive.WeaponSet > 0;

    /// <summary>
    /// Whether it needs no point of its own, because the point was already spent in the other weapon set.
    /// </summary>
    public bool IsFree { get; init; }
}
