using System.Text.Json.Serialization;

namespace Sidekick.Builds.Data;

/// <summary>
/// Which stats rare items can have and how high, by their class.
/// </summary>
internal sealed class RollData
{
    private readonly Dictionary<string, IReadOnlyDictionary<long, string>> classes;

    private readonly Dictionary<string, Dictionary<long, Tier[]>> tiers;

    /// <summary>Reads the file.</summary>
    public RollData()
    {
        var file = GameDataFile.Read<RollFile>("rolls.json");
        var rolls = file.Rolls.Select(x => x.Select(Tier.Read).ToArray()).ToList();
        classes = file.Classes.ToDictionary(x => x.ItemClass, x => (IReadOnlyDictionary<long, string>)x.Stats.ToDictionary(y => y, y => file.Texts[y]), StringComparer.OrdinalIgnoreCase);
        tiers = file.Classes.ToDictionary(x => x.ItemClass, x => x.Stats.Zip(x.Rolls).ToDictionary(y => y.First, y => rolls[y.Second]), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>How a tier gets on an item, as generate.py writes it.</summary>
    [Flags]
    private enum TierMarks
    {
        /// <summary>A normal mod with only this stat.</summary>
        None = 0,

        /// <summary>Only an essence gives it.</summary>
        Essence = 1,

        /// <summary>The mod has another stat too, so it is lower than the normal one.</summary>
        Hybrid = 2,

        /// <summary>Only a few odd bases of the class can have it.</summary>
        Special = 4,
    }

    /// <summary>The stats of a class by their number on the trade site. Empty when the class isn't known.</summary>
    /// <param name="itemClass">The class, like "Daggers".</param>
    public IReadOnlyDictionary<long, string> Get(string? itemClass) => itemClass != null && classes.TryGetValue(itemClass, out var stats) ? stats : new Dictionary<long, string>();

    /// <summary>What items of a class can have of a stat. Null when they can't have it.</summary>
    /// <param name="itemClass">The class, like "Daggers".</param>
    /// <param name="stats">The numbers of the stat on the trade site. When the class has several of them, the one that is easier to find counts.</param>
    /// <param name="characterLevel">The level of the character that wears it.</param>
    public StatRange? GetRange(string? itemClass, IEnumerable<long> stats, int characterLevel)
    {
        if (itemClass == null || !tiers.TryGetValue(itemClass, out var ofClass)) return null;

        return stats.Distinct()
            .Select(x => ofClass.TryGetValue(x, out var all) ? CreateRange(all.Where(y => y.RequiredLevel <= characterLevel).ToList()) : null)
            .OfType<StatRange>()
            .OrderBy(x => x.IsRare)
            .ThenByDescending(x => Math.Abs(x.Good))
            .FirstOrDefault();
    }

    private static StatRange? CreateRange(List<Tier> available)
    {
        if (available.Count == 0) return null;

        var usual = available.Where(x => x.Marks == TierMarks.None).ToList();
        var isRare = usual.Count == 0;
        if (isRare) usual = available.Where(x => x.Marks == TierMarks.Hybrid).ToList();
        if (usual.Count == 0) usual = available;
        usual = usual.OrderBy(x => x.Strength).ToList();

        // "20% reduced" is -20 for the trade site, so the strongest is the lowest number.
        var weakest = available.MinBy(x => x.Strength)!;
        var strongest = GetHighest(available);
        return weakest.High < 0
            ? new StatRange(-strongest, weakest.High, GetUsual(((usual.Count * 2) + 2) / 3), GetUsual(usual.Count / 2), isRare) { Top = usual[^1].Highest }
            : new StatRange(weakest.Low, strongest, GetUsual(((usual.Count * 2) + 2) / 3), GetUsual(usual.Count / 2), isRare) { Top = usual[^1].Highest };

        // Counted from one, so a stat with a single tier has the same for both.
        double GetUsual(int tier) => usual[Math.Max(tier, 1) - 1].Middle;
    }

    /// <summary>
    /// The most one item can have, without its sign. An item has one tier of each group, and the game adds them up in one line.
    /// Not all groups fit on one base though: no body armour has the flat armour of both the pure armour bases and the mixed ones.
    /// </summary>
    private static double GetHighest(List<Tier> available)
    {
        // Essences and odd bases don't add up here. That needs more luck than any item for sale had.
        var highest = available.Max(x => x.Highest);
        var normal = available.Where(x => (x.Marks & ~TierMarks.Hybrid) == TierMarks.None).ToList();
        foreach (var kind in Enumerable.Range(0, sizeof(int) * 8).Select(x => 1 << x))
        {
            highest = Math.Max(highest, normal.Where(x => (x.Kinds & kind) != 0).GroupBy(x => x.Group).Sum(x => x.Max(y => y.Highest)));
        }

        return highest;
    }

    private sealed record RollFile(Dictionary<long, string> Texts, IReadOnlyList<double[][]> Rolls, IReadOnlyList<ClassRow> Classes);

    private sealed record ClassRow
    {
        [JsonPropertyName("c")]
        public string ItemClass { get; init; } = "";

        [JsonPropertyName("s")]
        public long[] Stats { get; init; } = [];

        /// <summary>For each stat the place of its tiers in the list of all.</summary>
        [JsonPropertyName("r")]
        public int[] Rolls { get; init; } = [];
    }

    /// <param name="ItemLevel">The item level from which on it can be on an item.</param>
    /// <param name="Low">The lowest value.</param>
    /// <param name="High">The highest value.</param>
    /// <param name="Marks">How it gets on an item.</param>
    /// <param name="Group">An item has only one mod of a group.</param>
    /// <param name="Kinds">A bit for each kind of base in the class that can have it, e.g. those with evasion.</param>
    private sealed record Tier(int ItemLevel, double Low, double High, TierMarks Marks, int Group, int Kinds)
    {
        /// <summary>The character level an item with it needs. The game takes 80% of the level of the mod, rounded down.</summary>
        public int RequiredLevel => ItemLevel * 4 / 5;

        /// <summary>For the order of tiers.</summary>
        public double Strength => Math.Abs(Low + High);

        /// <summary>The highest value without its sign.</summary>
        public double Highest => Math.Max(Math.Abs(Low), Math.Abs(High));

        /// <summary>The middle, rounded towards the weaker side when the stat only comes in whole numbers: nothing has 5.5 levels, and asking for it would leave out those with 5.</summary>
        public double Middle => IsWhole(Low) && IsWhole(High) ? Math.Truncate((Low + High) / 2) : Math.Round((Low + High) / 2, 2);

        /// <summary>Reads a tier. Without kinds all bases of the class can have it.</summary>
        public static Tier Read(double[] row) => new((int)row[0], row[1], row[2], (TierMarks)(int)row[3], (int)row[4], row.Length > 5 ? (int)row[5] : -1);

        private static bool IsWhole(double value) => Math.Abs(value - Math.Round(value)) < 0.0001;
    }
}
