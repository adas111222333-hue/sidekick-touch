using System.Globalization;
using System.Text.RegularExpressions;

namespace Sidekick.Builds.Items;

/// <summary>
/// A stat line taken apart to compare it with another one. Guides write stats in many ways ("+# to maximum Life", "Life", "crit chance"),
/// so it is not enough to look for the same text.
/// </summary>
internal sealed partial class StatText
{
    /// <summary>How many of the words of both texts have to be the same.</summary>
    private const double Similarity = 0.6;

    private const string AnyResistance = "resistance";

    private const string Maximum = "maximum";

    /// <summary>Words that say nothing about which stat it is.</summary>
    private static readonly HashSet<string> FillWords = new(StringComparer.Ordinal)
    {
        "to", "of", "the", "a", "an", "and", "or", "on", "in", "with", "your", "you", "all", "any", "per", "as", "for", "is", "by", "from", "both",
        "increased", "reduced", "additional", "adds", "add", "added", "extra", "flat", "total", "maximum", "max", "rating", "rate", "high", "good", "some", "more", "much", "possible",
        "roll", "rolls", "stat", "stats", "percent", "hit", "global", "local", "base",
    };

    /// <summary>Short forms players use.</summary>
    private static readonly Dictionary<string, string> LongForms = new(StringComparer.Ordinal)
    {
        ["crit"] = "critical", ["crits"] = "critical", ["res"] = AnyResistance, ["resist"] = AnyResistance, ["resists"] = AnyResistance, ["resistances"] = AnyResistance,
        ["regen"] = "regeneration", ["dmg"] = "damage", ["str"] = "strength", ["dex"] = "dexterity", ["int"] = "intelligence", ["ele"] = "elemental", ["phys"] = "physical",
        ["hp"] = "life", ["health"] = "life", ["ms"] = "movement speed", ["movespeed"] = "movement speed", ["es"] = "energy shield", ["multi"] = "damage bonus", ["multiplier"] = "damage bonus",
        ["attributes"] = "attribute", ["foes"] = "enemy", ["enemies"] = "enemy",
    };

    private static readonly HashSet<string> Elements = new(StringComparer.Ordinal) { "fire", "cold", "lightning", "elemental" };

    private static readonly HashSet<string> Attributes = new(StringComparer.Ordinal) { "strength", "dexterity", "intelligence", "attribute" };

    private readonly HashSet<string> words;

    private readonly string plain;

    private readonly StatForm form;

    private readonly bool isReduced;

    /// <summary>Reads a line.</summary>
    /// <param name="text">The line of an item or a guide.</param>
    public StatText(string text)
    {
        Text = Clean(text);
        var lower = Text.ToLowerInvariant();
        Value = ReadValue(lower);
        plain = NumberExpression().Replace(lower, "#").Replace("+", "").Trim();
        isReduced = lower.Contains("reduced") || lower.Contains("less ");
        form = lower.StartsWith("add", StringComparison.Ordinal) || lower.StartsWith("flat", StringComparison.Ordinal) ? StatForm.Added
            : IncreasedExpression().IsMatch(lower) ? StatForm.Increased
            : LevelExpression().IsMatch(lower) ? StatForm.Level
            : StatForm.Unknown;
        words = ReadWords(lower);
    }

    private enum StatForm
    {
        /// <summary>The text doesn't say.</summary>
        Unknown,

        /// <summary>"Adds 5 to 10 Fire Damage".</summary>
        Added,

        /// <summary>"10% increased Fire Damage".</summary>
        Increased,

        /// <summary>"+1 to Level of all Fire Skills".</summary>
        Level,
    }

    /// <summary>The line without marks such as "(implicit)" and without the ranges of the detailed item text.</summary>
    public string Text { get; }

    /// <summary>The number in the line, the average of two, or null when there is none.</summary>
    public double? Value { get; }

    /// <summary>True when the text is about damage per second, which items only show indirectly.</summary>
    public bool IsDamagePerSecond => words.Contains("dps") || (words.Contains("damage") && words.Contains("second"));

    /// <summary>True when it is about nothing but life.</summary>
    public bool IsLife => IsOnly("life");

    /// <summary>True when it is about nothing but mana.</summary>
    public bool IsMana => IsOnly("mana");

    /// <summary>True when it is about nothing but spirit.</summary>
    public bool IsSpirit => IsOnly("spirit");

    /// <summary>True when it is about nothing but armour.</summary>
    public bool IsArmour => IsOnly("armour");

    /// <summary>True when it is about nothing but evasion.</summary>
    public bool IsEvasion => IsOnly("evasion");

    /// <summary>True when it is about nothing but energy shield.</summary>
    public bool IsEnergyShield => words.SetEquals(["energy", "shield"]);

