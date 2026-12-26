namespace Sidekick.Builds.Campaign;

/// <summary>
/// A permanent bonus of the campaign that is easy to miss.
/// </summary>
public sealed record CampaignReward
{
    /// <summary>Stable id, e.g. "a1-freythorn-spirit".</summary>
    public string Id { get; init; } = "";

    /// <summary>The act, or 0 for the endgame.</summary>
    public int Act { get; init; }

    /// <summary>The area where it is done.</summary>
    public string AreaName { get; init; } = "";

    /// <summary>Ids of the areas in the game's log where the player should be reminded.</summary>
    public IReadOnlyList<string> AreaIds { get; init; } = [];

    /// <summary>The area level.</summary>
    public int AreaLevel { get; init; }

    /// <summary>What to do, in one short sentence.</summary>
    public string Task { get; init; } = "";

    /// <summary>What it gives, in short words. For a choice, a summary of it.</summary>
    public string Reward { get; init; } = "";

    /// <summary>The reward as numbers. Zero for a choice, see <see cref="Options"/>.</summary>
    public RewardValues Values { get; init; } = new();

    /// <summary>The choices, or empty when there is nothing to choose.</summary>
    public IReadOnlyList<RewardOption> Options { get; init; } = [];

    /// <summary>True when the choice can be changed later.</summary>
    public bool CanChangeLater { get; init; }

    /// <summary>True when it isn't a stat, but still worth it (e.g. a crafting bench or a guaranteed gem).</summary>
    public bool IsOptional { get; init; }

    /// <summary>True when sources disagree about this reward, so the UI can word it carefully. <see cref="Hint"/> says what is not certain.</summary>
    public bool IsUncertain { get; init; }

    /// <summary>
    /// The text id the game uses for the reward in its passive tree, or null. Only used to recognize the reward in an import or the log.
    /// </summary>
    public string? PassiveId { get; init; }

    /// <summary>An extra hint, e.g. how to make the boss appear.</summary>
    public string? Hint { get; init; }

    /// <summary>The reward with the chosen option.</summary>
    /// <param name="optionIndex">Index of the option, ignored when there is no choice.</param>
    public RewardValues GetValues(int? optionIndex) => Options.Count == 0 ? Values : optionIndex is { } index && index >= 0 && index < Options.Count ? Options[index].Values : new RewardValues();
}
