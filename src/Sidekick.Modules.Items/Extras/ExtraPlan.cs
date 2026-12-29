namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// The best runes and the best anoint for a character.
/// </summary>
/// <param name="Picks">What to use. One entry for each kind of rune in each item, and at most one anoint.</param>
/// <param name="OtherAnoints">Other passives that are nearly as good, the best first.</param>
public sealed record ExtraPlan(IReadOnlyList<ExtraPick> Picks, IReadOnlyList<ExtraPick> OtherAnoints)
{
    /// <summary>
    /// Gets what everything costs in Exalted Orbs, as far as that is known.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double Price => Picks.Sum(x => x.Price ?? 0);
}
