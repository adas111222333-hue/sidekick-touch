using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Picks the stage of a guide for a character, so that every part of the library means the same one.
/// </summary>
internal static class StagePicker
{
    /// <summary>The pinned stage, else the last one that starts at or below the character's level. Optional ones are only for pinning.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character.</param>
    public static (BuildStage Stage, StageReason Reason) Pick(BuildGuide guide, CharacterState character)
    {
        if (guide.Stages.Count == 1) return (guide.Stages[0], StageReason.OnlyStage);

        if (guide.FindStage(character.PinnedStageId) is { } pinned) return (pinned, StageReason.Pinned);

        return (PickByLevel(guide, character), StageReason.Level);
    }

    /// <summary>The stage for a character that pinned none.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="character">The character.</param>
    public static BuildStage PickByLevel(BuildGuide guide, CharacterState character)
    {
        // Nobody is rich because of a level.
        var steps = guide.Stages.Where(x => !x.IsOptional).ToList();
        if (steps.Count == 0) steps = guide.Stages.ToList();

        // "Act 2" means the act, whatever the level is. Only while the log says which act it is, and the campaign isn't over.
        if (character is { HighestAct: > 0, ReachedEndgame: false } && steps.FirstOrDefault(x => x.MinAct <= character.HighestAct && x.MaxAct >= character.HighestAct) is { } act) return act;

        // Stages can overlap, e.g. "Endgame" and "Endgame with the expensive gear" that both start at level 80. The first of
        // those is the one to start with. The player moves on by pinning.
        var fitting = steps.Where(x => x.MinLevel <= character.Level).ToList();
        if (fitting.Count == 0) return steps[0];

        var start = fitting.Max(x => x.MinLevel);
        return fitting.First(x => x.MinLevel == start);
    }
}
