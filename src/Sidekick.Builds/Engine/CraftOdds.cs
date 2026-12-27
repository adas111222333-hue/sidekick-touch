namespace Sidekick.Builds.Engine;

/// <summary>
/// Works out how likely orbs add something good to a rare item. The game keeps the real odds a secret, so everything that can come is taken as equally
/// likely. In truth the best rolls of damage are rarer than that.
/// </summary>
public static class CraftOdds
{
    /// <summary>
    /// The orbs that add a modifier, with the lowest level a modifier must have.
    /// </summary>
    private static readonly (string Name, int Level)[] Orbs = [("Exalted Orb", 0), ("Greater Exalted Orb", 35), ("Perfect Exalted Orb", 50)];

    private const string PrefixOmen = "Omen of Sinistral Exaltation";

    private const string SuffixOmen = "Omen of Dextral Exaltation";

    /// <summary>
    /// Everything that is needed for the ways, to look up the prices.
    /// </summary>
    public static IReadOnlyList<string> Currencies { get; } = [.. Orbs.Select(x => x.Name), PrefixOmen, SuffixOmen];

    /// <summary>
    /// Gets all ways to add a modifier to an item.
    /// </summary>
    /// <param name="options">What can be added.</param>
    /// <param name="isGood">Says which modifiers the player wants.</param>
    /// <returns>The ways that can add something good. Empty for an item without room.</returns>
    public static IReadOnlyList<CraftWay> GetWays(CraftOptions options, Func<CraftModifier, bool> isGood)
    {
        var result = new List<CraftWay>();
        var hasBoth = options is { OpenPrefixes: > 0, OpenSuffixes: > 0 };
        foreach (var (name, level) in Orbs)
        {
            var possible = options.Modifiers.Where(x => x.Level >= level && (x.IsPrefix ? options.OpenPrefixes : options.OpenSuffixes) > 0).ToList();
            Add(null, possible, options.OpenPrefixes + options.OpenSuffixes);

            // With room on one side only, an orb can't choose the other.
            if (!hasBoth) continue;

            Add(PrefixOmen, possible.Where(x => x.IsPrefix).ToList(), options.OpenPrefixes);
            Add(SuffixOmen, possible.Where(x => !x.IsPrefix).ToList(), options.OpenSuffixes);

            void Add(string? omen, List<CraftModifier> pool, int tries)
            {
                var good = pool.Where(isGood).ToList();
                if (good.Count == 0) return;

                var gains = good.Where(x => x.Change != null).Select(x => x.Change!.Worth).ToList();
                result.Add(new CraftWay(name, omen, good.Count / (double)pool.Count, gains.Count > 0 ? gains.Average() : null, tries));
            }
        }

        return result;
    }

    /// <summary>
    /// Gets the way that costs the least for each good modifier.
    /// </summary>
    /// <param name="ways">The ways.</param>
    /// <param name="prices">The prices of the currencies by their names.</param>
    /// <returns>The way, what one try costs, and what a good modifier costs on average. Null when no price is known.</returns>
    public static (CraftWay Way, decimal Try, decimal Hit)? GetCheapest(IReadOnlyList<CraftWay> ways, IReadOnlyDictionary<string, decimal> prices) => ways
        .Select(x => (Way: x, Try: GetPrice(x, prices)))
        .Where(x => x.Try != null)
        .Select(x => (x.Way, x.Try!.Value, Hit: x.Try.Value / (decimal)x.Way.Chance))
        .OrderBy(x => x.Hit)
        .Select(x => ((CraftWay, decimal, decimal)?)x)
        .FirstOrDefault();

    /// <summary>
    /// Gets what one try costs, or null when that isn't known.
    /// </summary>
    /// <param name="way">The way.</param>
    /// <param name="prices">The prices of the currencies by their names.</param>
    public static decimal? GetPrice(CraftWay way, IReadOnlyDictionary<string, decimal> prices)
    {
        if (!prices.TryGetValue(way.Orb, out var orb)) return null;
        if (way.Omen == null) return orb;
        return prices.TryGetValue(way.Omen, out var omen) ? orb + omen : null;
    }
}