    /// <summary>True when it is about nothing but movement speed.</summary>
    public bool IsMovementSpeed => words.SetEquals(["movement", "speed"]);

    /// <summary>True for resistances, but not for maximum resistances.</summary>
    public bool IsResistance => words.Contains(AnyResistance) && words.All(x => x is AnyResistance or "chaos" || Elements.Contains(x));

    /// <summary>True for strength, dexterity, intelligence and all of them.</summary>
    public bool IsAttribute => words.Count > 0 && words.All(Attributes.Contains);

    /// <summary>Takes marks and ranges out of an item's line.</summary>
    /// <param name="line">The line.</param>
    public static string Clean(string line) => MarkExpression().Replace(RangeExpression().Replace(LinkExpression().Replace(line, "$1"), ""), "").Replace("— Unscalable Value", "").Trim();

    /// <summary>True when a line of an item gives what this text asks for.</summary>
    /// <param name="line">The line of the item.</param>
    public bool IsGivenBy(StatText line)
    {
        if (plain == line.plain) return true;

        if (words.Count == 0 || line.words.Count == 0) return false;

        // "Reduced" is only wanted when the guide says so.
        if (line.isReduced && !isReduced && form != StatForm.Unknown) return false;

        if (IsAttribute && line.IsAttribute) return words.Contains("attribute") || line.words.Contains("attribute") || words.Overlaps(line.words);

        if (words.Contains(Maximum) != line.words.Contains(Maximum)) return false;

        if (IsResistance && line.IsResistance) return IsResistanceGivenBy(line);

        if (form != StatForm.Unknown && line.form != StatForm.Unknown && form != line.form) return false;

        var same = words.Count(line.words.Contains);
        return same >= Similarity * (words.Count + line.words.Count - same);
    }

    private bool IsOnly(string word) => words.Count == 1 && words.Contains(word);

    private bool IsResistanceGivenBy(StatText line)
    {
        // Only "resistances": any of them helps.
        if (words.Count == 1) return true;

        if (words.Contains("elemental") || line.words.Contains("elemental")) return words.Overlaps(Elements) && line.words.Overlaps(Elements);

        return words.Any(x => x != AnyResistance && line.words.Contains(x));
    }

    private static HashSet<string> ReadWords(string lower)
    {
        var found = WordExpression().Matches(lower).Select(x => x.Value).SelectMany(x => LongForms.TryGetValue(x, out var words) ? words.Split(' ') : [x]).ToList();
        var result = found.Where(x => !FillWords.Contains(x)).Select(GetSingular).ToHashSet(StringComparer.Ordinal);

        // The maximum of a resistance is something else than the resistance itself. For life it makes no difference.
        if (result.Contains(AnyResistance) && found.Any(x => x is Maximum or "max")) result.Add(Maximum);

        return result;
    }

    private static string GetSingular(string word) => word.Length > 3 && word[^1] == 's' && word[^2] is not ('s' or 'u') && word != "chaos" ? word[..^1] : word;

    private static double? ReadValue(string lower)
    {
        var numbers = NumberExpression().Matches(lower).Select(x => double.TryParse(x.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0).ToList();
        return numbers.Count switch
        {
            0 => null,
            1 => numbers[0],
            _ => AverageExpression().IsMatch(lower) ? (numbers[0] + numbers[1]) / 2 : numbers[0],
        };
    }

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex NumberExpression();

    [GeneratedRegex(@"\d+(\.\d+)? to \d+")]
    private static partial Regex AverageExpression();

    [GeneratedRegex(@"(%|#).*(increased|reduced)|^(increased|reduced)|% (more|less)")]
    private static partial Regex IncreasedExpression();

    [GeneratedRegex(@"level of|levels? to|^\+?[\d#]+ (to )?[a-z ]*skill")]
    private static partial Regex LevelExpression();

    [GeneratedRegex("[a-z]+")]
    private static partial Regex WordExpression();

    /// <summary>The range after a number in the detailed text: "41(36-42)% increased".</summary>
    [GeneratedRegex(@"(?<=\d)\(-?[\d.]+[-–]-?[\d.]+\)")]
    private static partial Regex RangeExpression();

    /// <summary>Marks at the end of a line: "(implicit)", "(rune)", "(crafted)".</summary>
    [GeneratedRegex(@"\s*\([a-z ]+\)\s*$")]
    private static partial Regex MarkExpression();

    /// <summary>"[Resistances|Resistance]" as in the game's own data.</summary>
    [GeneratedRegex(@"\[(?:[^\]|]*\|)?([^\]]*)\]")]
    private static partial Regex LinkExpression();
}
