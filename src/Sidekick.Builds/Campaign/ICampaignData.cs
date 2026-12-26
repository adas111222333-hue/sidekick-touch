namespace Sidekick.Builds.Campaign;

/// <summary>
/// What the campaign gives forever, the areas, the ascendancy trials and the resistance penalty, checked by hand for the game version.
/// </summary>
public interface ICampaignData
{
    /// <summary>The game version the data was checked for, e.g. "1.0".</summary>
    string GameVersion { get; }

    /// <summary>All permanent rewards in the order they are met.</summary>
    IReadOnlyList<CampaignReward> Rewards { get; }

    /// <summary>All ascendancy trials.</summary>
    IReadOnlyList<AscendancyTrial> Trials { get; }

    /// <summary>When the campaign takes resistances away, in order. Empty when it doesn't.</summary>
    IReadOnlyList<ResistancePenalty> ResistancePenalties { get; }

    /// <summary>The acts with their usual character levels.</summary>
    IReadOnlyList<CampaignAct> Acts { get; }

    /// <summary>All known areas of the campaign and the endgame.</summary>
    IReadOnlyList<CampaignArea> Areas { get; }

    /// <summary>Finds an area by the id in the game's log, e.g. "G1_4", ignoring case.</summary>
    /// <param name="areaId">The id.</param>
    CampaignArea? FindArea(string? areaId);

    /// <summary>Finds an area by its English name.</summary>
    /// <param name="name">The name.</param>
    CampaignArea? FindAreaByName(string? name);

    /// <summary>Finds a reward by its id.</summary>
    /// <param name="rewardId">The id.</param>
    CampaignReward? FindReward(string? rewardId);
}
