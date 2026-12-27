using System.Text.RegularExpressions;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Guides;

/// <summary>
/// Finds what the author wrote about an item, a gem or a passive, to show it right there. Nobody remembers a long guide in front of a shop.
/// </summary>
public static partial class GuideMentions
{
    /// <summary>A heading can stand above a whole chapter, and only its start is about the heading.</summary>
    private const int MostUnderHeading = 10;

    /// <summary>What authors call the slots.</summary>
    private static readonly Dictionary<GearSlot, string[]> SlotWords = new()
    {
        [GearSlot.Helmet] = ["helmet", "helm"],
        [GearSlot.BodyArmour] = ["body armour", "body armor", "chest", "chestpiece"],
        [GearSlot.Gloves] = ["gloves", "glove"],
        [GearSlot.Boots] = ["boots", "boot"],
        [GearSlot.Amulet] = ["amulet", "neck", "necklace"],
        [GearSlot.Belt] = ["belt"],
        [GearSlot.Ring1] = ["ring"],
        [GearSlot.Ring2] = ["ring"],
        [GearSlot.Ring3] = ["ring"],
        [GearSlot.LifeFlask] = ["life flask"],
        [GearSlot.ManaFlask] = ["mana flask"],
        [GearSlot.Charm1] = ["charm"],
        [GearSlot.Charm2] = ["charm"],
        [GearSlot.Charm3] = ["charm"],
    };

    /// <summary>What the guide says about a gear slot: the slot itself, the kind of weapon and the items it wants there.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="slot">The slot.</param>
    public static IReadOnlyList<GuideMention> Find(BuildGuide guide, BuildStage stage, GearSlot slot)
    {
        var gear = stage.GetGear(slot).ToList();
        var words = slot.IsWeapon()
            ? gear.Select(x => x.ItemClass).OfType<string>().Select(GetSingular).Concat(slot.IsMainHand() ? ["weapon"] : ["weapon", "off hand", "offhand", "off-hand"])
            : SlotWords.GetValueOrDefault(slot, []);

        // Some of it is a note of the item already.
        var notes = string.Join('\n', gear.Select(x => x.Note));
        return Find(guide, stage, words.Concat(gear.SelectMany(x => new[] { x.UniqueName, x.BaseType, x.Anointment }).OfType<string>()))
            .Where(x => !x.Blocks.All(block => notes.Contains(GetText(block), StringComparison.Ordinal)))
            .ToList();
    }

    /// <summary>What the guide says about some words.</summary>
    /// <param name="guide">The guide.</param>
    /// <param name="stage">The stage, whose texts come first.</param>
    /// <param name="words">The words, e.g. the name of a gem. One of them is enough.</param>
    public static IReadOnlyList<GuideMention> Find(BuildGuide guide, BuildStage stage, IEnumerable<string> words)
    {
        var names = words.Select(x => LevelExpression().Replace(x.Trim(), "")).Where(x => x.Length > 2).Distinct(StringComparer.OrdinalIgnoreCase).Select(Regex.Escape).ToList();
        if (names.Count == 0) return [];

        // The words come from a file, so a strange one must not take forever.
        var expression = new Regex($@"(?<![\w'’]){(names.Count == 1 ? names[0] : $"(?:{string.Join('|', names)})")}(?:e?s)?(?![\w])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
        try
        {
            return stage.Notes.Concat(guide.Notes)
                .DistinctBy(x => x.Text)
                .Select(x => new GuideMention(x.Title, FindBlocks(GuideBlock.Read(x), expression)))
                .Where(x => x.Blocks.Count > 0)
                .ToList();
        }
        catch (RegexMatchTimeoutException)
        {
            return [];
        }
    }

    /// <summary>The words of a line without its marks.</summary>
    /// <param name="block">The line.</param>
    public static string GetText(GuideBlock block) => string.Concat(block.Runs.Select(x => x.Text));

    private static List<GuideBlock> FindBlocks(IReadOnlyList<GuideBlock> blocks, Regex words)
    {
        var chosen = new SortedSet<int>();
        for (var i = 0; i < blocks.Count; i++)
        {
            var text = GetText(blocks[i]);
            if (!words.IsMatch(text)) continue;

            chosen.Add(i);
            switch (blocks[i].Kind)
            {
                case GuideBlockKind.Heading:
                    for (var next = i + 1; next < blocks.Count && next <= i + MostUnderHeading && blocks[next].Kind != GuideBlockKind.Heading; next++) chosen.Add(next);
                    break;

                case GuideBlockKind.Paragraph when IsIntroduction(blocks, i):
                    for (var next = i + 1; next < blocks.Count && IsItem(blocks[next]); next++) chosen.Add(next);
                    break;

                case GuideBlockKind.Item or GuideBlockKind.SubItem:
                    for (var next = i + 1; blocks[i].Kind == GuideBlockKind.Item && next < blocks.Count && blocks[next].Kind == GuideBlockKind.SubItem; next++) chosen.Add(next);

                    // "Look for:" above a list says what its entries mean.
                    var start = i;
                    while (start > 0 && IsItem(blocks[start])) start--;
                    if (IsIntroduction(blocks, start)) chosen.Add(start);
                    break;
            }
        }

        return chosen.Select(x => blocks[x]).ToList();
    }

    private static bool IsIntroduction(IReadOnlyList<GuideBlock> blocks, int index) => blocks[index].Kind == GuideBlockKind.Paragraph && index + 1 < blocks.Count && IsItem(blocks[index + 1]) && GetText(blocks[index]).TrimEnd().EndsWith(':');

    private static bool IsItem(GuideBlock block) => block.Kind is GuideBlockKind.Item or GuideBlockKind.SubItem;

    private static string GetSingular(string itemClass) => itemClass switch
    {
        "Quarterstaves" => "quarterstaff",
        "Staves" => "staff",
        "Foci" => "focus",
        _ => HandExpression().Replace(itemClass, "").TrimEnd('s').ToLowerInvariant(),
    };

    /// <summary>"Brutality II" is only "Brutality" for most authors.</summary>
    [GeneratedRegex(@"\s+(?:I{1,3}|IV|V)$")]
    private static partial Regex LevelExpression();

    [GeneratedRegex(@"^(?:One|Two) Hand |^(?:Tower|Crest) ")]
    private static partial Regex HandExpression();
}
