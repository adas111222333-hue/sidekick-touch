using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Items;

namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// An item with the numbers that its price depends on, as they are with the best quality. Any buyer brings that up.
/// </summary>
internal sealed partial record WorthItem
{
    private const string Separator = "--------";

    private const double BestQuality = 20;

    /// <summary>
    /// Gets the class, like "Rings".
    /// </summary>
    public required string ItemClass { get; init; }

    /// <summary>
    /// Gets a value indicating whether it is only magic.
    /// </summary>
    public bool IsMagic { get; init; }

    /// <summary>
    /// Gets a value indicating whether nothing can be changed on it any more.
    /// </summary>
    public bool IsCorrupted { get; init; }

    /// <summary>
    /// Gets the level it needs.
    /// </summary>
    public int RequiredLevel { get; init; }

    /// <summary>
    /// Gets its own stats.
    /// </summary>
    public IReadOnlyList<WorthLine> Lines { get; init; } = [];

    /// <summary>
    /// Gets the physical damage per second.
    /// </summary>
    public double PhysicalDps { get; init; }

    /// <summary>
    /// Gets the elemental and chaos damage per second.
    /// </summary>
    public double ElementalDps { get; init; }

    /// <summary>
    /// Gets the armour.
    /// </summary>
    public double Armour { get; init; }

    /// <summary>
    /// Gets the evasion rating.
    /// </summary>
    public double Evasion { get; init; }

    /// <summary>
    /// Gets the energy shield.
    /// </summary>
    public double EnergyShield { get; init; }

    /// <summary>
    /// Reads a copied item.
    /// </summary>
    /// <param name="item">The item as the rest of the app knows it.</param>
    public static WorthItem Read(CopiedItem item)
    {
        var sections = item.Text.Split(Separator).Select(x => x.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList()).Where(x => x.Count > 0).ToList();
        var numbers = sections.Skip(1).Take(3).SelectMany(x => x).ToList();
        var quality = 1 + (GetNumber("Quality") / 100);
        var best = 1 + (Math.Max(BestQuality, GetNumber("Quality")) / 100);
        var speed = GetNumber("Attacks per Second");
        return new WorthItem
        {
            ItemClass = item.ItemClass,
            IsMagic = item.Rarity == "Magic",
            IsCorrupted = sections.Any(x => x is ["Corrupted"] or ["Twice Corrupted"] or ["Mirrored"]),
            RequiredLevel = item.RequiredLevel,
            Lines = ReadLines(sections),
            PhysicalDps = GetHit("Physical Damage") * speed / quality * best,
            ElementalDps = (GetHit("Elemental Damage") + GetHit("Fire Damage") + GetHit("Cold Damage") + GetHit("Lightning Damage") + GetHit("Chaos Damage")) * speed,
            Armour = GetNumber("Armour") / quality * best,
            Evasion = GetNumber("Evasion Rating") / quality * best,
            EnergyShield = GetNumber("Energy Shield") / quality * best,
        };

        string? GetLine(string name) => numbers.FirstOrDefault(x => x.StartsWith(name + ":", StringComparison.Ordinal));

        double GetNumber(string name) => GetLine(name) is { } line && NumberExpression().Match(line[(name.Length + 1)..]) is { Success: true } match ? double.Parse(match.Value.Replace(",", string.Empty), CultureInfo.InvariantCulture) : 0;

        double GetHit(string name) => GetLine(name) is { } line ? HitExpression().Matches(line).Sum(x => (double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture) + double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture)) / 2) : 0;
    }

    private static List<WorthLine> ReadLines(List<List<string>> sections)
    {
        var start = sections.FindIndex(x => x.Any(line => line.StartsWith("Item Level:", StringComparison.Ordinal)));
        var result = new List<WorthLine>();
        var isForeign = false;
        foreach (var line in sections.Skip(Math.Max(start, 0) + 1).SelectMany(x => x.Append(string.Empty)))
        {
            // The detailed text of the game has a line before each stat that says where it comes from.
            if (line.Length == 0) isForeign = false;
            else if (line[0] == '{') isForeign = ForeignHeadExpression().IsMatch(line);
            else if (line[0] != '(' && !isForeign && !ForeignLineExpression().IsMatch(line)) result.Add(new WorthLine(StatKey.Clean(line), StatKey.Of(line), StatKey.GetValue(line)));
        }

        return result;
    }

    [GeneratedRegex(@"[\d,]+(\.\d+)?")]
    private static partial Regex NumberExpression();

    [GeneratedRegex(@"(\d+)[-–](\d+)")]
    private static partial Regex HitExpression();

    [GeneratedRegex("Implicit|Rune|Enchant|Augment", RegexOptions.IgnoreCase)]
    private static partial Regex ForeignHeadExpression();

    [GeneratedRegex(@"\((implicit|rune|enchant)\)\s*$|^(Grants Skill|Bonded):|^(Corrupted|Twice Corrupted|Mirrored|Sanctified|Unidentified)$|^(Right click|Place into|Can only|Shift click|This is a|Travel to)", RegexOptions.IgnoreCase)]
    private static partial Regex ForeignLineExpression();
}
