using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;

namespace Sidekick.Builds.Import;

/// <summary>
/// An item in a Path of Building file. It is close to the text the game copies, with extra lines and marks for the program.
/// </summary>
internal sealed partial class PobItem
{
    /// <summary>The rarity as the game writes it, e.g. "Rare".</summary>
    public string Rarity { get; private init; } = "";

    /// <summary>The name, or the base type for items without one.</summary>
    public string Name { get; private init; } = "";

    /// <summary>The base type.</summary>
    public string BaseType { get; private init; } = "";

    /// <summary>True for uniques.</summary>
    public bool IsUnique => Rarity == "Unique";

    /// <summary>Lines with a name and a value, e.g. "Item Level".</summary>
    private Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The runes in it.</summary>
    public List<string> Runes { get; } = [];

    /// <summary>Stats that come with the base, enchants and runes included.</summary>
    public List<string> Implicits { get; } = [];

    /// <summary>All other stats.</summary>
    public List<string> Explicits { get; } = [];

    /// <summary>Reads an item.</summary>
    /// <param name="text">The text of the item.</param>
    public static PobItem? Parse(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(x => x != "--------").ToList();
        if (lines.Count < 2 || !lines[0].StartsWith("Rarity:", StringComparison.OrdinalIgnoreCase)) return null;

        var rarity = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(lines[0][7..].Trim().ToLowerInvariant());
        var hasName = rarity is "Rare" or "Unique" or "Relic" && lines.Count > 2;
        var item = new PobItem
        {
            Rarity = rarity == "Relic" ? "Unique" : rarity,
            Name = lines[1],
            BaseType = hasName ? lines[2] : lines[1],
        };

        var variant = lines.Select(x => x.StartsWith("Selected Variant:", StringComparison.OrdinalIgnoreCase) ? x[17..].Trim() : null).FirstOrDefault(x => x != null);
        var implicits = -1;
        foreach (var line in lines.Skip(hasName ? 3 : 2))
        {
            // Lines of other variants of a unique.
            if (variant != null && VariantExpression().Match(line) is { Success: true } only && !only.Groups[1].Value.Split(',').Contains(variant)) continue;

            var field = FieldExpression().Match(line);
            if (field.Success && !line.StartsWith('{'))
            {
                if (field.Groups[1].Value == "Rune")
                {
                    if (field.Groups[2].Value is { Length: > 0 } rune && rune != "None") item.Runes.Add(rune);
                }
                else if (field.Groups[1].Value == "Implicits")
                {
                    implicits = int.TryParse(field.Groups[2].Value, out var count) ? count : 0;
                }
                else
                {
                    item.Values[field.Groups[1].Value] = field.Groups[2].Value;
                }

                continue;
            }

            var stat = ToText(line);
            if (stat.Length == 0) continue;

            if (implicits > 0)
            {
                item.Implicits.Add(stat);
                implicits--;
            }
            else
            {
                item.Explicits.Add(stat);
            }
        }

        return item;
    }

    /// <summary>The item as the game would copy it.</summary>
    /// <param name="gameData">The game data, for the item class and requirements.</param>
    public string ToGameText(IBuildGameData gameData)
    {
        var baseType = gameData.FindBase(BaseType);
        var result = new StringBuilder();
        if (baseType != null) result.Append("Item Class: ").Append(baseType.ItemClass).Append('\n');
        result.Append("Rarity: ").Append(Rarity).Append('\n').Append(Name).Append('\n');
        if (BaseType != Name) result.Append(BaseType).Append('\n');

        Section(new[]
        {
            Field("Quality", "Quality", x => $"+{x.TrimStart('+').TrimEnd('%')}% (augmented)"),
            Field("Armour", "Armour"),
            Field("Evasion", "Evasion Rating"),
            Field("Energy Shield", "Energy Shield"),
            Field("Spirit", "Spirit"),
        });

        var level = Values.TryGetValue("LevelReq", out var text) && int.TryParse(text, out var number) ? number : baseType?.Level ?? 0;
        var needs = baseType?.Requirements ?? default;
        if (level > 1 || !needs.IsZero)
        {
            Section(new[]
            {
                "Requirements:",
                level > 1 ? $"Level: {level}" : null,
                needs.Strength > 0 ? $"Str: {needs.Strength}" : null,
                needs.Dexterity > 0 ? $"Dex: {needs.Dexterity}" : null,
                needs.Intelligence > 0 ? $"Int: {needs.Intelligence}" : null,
            });
        }

        Section(new[]
        {
            Field("Sockets", "Sockets"),
        });
        Section(new[]
        {
            Field("Item Level", "Item Level"),
        });
        Section(Implicits.Select(x => x + " (implicit)"));
        Section(Explicits);
        return result.ToString().TrimEnd();

        void Section(IEnumerable<string?> lines)
        {
            var content = string.Join('\n', lines.Where(x => !string.IsNullOrEmpty(x)));
            if (content.Length > 0) result.Append("--------\n").Append(content).Append('\n');
        }

        string? Field(string name, string label, Func<string, string>? format = null) => Values.TryGetValue(name, out var value) && value is not ("" or "0") ? $"{label}: {(format == null ? value : format(value))}" : null;
    }

    /// <summary>"{tags:life}{range:0.5}+(80-99) to maximum Life" to "+90 to maximum Life".</summary>
    private static string ToText(string line)
    {
        var share = RangeExpression().Match(line) is { Success: true } match && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0.5;
        line = MarkExpression().Replace(line, "");
        return RollExpression().Replace(line, x =>
        {
            var low = double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture);
            var high = double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture);
            var decimals = x.Value.Contains('.') ? 2 : 0;
            return Math.Round(low + share * (high - low), decimals).ToString(CultureInfo.InvariantCulture);
        }).Trim();
    }

    // Names of values have no digits, so "Grants Skill: Level 5 Discipline" is told apart by the list of names.
    [GeneratedRegex(@"^(Unique ID|Item Level|LevelReq|Requires Level|Implicits|Quality|Sockets|Rune|Selected Variant|Variant|Version|League|Source|Radius|Limited to|Has Alt Variant.*|Selected Alt Variant.*|Catalyst|CatalystQuality|Armour|Evasion|Energy Shield|Runic Ward|Ward|Spirit|Prefix|Suffix|Crafted|Base Type Id|Charm Slots|Unreleased|Talisman Tier|Cluster Jewel .*|Note|Foil Unique|Upgrade|ArmourBasePercentile|EvasionBasePercentile|EnergyShieldBasePercentile|WardBasePercentile|Item Class|Str|Dex|Int|Level|Requirements):\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex FieldExpression();

    [GeneratedRegex(@"\{variant:([\d,]+)\}")]
    private static partial Regex VariantExpression();

    [GeneratedRegex(@"\{range:([\d.]+)")]
    private static partial Regex RangeExpression();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex MarkExpression();

    [GeneratedRegex(@"\((-?\d+(?:\.\d+)?)-(-?\d+(?:\.\d+)?)\)")]
    private static partial Regex RollExpression();
}
