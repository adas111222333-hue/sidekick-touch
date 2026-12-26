using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// Reads the text the game copies for an item. Sidekick's own parser does this too, but it needs the trade site's data to be loaded and
/// knows nothing about what is worn, so this one only reads what a guide can ask for.
/// </summary>
internal sealed partial class ItemTextParser(BuildGameData gameData)
{
    private const string Separator = "--------";

    /// <summary>Starts of lines that explain how an item is used.</summary>
    private static readonly string[] HelpTexts = ["Right click", "Place into", "Used automatically", "Can only", "Shift click", "This is a", "Travel to"];

    /// <summary>Reads an item text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The item, or null when it isn't one.</returns>
    public CopiedItem? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var sections = GetSections(text);
        if (sections.Count < 2) return null;

        // The first two lines are "Item Class: Rings" and "Rarity: Rare" in every language of the game.
        var header = sections[0];
        if (header.Count < 3 || GetValue(header[0]) is not { } itemClass || GetValue(header[1]) is not { } rarity) return null;

        var names = header.Skip(2).ToList();
        var isUnidentified = sections.Any(x => x is ["Unidentified"]);
        var baseItem = gameData.FindBase(StripSuperior(names[^1]));
        var item = new CopiedItem
        {
            Text = text.Trim(),
            ItemClass = gameData.GetItemClass(itemClass),
            Rarity = rarity,
            Name = StripSuperior(names[0]),
            BaseType = baseItem?.Name ?? (names.Count > 1 ? names[^1] : null),
            IsUnique = rarity == "Unique" || (names.Count > 1 && gameData.FindUnique(names[0]) != null),
            IsUnidentified = isUnidentified,
            Sockets = GetSockets(sections),
        };

