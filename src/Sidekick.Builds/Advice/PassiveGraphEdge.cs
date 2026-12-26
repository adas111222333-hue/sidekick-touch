namespace Sidekick.Builds.Advice;

/// <summary>
/// A line in a <see cref="PassiveGraph"/>.
/// </summary>
/// <param name="From">Number of the first passive.</param>
/// <param name="To">Number of the second passive.</param>
/// <param name="State">The state of the end that is further away from being done.</param>
/// <param name="WeaponSet">0 for both weapon sets, or the weapon set.</param>
public sealed record PassiveGraphEdge(int From, int To, AdviceState State, int WeaponSet);
