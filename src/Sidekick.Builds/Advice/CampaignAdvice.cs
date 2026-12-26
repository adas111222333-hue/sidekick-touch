namespace Sidekick.Builds.Advice;

/// <summary>
/// The campaign checklist of the character.
/// </summary>
public sealed record CampaignAdvice
{
    /// <summary>The act the character is in, 0 in the endgame or when unknown.</summary>
    public int Act { get; init; }

    /// <summary>All permanent rewards in the order they are met.</summary>
    public IReadOnlyList<CampaignRewardAdvice> Rewards { get; init; } = [];

    /// <summary>The ascendancy trials.</summary>
    public IReadOnlyList<TrialAdvice> Trials { get; init; } = [];

    /// <summary>How many rewards are done.</summary>
    public int Done { get; init; }

    /// <summary>Rewards that are not ticked, in areas the character has already passed.</summary>
    public int Missed { get; init; }
}