        item = ReadRequirements(item, sections);
        var stats = ReadStats(sections);
        return item with
        {
            Stats = stats.Select(x => x.Text).ToList(),
            Numbers = ReadNumbers(sections, stats, baseItem),
        };
    }

    private static List<List<string>> GetSections(string text)
    {
        var result = new List<List<string>> { new() };
        foreach (var line in text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
        {
            if (line.StartsWith(Separator, StringComparison.Ordinal)) result.Add([]);
            else result[^1].Add(line);
        }

        result.RemoveAll(x => x.Count == 0);
        return result;
    }

    private static string? GetValue(string line) => line.Split([':', '：'], 2) is [_, var value] && value.Trim() is { Length: > 0 } result ? result : null;

    private static string StripSuperior(string name) => name.StartsWith("Superior ", StringComparison.Ordinal) ? name[9..] : name;

    private static int GetSockets(List<List<string>> sections) => sections.SelectMany(x => x).FirstOrDefault(x => x.StartsWith("Sockets:", StringComparison.Ordinal))?.Skip(8).Count(x => x == 'S') ?? 0;

    private static CopiedItem ReadRequirements(CopiedItem item, List<List<string>> sections)
    {
        // Either a line "Requires: Level 66, 46 Str, 117 Int" or, in older texts, a section "Requirements:" with a line for each.
        var text = sections.Skip(1).FirstOrDefault(x => x[0].StartsWith("Requires", StringComparison.Ordinal) || x[0].StartsWith("Requirements", StringComparison.Ordinal)) is { } section
            ? string.Join(", ", section)
            : string.Empty;
        return item with
        {
            RequiredLevel = Read("Level"),
            RequiredAttributes = new AttributeValues(Read("Str"), Read("Dex"), Read("Int")),
        };

        int Read(string name)
        {
            var match = Regex.Match(text, $@"\b{name}[a-z]*:? (?<after>\d+)|(?<before>\d+) (\(\w+\) )?{name}\b");
            return match.Success ? int.Parse(match.Groups["after"].Success ? match.Groups["after"].Value : match.Groups["before"].Value, CultureInfo.InvariantCulture) : 0;
        }
    }

    private static List<StatText> ReadStats(List<List<string>> sections)
    {
        // Everything after the item level is stats, up to the texts that explain the item. The story of a unique can't be told
        // apart, but it never looks like a stat a guide asks for.
        var start = sections.FindIndex(x => x.Any(line => line.StartsWith("Item Level:", StringComparison.Ordinal)));
        return sections.Skip(Math.Max(start, 0) + 1)
            .Where(x => !HelpTexts.Any(help => x[0].StartsWith(help, StringComparison.Ordinal)))
            .SelectMany(x => x)
            .Where(x => x[0] is not ('{' or '(') && x is not ("Corrupted" or "Twice Corrupted" or "Mirrored" or "Unidentified" or "Sanctified") && !x.StartsWith("Bonded:", StringComparison.Ordinal) && !x.StartsWith("Grants Skill:", StringComparison.Ordinal))
            .Select(x => new StatText(x))
            .Where(x => x.Text.Length > 0)
            .ToList();
    }

    private static ItemNumbers ReadNumbers(List<List<string>> sections, List<StatText> stats, BaseItemInfo? baseItem)
    {
        var fire = 0;
        var cold = 0;
        var lightning = 0;
        var chaos = 0;
        var strength = 0;
        var dexterity = 0;
        var intelligence = 0;
        foreach (var stat in stats)
        {
            if (stat.Value is not { } number) continue;

            var value = (int)number * (stat.Text.StartsWith('-') ? -1 : 1);
            if (stat.IsResistance)
            {
                var isAll = Has(stat, "Elemental");
                if (isAll || Has(stat, "Fire")) fire += value;
                if (isAll || Has(stat, "Cold")) cold += value;
                if (isAll || Has(stat, "Lightning")) lightning += value;
                if (Has(stat, "Chaos")) chaos += value;
            }
            else if (stat.IsAttribute && !stat.Text.Contains('%'))
            {
                var isAll = Has(stat, "Attributes");
                if (isAll || Has(stat, "Strength")) strength += value;
                if (isAll || Has(stat, "Dexterity")) dexterity += value;
                if (isAll || Has(stat, "Intelligence")) intelligence += value;
            }
        }

        return new ItemNumbers
        {
            Life = SumFlat(x => x.IsLife),
            Mana = SumFlat(x => x.IsMana),
            Spirit = Math.Max(GetProperty("Spirit"), Math.Max(baseItem?.Spirit ?? 0, SumFlat(x => x.IsSpirit))),
            FireResistance = fire,
            ColdResistance = cold,
            LightningResistance = lightning,
            ChaosResistance = chaos,
            Attributes = new AttributeValues(strength, dexterity, intelligence),
            MovementSpeed = (int)stats.Where(x => x.IsMovementSpeed).Sum(x => x.Text.Contains("reduced") ? -(x.Value ?? 0) : x.Value ?? 0),
            Armour = GetProperty("Armour"),
            Evasion = GetProperty("Evasion Rating"),
            EnergyShield = GetProperty("Energy Shield"),
            DamagePerSecond = GetDamagePerSecond(),
        };

        static bool Has(StatText stat, string word) => stat.Text.Contains(word, StringComparison.OrdinalIgnoreCase);

        // "+40 to maximum Life", but not "10% increased maximum Life".
        int SumFlat(Func<StatText, bool> isWanted) => (int)stats.Where(x => isWanted(x) && x.Text.StartsWith('+') && !x.Text.Contains('%')).Sum(x => x.Value ?? 0);

        string? GetLine(string name) => sections.Skip(1).Take(3).SelectMany(x => x).FirstOrDefault(x => x.StartsWith(name + ":", StringComparison.Ordinal));

        int GetProperty(string name) => GetLine(name) is { } line && PropertyExpression().Match(line) is { Success: true } match ? int.Parse(match.Groups[1].Value.Replace(",", ""), CultureInfo.InvariantCulture) : 0;

        double GetDamagePerSecond()
        {
            if (GetLine("Attacks per Second") is not { } speedLine || !SpeedExpression().IsMatch(speedLine)) return 0;

            var speed = double.Parse(SpeedExpression().Match(speedLine).Value, CultureInfo.InvariantCulture);
            var damage = sections.Skip(1).Take(3).SelectMany(x => x)
                .Where(x => DamageExpression().IsMatch(x))
                .SelectMany(x => DamageRangeExpression().Matches(x))
                .Sum(x => (double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture) + double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture)) / 2);
            return Math.Round(damage * speed, 1);
        }
    }

    [GeneratedRegex(@":\s*([\d,]+)")]
    private static partial Regex PropertyExpression();

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex SpeedExpression();

    [GeneratedRegex(@"^(Physical|Elemental|Fire|Cold|Lightning|Chaos) Damage:")]
    private static partial Regex DamageExpression();

    [GeneratedRegex(@"(\d+)[-–](\d+)")]
    private static partial Regex DamageRangeExpression();
}
