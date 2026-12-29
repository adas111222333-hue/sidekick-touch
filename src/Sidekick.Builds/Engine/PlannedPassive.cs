namespace Sidekick.Builds.Engine;

/// <summary>
/// A passive a planned character takes with the points of weapon sets.
/// </summary>
/// <param name="Id">The number of the passive.</param>
/// <param name="Sets">The weapon sets that have it.</param>
internal sealed record PlannedPassive(int Id, IReadOnlyList<int> Sets);
