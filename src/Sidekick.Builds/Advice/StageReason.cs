namespace Sidekick.Builds.Advice;

/// <summary>
/// Why a stage is the current one.
/// </summary>
public enum StageReason
{
    /// <summary>It fits the character's level.</summary>
    Level,

    /// <summary>The guide has only one stage.</summary>
    OnlyStage,

    /// <summary>The player pinned it.</summary>
    Pinned,
}
