using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Items;

/// <summary>
/// Compares the stats of an item with the stats a guide asks for.
/// </summary>
internal static class ItemScore
{
    /// <summary>A must have counts this much more than any other stat.</summary>
    private const double RequiredWeight = 1.5;

    /// <summary>Guides list the most important stat first. Each following one counts a bit less.</summary>
    private const double WeightStep = 0.15;

    /// <summary>How much of a stat's points are for having it at all. The rest is for a good number.</summary>
    private const double PointsForAny = 0.5;

    /// <summary>Looks for every wanted stat on an item.</summary>
    /// <param name="wanted">The wanted stats, the most important first.</param>
    /// <param name="item">The item.</param>
    /// <param name="level">The character's level.</param>
    /// <returns>Points from 0 to 100, and the stats with those the item has first.</returns>
    public static (int Score, IReadOnlyList<StatMatch> Stats) Rate(IReadOnlyList<WantedStat> wanted, CopiedItem item, int level)
    {
        if (wanted.Count == 0) return (0, []);

        var lines = item.Stats.Select(x => new StatText(x)).ToList();
        var matches = new List<StatMatch>();
        double points = 0;
        double possible = 0;
        for (var i = 0; i < wanted.Count; i++)
        {
            var match = Match(wanted[i], item, lines, level);
            var weight = (wanted[i].IsRequired ? RequiredWeight : 1) / (1 + (i * WeightStep));
            possible += weight;
            if (match.IsMatch) points += weight * (PointsForAny + ((1 - PointsForAny) * match.Share));
            matches.Add(match);
        }

        return ((int)Math.Round(100 * points / possible), matches.OrderByDescending(x => x.IsMatch).ToList());
    }

    private static StatMatch Match(WantedStat wanted, CopiedItem item, List<StatText> lines, int level)
    {
        var stat = new StatText(wanted.Text);
        var found = lines.Where(stat.IsGivenBy).ToList();

        // Rings can have the same resistance twice, as the implicit and as a normal stat.
        double? value = found.Any(x => x.Value != null) ? found.Sum(x => x.Value ?? 0) : null;
        var text = found.FirstOrDefault()?.Text ?? GetProperty(stat, item, ref value);
        if (text == null) return new StatMatch(wanted, null, null, 0);

        // The numbers in a guide are for the end of the game. Until then, what is normal for the level is enough.
        var expected = Smaller(wanted.Value, GetUsualValue(stat, level));
        return new StatMatch(wanted, text, value, expected is > 0 && value != null ? Math.Clamp(value.Value / expected.Value, 0, 1) : 1);
    }

    /// <summary>Damage and defences stand at the top of the item text, already added up.</summary>
    private static string? GetProperty(StatText stat, CopiedItem item, ref double? value)
    {
        var (name, number) = stat switch
        {
            { IsDamagePerSecond: true } => ("damage per second", item.Numbers.DamagePerSecond),
            { IsArmour: true } => ("Armour", item.Numbers.Armour),
            { IsEvasion: true } => ("Evasion Rating", item.Numbers.Evasion),
            { IsEnergyShield: true } => ("Energy Shield", item.Numbers.EnergyShield),
            { IsSpirit: true } => ("Spirit", (double)item.Numbers.Spirit),
            _ => (string.Empty, 0),
        };
        if (number <= 0) return null;

        value = number;
        return $"{number:0} {name}";
    }

    /// <summary>
    /// About what a decent item of the character's level has, so that "+5 to maximum Life" isn't praised at level 60. Rough on purpose, and only for the stats that
    /// nearly every build looks for.
    /// </summary>
    private static double? GetUsualValue(StatText stat, int level) => stat switch
    {
        { IsLife: true } => 10 + level,
        { IsMana: true } => 10 + (0.8 * level),
        { IsResistance: true } => 10 + (0.25 * level),
        { IsAttribute: true } => 6 + (0.25 * level),
        { IsMovementSpeed: true } => Math.Min(30, 10 + (0.25 * level)),
        _ => null,
    };

    private static double? Smaller(double? first, double? second) => first == null ? second : second == null ? first : Math.Min(first.Value, second.Value);
}
