using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Picks the stage of a guide for a character, so that every part of the library means the same one.
/// </summary>
internal static class StagePicker
{
    /// <summary>The pinned stage, else the last one that starts at or below the character's level.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character.</param>
    public static (BuildStage Stage, StageReason Reason) Pick(BuildGuide guide, CharacterState character)
    {
        if (guide.Stages.Count == 1) return (guide.Stages[0], StageReason.OnlyStage);

        if (guide.FindStage(character.PinnedStageId) is { } pinned) return (pinned, StageReason.Pinned);

        // "Act 2" means the act, whatever the level is. Only while the log says which act it is, and the campaign isn't over.
        if (character is { HighestAct: > 0, ReachedEndgame: false } && guide.Stages.FirstOrDefault(x => x.MinAct <= character.HighestAct && x.MaxAct >= character.HighestAct) is { } act) return (act, StageReason.Level);

        // Stages can overlap, e.g. "Endgame" and "Endgame with the expensive gear" that both start at level 80. The first of
        // those is the one to start with. The player moves on by pinning.
        var fitting = guide.Stages.Where(x => x.MinLevel <= character.Level).ToList();
        if (fitting.Count == 0) return (guide.Stages[0], StageReason.Level);

        var start = fitting.Max(x => x.MinLevel);
        return (fitting.First(x => x.MinLevel == start), StageReason.Level);
    }
}
