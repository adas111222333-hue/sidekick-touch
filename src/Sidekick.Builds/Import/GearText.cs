using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads wanted stats out of the author's words. Many guides only write "Boots: Movement Speed &gt; Resists &gt; Life".
/// </summary>
internal static partial class GearText
{
    private static readonly (string Word, GearSlot[] Slots)[] SlotWords =
    [
        ("off hand", [GearSlot.Offhand1]),
        ("off-hand", [GearSlot.Offhand1]),
        ("offhand", [GearSlot.Offhand1]),
        ("shield", [GearSlot.Offhand1]),
        ("focus", [GearSlot.Offhand1]),
        ("quiver", [GearSlot.Offhand1]),
        ("weapon", [GearSlot.Weapon1]),
        ("main hand", [GearSlot.Weapon1]),
        ("helmet", [GearSlot.Helmet]),
        ("helm", [GearSlot.Helmet]),
        ("body armour", [GearSlot.BodyArmour]),
        ("body armor", [GearSlot.BodyArmour]),
        ("chest", [GearSlot.BodyArmour]),
        ("body", [GearSlot.BodyArmour]),
        ("glove", [GearSlot.Gloves]),
        ("boot", [GearSlot.Boots]),
        ("amulet", [GearSlot.Amulet]),
        ("ring", [GearSlot.Ring1, GearSlot.Ring2]),
        ("belt", [GearSlot.Belt]),
    ];

    /// <summary>Makes a wanted stat out of a line.</summary>
    /// <param name="text">The line, e.g. "50% increased Spell Damage" or "+(80-99) to maximum Life".</param>
    /// <param name="isRequired">True when the author marks it.</param>
    public static WantedStat ToStat(string text, bool isRequired = false)
    {
        text = text.Trim().TrimEnd('.', ',');
        var numbers = NumberExpression().Matches(text);
        return new WantedStat
        {
            Text = text,
            Value = numbers.Count == 1 && double.TryParse(numbers[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null,
            IsRequired = isRequired,
        };
    }

    /// <summary>
    /// Adds the stats of lines such as "Boots: Movement Speed > Life" to slots that have none, and adds slots the guide only has as text.
    /// </summary>
    /// <param name="gear">The items of the stage.</param>
    /// <param name="notes">The texts of the stage.</param>
    public static IReadOnlyList<StageItem> AddStatsFromNotes(IReadOnlyList<StageItem> gear, IEnumerable<GuideNote> notes)
    {
        var result = gear.ToList();
        var handled = new HashSet<GearSlot>();
        foreach (var line in notes.SelectMany(x => x.Text.Split('\n')))
        {
            if (ReadPriority(line) is not { } priority) continue;

            foreach (var slot in priority.Slots.Where(handled.Add))
            {
                var index = result.FindIndex(x => x.Slot == slot);
                if (index < 0)
                {
                    result.Add(new StageItem
                    {
                        Slot = slot,
                        Stats = priority.Stats,
                    });
                }
                else if (result[index].Stats.Count == 0 && result[index].UniqueName == null)
                {
                    result[index] = result[index] with
                    {
                        Stats = priority.Stats,
                    };
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Gives uniques what the texts say about them. Authors explain an item once in a text, e.g. which flasks to use with a belt, and not in the slot.
    /// </summary>
    /// <param name="gear">The items of the stage.</param>
    /// <param name="notes">The texts of the stage.</param>
    public static IReadOnlyList<StageItem> AddNotesFromTexts(IReadOnlyList<StageItem> gear, IReadOnlyList<GuideNote> notes) => gear.Select(x => x with
    {
        Note = x.Note ?? FindLines(x.UniqueName, notes),
    }).ToList();

    /// <summary>The same for unique jewels.</summary>
    /// <param name="jewels">The jewels of the stage.</param>
    /// <param name="notes">The texts of the stage.</param>
    public static IReadOnlyList<StageJewel> AddNotesFromTexts(IReadOnlyList<StageJewel> jewels, IReadOnlyList<GuideNote> notes) => jewels.Select(x => x with
    {
        Note = x.Note ?? FindLines(x.UniqueName, notes),
    }).ToList();

    /// <summary>The lines with a name in them, or null. "For X:" at the end of a line belongs to the lines after it.</summary>
    private static string? FindLines(string? name, IReadOnlyList<GuideNote> notes)
    {
        const int MostLines = 6;
        if (string.IsNullOrWhiteSpace(name)) return null;

        var key = NameKey.Of(name);
        var result = new List<string>();
        foreach (var note in notes)
        {
            var lines = note.Text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (!NameKey.Of(lines[i]).Contains(key, StringComparison.Ordinal)) continue;

                result.Add(lines[i].Trim());
                var isHeading = lines[i].TrimEnd().EndsWith(':') || NameKey.Of(lines[i]).Length <= key.Length + 3;
                while (isHeading && i + 1 < lines.Length && lines[i + 1].Trim().Length > 0) result.Add(lines[++i].Trim());
            }
        }

        // A line with nothing but the name says nothing.
        return result.Count == 0 || result.All(x => NameKey.Of(x) == key) ? null : string.Join('\n', result.Distinct().Take(MostLines));
    }

    /// <summary>Reads a line such as "Helmet/Body Armour: Resists > Life > Armour", or returns null.</summary>
    /// <param name="line">The line.</param>
    internal static (IReadOnlyList<GearSlot> Slots, IReadOnlyList<WantedStat> Stats)? ReadPriority(string line)
    {
        var match = PriorityExpression().Match(line);
        if (!match.Success) return null;

        var list = match.Groups[2].Value;
        char[] separators = list.Contains('>') ? ['>', '='] : ['/'];
        if (!list.Contains(separators[0])) return null;

        var slots = new List<GearSlot>();
        foreach (var part in match.Groups[1].Value.ToLowerInvariant().Split('/', ',', '&', '+').SelectMany(x => x.Split(" and ")).Select(x => x.Trim()))
        {
            slots.AddRange(SlotWords.Where(x => part == x.Word || part == x.Word + "s").Select(x => x.Slots).FirstOrDefault([]));
        }

        var stats = list.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(x => x.Length is > 1 and < 80).Select(x => ToStat(x)).ToList();
        return slots.Count == 0 || stats.Count == 0 ? null : (slots, stats);
    }

    [GeneratedRegex(@"\d+(?:\.\d+)?")]
    private static partial Regex NumberExpression();

    [GeneratedRegex(@"^[\s\-•*]*([A-Za-z][A-Za-z /,&+\-]{2,40}?)\s*(?::|\s[\-–])\s*(.+)$")]
    private static partial Regex PriorityExpression();
}
