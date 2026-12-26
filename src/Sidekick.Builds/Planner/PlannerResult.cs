namespace Sidekick.Builds.Planner;

/// <summary>
/// The result of writing or removing .build files.
/// </summary>
/// <param name="IsSuccess">True when it worked in at least one folder.</param>
/// <param name="Message">What to tell the player, in simple words.</param>
/// <param name="Files">The files written or removed.</param>
public sealed record PlannerResult(bool IsSuccess, string Message, IReadOnlyList<string> Files);
