namespace Sidekick.Builds.Engine;

/// <summary>
/// A way to add a modifier to a rare item.
/// </summary>
/// <param name="Orb">The name of the orb.</param>
/// <param name="Omen">The name of the omen that chooses the side, or null.</param>
/// <param name="Chance">How likely one orb adds something good, from 0 to 1.</param>
/// <param name="Gain">What something good brings on average, as <see cref="NumbersChange.Worth"/>. Null when it isn't known.</param>
/// <param name="Tries">How many orbs have room on the item.</param>
public sealed record CraftWay(string Orb, string? Omen, double Chance, double? Gain, int Tries)
{
    /// <summary>
    /// How likely at least one of the orbs that have room adds something good. A little less in truth, as no modifier comes twice.
    /// </summary>
    public double ChanceOfAny => 1 - Math.Pow(1 - Chance, Tries);
}
