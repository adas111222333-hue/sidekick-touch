namespace Sidekick.Builds.Data;

/// <summary>
/// What rare items of a class can have of a stat, as the trade site counts it: "Adds 10 to 20" is 15, and "20% reduced" is -20 when the site only has the "increased" text.
/// For such stats below zero <see cref="Good"/> is the smaller number.
/// </summary>
/// <param name="Lowest">The lowest value.</param>
/// <param name="Highest">The highest value, with the mods that can add to the same stat together on one item, like the two for physical damage on weapons.</param>
/// <param name="Good">What a good item for sale has: the middle of the tier two thirds up of those a character of this level can wear.</param>
/// <param name="Decent">What a usable item has: the same, but one third to half up.</param>
/// <param name="IsRare">
/// Only essences, mods that come with a second stat, or a few odd bases give it. Few items have it, so a search that insists on it finds little.
/// </param>
public sealed record StatRange(double Lowest, double Highest, double Good, double Decent, bool IsRare)
{
    /// <summary>The most a single mod can give, without its sign. That is what players call a top roll.</summary>
    public double Top { get; init; } = Math.Abs(Highest);
}
