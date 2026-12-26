using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads the gear of a character out of the texts Mobalytics shows when the mouse points at an item. That is the name, the base, the item class, its
/// values, what it requires, and then a line for each stat.
/// </summary>
internal sealed partial class MobalyticsTooltips(BuildGameData gameData)
{
    private const string Requires = "Requires";

    /// <summary>The item class is below the name and the base.</summary>
    private const int MaximumHeaderLines = 4;

    /// <summary>Reads all items.</summary>
    /// <param name="entries">The items as the page script writes them.</param>
    /// <returns>The items by slot, in the form the game copies them.</returns>
    public Dictionary<GearSlot, string> Read(IEnumerable<JsonElement> entries)
    {
        var items = new List<Tooltip>();
        foreach (var entry in entries)
        {
            var item = entry.Items("texts").Where(x => x.ValueKind == JsonValueKind.String).Select(x => ReadItem(x.GetString()!)).FirstOrDefault(x => x != null);
            if (item is { } found) items.Add(new Tooltip(found.ItemClass, found.Text, entry.Number("set") ?? 1, entry.Number("x") ?? 0));
        }

        var result = new Dictionary<GearSlot, string>();
        var middle = GetMiddle(items);
        foreach (var set in items.GroupBy(x => x.Set).OrderBy(x => x.Key))
        {
            foreach (var group in set.OrderBy(x => x.X).GroupBy(x => GetPlace(x.ItemClass)))
            {
                var index = 0;
                foreach (var item in group)
                {
                    if (GetSlot(group.Key, item, index++, group.Count(), middle) is { } slot) result.TryAdd(slot, item.Text);
                }
            }
        }

        return result;
    }

    /// <summary>The helmet, the armour and the belt are in the middle. The main hand is on the left of them and the off hand on the right.</summary>
    private static double GetMiddle(List<Tooltip> items)
    {
        var center = items.Where(x => x.ItemClass is "Body Armours" or "Helmets" or "Belts").Select(x => x.X).ToList();
        if (center.Count > 0) return center.Average();

        return items.Count == 0 ? 0 : (items.Min(x => x.X) + items.Max(x => x.X)) / 2.0;
    }

    /// <summary>Items that share their slots have the same place.</summary>
    private static GearSlot? GetPlace(string itemClass) => ItemSlots.Get(itemClass) switch
    {
        [] => null,
        [GearSlot.Weapon1 or GearSlot.Offhand1, ..] => GearSlot.Weapon1,
        [var slot, ..] => slot,
    };

    private static GearSlot? GetSlot(GearSlot? place, Tooltip item, int index, int count, double middle) => place switch
    {
        GearSlot.Weapon1 => (item.Set, item.X <= middle) switch
        {
            (1, true) => GearSlot.Weapon1,
            (1, false) => GearSlot.Offhand1,
            (2, true) => GearSlot.Weapon2,
            (2, false) => GearSlot.Offhand2,
            (3, true) => GearSlot.Weapon3,
            (3, false) => GearSlot.Offhand3,
            _ => null,
        },
        GearSlot.Ring1 when count == 1 => item.X <= middle ? GearSlot.Ring1 : GearSlot.Ring2,
        GearSlot.Ring1 => Pick(index, GearSlot.Ring1, GearSlot.Ring2, GearSlot.Ring3),
        GearSlot.Charm1 => Pick(index, GearSlot.Charm1, GearSlot.Charm2, GearSlot.Charm3),
        _ => place,
    };

    private static GearSlot? Pick(int index, params ReadOnlySpan<GearSlot> slots) => index < slots.Length ? slots[index] : null;

    private (string ItemClass, string Text)? ReadItem(string tooltip)
    {
        var lines = JoinValues(tooltip.Split('\n').Select(StatText.Clean).Where(x => x.Length > 0)).TakeWhile(x => !x.StartsWith("Find on", StringComparison.Ordinal)).ToList();
        var classLine = lines.Take(MaximumHeaderLines).ToList().FindIndex(x => ItemSlots.Get(x).Count > 0);
        var names = lines.Take(classLine > 0 ? classLine : 2).ToList();
        if (names.Count == 0) return null;

        var baseType = names.AsEnumerable().Reverse().Select(x => gameData.FindBase(x)).FirstOrDefault(x => x != null) ?? gameData.FindBase(gameData.FindUnique(names[0])?.BaseType) ?? FindInName(names[0]);
        var itemClass = classLine > 0 ? lines[classLine] : baseType?.ItemClass;
        if (itemClass == null) return null;

        // Without the class in the text, only the lines with the names are known to be no stats.
        if (classLine <= 0) names = names.Where((x, index) => index == 0 || gameData.FindBase(x) != null).ToList();

        var rest = lines.Skip(classLine > 0 ? classLine + 1 : names.Count).ToList();
        var isUnique = names.Count > 1 && gameData.FindUnique(names[0]) != null;
        var text = new StringBuilder($"Item Class: {itemClass}\nRarity: {(isUnique ? "Unique" : names.Count > 1 ? "Rare" : names[0] == baseType?.Name ? "Normal" : "Magic")}\n");
        foreach (var name in names) text.Append(name).Append('\n');

        var values = rest.TakeWhile(x => ValueExpression().IsMatch(x)).ToList();
        rest.RemoveRange(0, values.Count);
        Section(values);

        var needs = rest.Take(1).Where(x => x.StartsWith(Requires, StringComparison.Ordinal)).ToList();
        rest.RemoveRange(0, needs.Count);
        Section(needs);

        Section([$"Item Level: {baseType?.Level ?? 1}"]);
        Section(rest.Select(WithoutRanges));
        return (itemClass, text.ToString().TrimEnd());

        void Section(IEnumerable<string> content)
        {
            var section = string.Join('\n', content);
            if (section.Length > 0) text.Append("--------\n").Append(section).Append('\n');
        }
    }

    /// <summary>The name of a magic item has its base in it: "Seething Ruby Charm of the Fox".</summary>
    private BaseItemInfo? FindInName(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var count = words.Length; count > 0; count--)
        {
            for (var start = 0; start + count <= words.Length; start++)
            {
                if (gameData.FindBase(string.Join(' ', words.Skip(start).Take(count))) is { } found) return found;
            }
        }

        return null;
    }

    /// <summary>A value can be in the line below its name.</summary>
    private static IEnumerable<string> JoinValues(IEnumerable<string> lines)
    {
        string? name = null;
        foreach (var line in lines)
        {
            if (name == null && line.EndsWith(':'))
            {
                name = line;
                continue;
            }

            yield return name == null ? line : $"{name} {line}";
            name = null;
        }
    }

    /// <summary>For uniques the site shows what they can have, and not what this one has. The middle is the best guess: "+(100-150)" is "+125".</summary>
    private static string WithoutRanges(string line) => RangeExpression().Replace(line, x =>
    {
        var low = double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture);
        var high = double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture);
        return Math.Round((low + high) / 2, x.Value.Contains('.') ? 1 : 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);
    });

    private readonly record struct Tooltip(string ItemClass, string Text, int Set, int X);

    /// <summary>"Energy Shield: 64", but not "Bonded: 10% increased Damage".</summary>
    [GeneratedRegex(@"^(?!Requires|Bonded|Grants)[A-Z][A-Za-z ]{2,30}:\s*[+\d(]")]
    private static partial Regex ValueExpression();

    [GeneratedRegex(@"\((-?\d+(?:\.\d+)?)\s*[-–]\s*(-?\d+(?:\.\d+)?)\)")]
    private static partial Regex RangeExpression();
}
