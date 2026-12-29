namespace Sidekick.Builds.Engine;

/// <summary>
/// Something a planned character got from a quest.
/// </summary>
/// <param name="Id">The text id of the reward in the passive tree.</param>
/// <param name="Option">The number of the choice, 0 when there is none.</param>
internal sealed record PlannedReward(string Id, int Option);
