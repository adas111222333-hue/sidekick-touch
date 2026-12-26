namespace Sidekick.Builds.Guides;

/// <summary>
/// Where a guide was imported from.
/// </summary>
public enum GuideSource
{
    /// <summary>Not known.</summary>
    Unknown,

    /// <summary>A build guide page on Mobalytics.</summary>
    Mobalytics,

    /// <summary>One or more .build files of the game's own Build Planner.</summary>
    BuildFile,

    /// <summary>A Path of Building 2 code, or a link to one.</summary>
    PathOfBuilding,
}
