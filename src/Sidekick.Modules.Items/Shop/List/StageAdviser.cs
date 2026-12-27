using Sidekick.Builds;
using Sidekick.Builds.Advice;

namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// Gets the advice for any stage of the followed guide, to see what a later one would cost without changing the followed one.
/// </summary>
/// <param name="session">The followed build and the character.</param>
/// <param name="advisor">Works out the advice.</param>
public sealed class StageAdviser(IBuildSession session, IBuildAdvisor advisor)
{
    private Known? last;

    /// <summary>
    /// Gets the advice for a stage.
    /// </summary>
    /// <param name="stageId">The stage, or null for the one of the character.</param>
    /// <returns>The advice, or null when no build is followed. Its character has at least the level the stage is for. A stage the guide doesn't have any more counts as the one of the character.</returns>
    public async Task<BuildAdvice?> GetAsync(string? stageId)
    {
        if (session.Advice is not { } current || stageId == null || stageId == current.Stage.Id || current.Guide.FindStage(stageId) is not { } stage) return session.Advice;
        if (last is { } known && known.Source == current && known.StageId == stageId) return known.Advice;

        // The character is as far as the stage needs it, or everything in it would only say that it comes later.
        var character = current.Character with
        {
            PinnedStageId = stage.Id,
            Level = Math.Max(current.Character.Level, stage.MinLevel),
        };
        var advice = await Task.Run(() => advisor.GetAdvice(current.Guide, character));
        last = new Known(current, stageId, advice);
        return advice;
    }

    private sealed record Known(BuildAdvice Source, string StageId, BuildAdvice Advice);
}
