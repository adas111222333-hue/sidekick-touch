namespace Sidekick.Builds.Guides;

/// <summary>
/// What part of the game a stage is for.
/// </summary>
public enum StageKind
{
    /// <summary>The guide doesn't say.</summary>
    Unknown,

    /// <summary>The campaign.</summary>
    Campaign,

    /// <summary>First maps with cheap gear.</summary>
    EarlyEndgame,

    /// <summary>The finished build.</summary>
    Endgame,
}
