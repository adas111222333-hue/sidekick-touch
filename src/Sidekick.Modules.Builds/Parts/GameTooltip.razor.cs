using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Sidekick.Builds.Items;

namespace Sidekick.Modules.Builds.Parts;

/// <summary>
/// Reads the text of an item for its tooltip. In a file of its own, because generated expressions don't work inside of a page.
/// </summary>
public partial class GameTooltip
{
    /// <summary>
    /// The item.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required CopiedItem Item { get; set; }

    /// <summary>
    /// What stands below the item, like its price or buttons.
    /// </summary>
    [Parameter]
    public RenderFragment? Footer { get; set; }

    /// <summary>
    /// More classes for the outside, like the width.
    /// </summary>
    [Parameter]
    public string? Class { get; set; }

    private const string Label = "game-label";

    private const string Value = "game-value";

    private const string Augmented = "game-augmented";

    private const string Unmet = "game-unmet";

    /// <summary>
    /// Starts of the lines that explain how an item is used, which the game shows in grey at the end.
    /// </summary>
    private static readonly string[] HelpTexts = ["Right click", "Place into", "Used automatically", "Can only", "Shift click", "This is a", "Travel to"];

    private List<string> Names { get; set; } = [];

    private List<List<Line>> Sections { get; set; } = [];

    /// <summary>
    /// Gets the class that gives something the color of an item's rarity.
    /// </summary>
    /// <param name="item">The item, or null for an empty slot.</param>
    internal static string GetRarity(CopiedItem? item) => item switch
    {
        null => string.Empty,
        { IsUnique: true } => "is-unique",
        { Rarity: "Rare" } => "is-rare",
        { Rarity: "Magic" } => "is-magic",
        _ => "is-normal",
    };

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        var texts = Item.Text.Split("--------")
            .Select(x => x.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList())
            .Where(x => x.Count > 0)
            .ToList();

        // The class and the rarity come before the names in every language of the game.
        Names = texts.Count > 0 && texts[0].Count > 2 ? texts[0].Skip(2).Distinct().ToList() : new[] { Item.Name, Item.BaseType }.OfType<string>().Distinct().ToList();
        Sections = [];
        var head = new List<Line>();
        if (Item.ItemClass.Length > 0)
        {
            head.Add(new Line(Label, [new Part(GetSingular(Item.ItemClass))]));
        }

        var body = texts.Count > 1 ? texts.Skip(1).ToList() : [GetRequirements(), Item.Stats.ToList()];

        // What comes before the item level are the numbers of the item. Texts from elsewhere may have no item level.
        var statsStart = body.FindIndex(x => x.Any(line => line.StartsWith("Item Level:", StringComparison.Ordinal))) + 1;
        var facts = new List<Line>();
        var stats = new List<List<Line>>();
        var hasStats = false;
        foreach (var (section, index) in body.Select((x, i) => (x, i)).Where(x => x.x.Count > 0))
        {
            if (section[0].StartsWith("Requirements", StringComparison.Ordinal))
            {
                facts.Add(GetNumbers($"Requires: {string.Join(", ", section.Skip(1).Select(TurnRequirement))}"));
            }
            else if (IsFact(section[0]))
            {
                facts.AddRange(section.Select(GetFact));
            }
            else if (index < statsStart || (index == 0 && PropertyExpression().IsMatch(section[0]) && !section[0].StartsWith("Grants Skill", StringComparison.Ordinal)))
            {
                head.AddRange(section.Select(x => PropertyExpression().IsMatch(x) ? GetProperty(x) : GetNumbers(x)));
            }
            else
            {
                var isPlain = !MarkExpression().IsMatch(section[0]) && ItemLines.GetColor(section[0]) == ItemLines.GetColor(string.Empty);
                var isHelp = HelpTexts.Any(x => section[0].StartsWith(x, StringComparison.Ordinal));

                // The story of a unique is the plain text after its stats.
                var color = isHelp ? "game-help" : isPlain && hasStats && Item.IsUnique ? "game-story" : null;
                hasStats |= isPlain && !isHelp;
                stats.Add(section.SelectMany(x => GetStat(x, color)).ToList());
            }
        }

        if (Item.Numbers.DamagePerSecond > 0)
        {
            head.Add(new Line(Label, [new Part("Damage per second: "), new Part(Item.Numbers.DamagePerSecond.ToString("0", CultureInfo.InvariantCulture), "game-dps")]));
        }

