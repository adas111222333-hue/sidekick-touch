namespace Sidekick.Modules.Items.ItemInfo;

/// <summary>
/// A prefix, a suffix or a mod of a unique, as the detailed text of an item describes it.
/// </summary>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its name, like "Cheetah's". Empty for uniques.</param>
/// <param name="Tier">Its tier, 1 is the best. Null when the game doesn't say it, like for crafted mods.</param>
/// <param name="Origin">How it got there when that is special: "Crafted", "Desecrated" or "Fractured". Null otherwise.</param>
/// <param name="Lines">Its stats, with the ranges as the game writes them.</param>
/// <param name="Rolls">Its numbers that have a range.</param>
public sealed record ItemAffix(AffixKind Kind, string Name, int? Tier, string? Origin, IReadOnlyList<string> Lines, IReadOnlyList<AffixRoll> Rolls)
{
    /// <summary>
    /// Gets how good its rolls are, from 0 to 1, or null when that isn't known.
    /// </summary>
    public double? Quality => Rolls.Select(x => x.Quality).OfType<double>().ToList() is { Count: > 0 } known ? known.Average() : null;
}
