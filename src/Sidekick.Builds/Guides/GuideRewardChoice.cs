namespace Sidekick.Builds.Guides;

/// <summary>
/// The author's pick at a campaign reward where the player can choose.
/// </summary>
public sealed record GuideRewardChoice
{
    /// <summary>Id of the reward in <see cref="Campaign.ICampaignData"/>, or null when it could not be matched.</summary>
    public string? RewardId { get; init; }

    /// <summary>Index of the picked option in the reward's options, or null when there is nothing to choose or it could not be matched.</summary>
    public int? OptionIndex { get; init; }

    /// <summary>The quest as the guide names it.</summary>
    public string QuestName { get; init; } = "";

    /// <summary>The act as the guide names it, e.g. "Act 3".</summary>
    public string? Act { get; init; }

    /// <summary>The area as the guide names it.</summary>
    public string? Area { get; init; }

    /// <summary>The picked reward as text.</summary>
    public string RewardText { get; init; } = "";
}