        Sections.AddRange(new[] { head, facts }.Concat(stats).Where(x => x.Count > 0));
    }

    private static bool IsFact(string line) => line.StartsWith("Requires", StringComparison.Ordinal) || line.StartsWith("Item Level:", StringComparison.Ordinal) || line.StartsWith("Sockets:", StringComparison.Ordinal);

    private static Line GetFact(string line) => line.StartsWith("Sockets:", StringComparison.Ordinal)
        ? new Line(Label, [new Part("Sockets: ")], line.Skip(8).Count(x => x == 'S'))
        : GetNumbers(line);

    /// <summary>
    /// Items that were put together by the app have no text, only what is known about them.
    /// </summary>
    private List<string> GetRequirements()
    {
        var needs = new[]
        {
            (Item.RequiredLevel, "Level {0}"),
            (Item.RequiredAttributes.Strength, "{0} Str"),
            (Item.RequiredAttributes.Dexterity, "{0} Dex"),
            (Item.RequiredAttributes.Intelligence, "{0} Int"),
        }.Where(x => x.Item1 > 0).Select(x => string.Format(CultureInfo.InvariantCulture, x.Item2, x.Item1)).ToList();
        return needs.Count > 0 ? [$"Requires: {string.Join(", ", needs)}"] : [];
    }

    /// <summary>
    /// Turns the older "Dex: 92" into "92 Dex", as it is in the game now.
    /// </summary>
    private static string TurnRequirement(string line) => line.Split(':', 2, StringSplitOptions.TrimEntries) is [var name, var value]
        ? name == "Level" ? $"Level {value}" : $"{value} {name}"
        : line;

    /// <summary>
    /// "Rings" is the name of the class in the text, on the item itself the game says "Ring".
    /// </summary>
    private static string GetSingular(string itemClass) => itemClass switch
    {
        "Boots" or "Gloves" => itemClass,
        "Foci" => "Focus",
        _ when itemClass.EndsWith("staves", StringComparison.OrdinalIgnoreCase) => $"{itemClass[..^3]}ff",
        _ when itemClass.EndsWith('s') => itemClass[..^1],
        _ => itemClass,
    };

    /// <summary>
    /// A line with a name and its values, like "Fire Damage: 12-20 (augmented)".
    /// </summary>
    private static Line GetProperty(string line)
    {
        var name = line[..(line.IndexOf(':') + 1)];
        var parts = new List<Part> { new($"{name} ") };
        foreach (var value in line[name.Length..].Split(", ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (parts.Count > 1)
            {
                parts.Add(new Part(", "));
            }

            parts.Add(new Part(MarkExpression().Replace(value, string.Empty), GetValueColor(name, value)));
        }

        return new Line(Label, parts);
    }

    private static string GetValueColor(string name, string value)
    {
        // Several elements share one line, and each says which one it is.
        foreach (var element in new[] { "Fire", "Cold", "Lightning", "Chaos" })
        {
            if (name == $"{element} Damage:" || value.Contains($"({element})", StringComparison.OrdinalIgnoreCase))
            {
                return $"game-{element.ToLowerInvariant()}";
            }
        }

        return value.Contains("(unmet)", StringComparison.Ordinal) ? Unmet : value.Contains("(augmented)", StringComparison.Ordinal) ? Augmented : Value;
    }

    /// <summary>
    /// A sentence whose numbers stand out, like "Requires: Level 72, 92 Dex".
    /// </summary>
    private static Line GetNumbers(string line)
    {
        var parts = new List<Part>();
        var end = 0;
        foreach (Match match in NumberExpression().Matches(line))
        {
            parts.Add(new Part(line[end..match.Index]));
            parts.Add(new Part(match.Groups[1].Value, match.Groups[2].Value switch { "unmet" => Unmet, "augmented" => Augmented, _ => Value }));
            end = match.Index + match.Length;
        }

        parts.Add(new Part(line[end..]));
        return new Line(Label, parts);
    }

    private IEnumerable<Line> GetStat(string line, string? color)
    {
        if (line[0] is '{' or '(')
        {
            // Where a stat comes from, and what words mean. Only there when the player copied with Alt.
            yield return new Line("game-help text-xs", [new Part(line.Trim('{', '}', ' '))]);
            yield break;
        }

        // The color says already whether it is a rune or fractured, so the game doesn't write it.
        var statColor = ItemLines.GetColor(line);
        yield return new Line(color ?? (statColor == ItemLines.GetColor(string.Empty) ? "game-mod" : statColor), [new Part(MarkExpression().Replace(line, string.Empty))]);

        // What an anointed passive does isn't written on the item.
        if (ItemLines.GetPassive(line) is { } name)
        {
            foreach (var stat in GameData.Passives.Values.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.Stats ?? [])
            {
                yield return new Line("text-sm text-amber-100/80", [new Part(stat)]);
            }
        }
    }

    [GeneratedRegex("^[A-Za-z ,.]+: ")]
    private static partial Regex PropertyExpression();

    [GeneratedRegex(@" \([a-z]+\)$")]
    private static partial Regex MarkExpression();

    [GeneratedRegex(@"([\d.,]*\d%?)(?: \((augmented|unmet)\))?")]
    private static partial Regex NumberExpression();

    private sealed record Part(string Text, string? Color = null);

    private sealed record Line(string Color, IReadOnlyList<Part> Parts, int Sockets = 0);
}
