using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Items;

/// <summary>
/// Makes a text for the search box of shops and the stash in the game, that highlights items with the stats of a guide. The box understands
/// regular expressions.
/// </summary>
public static class ShopSearch
{
    /// <summary>The box cuts off longer texts. Newer versions of the game take more, but a text that was cut off finds nothing at all.</summary>
    private const int MaximumLength = 50;

    /// <summary>
    /// Lines as they are on items, with a short piece that only they have. The first that fits a stat of the guide is used.
    /// </summary>
    private static readonly (string Search, StatText Stat)[] Searches = new[]
    {
        ("ent sp", "10% increased Movement Speed"),
        ("um life", "+10 to maximum Life"),
        ("fire res", "+10% to Fire Resistance"),
        ("cold res", "+10% to Cold Resistance"),
        ("ning res", "+10% to Lightning Resistance"),
        ("chaos res", "+10% to Chaos Resistance"),
        ("to spi", "+10 to Spirit"),
        ("k speed", "10% increased Attack Speed"),
        ("st speed", "10% increased Cast Speed"),
        ("hit ch", "10% increased Critical Hit Chance"),
        ("ge bonus", "10% increased Critical Damage Bonus"),
        ("spell dam", "10% increased Spell Damage"),
        ("ysical dam", "10% increased Physical Damage"),
        ("ntal dam", "10% increased Elemental Damage"),
        ("ning dam", "10% increased Lightning Damage"),
        ("fire dam", "10% increased Fire Damage"),
        ("cold dam", "10% increased Cold Damage"),
        ("chaos dam", "10% increased Chaos Damage"),
        ("ysical dam", "Adds 1 to 2 Physical Damage"),
        ("ning dam", "Adds 1 to 2 Lightning Damage"),
        ("fire dam", "Adds 1 to 2 Fire Damage"),
        ("cold dam", "Adds 1 to 2 Cold Damage"),
        ("gy sh", "+10 to maximum Energy Shield"),
        ("evas", "10% increased Evasion Rating"),
        ("armour", "10% increased Armour"),
        ("stren", "+10 to Strength"),
        ("dext", "+10 to Dexterity"),
        ("intel", "+10 to Intelligence"),
        ("um mana", "+10 to maximum Mana"),
    }.Select(x => (x.Item1, new StatText(x.Item2))).ToArray();

    /// <summary>Makes the text.</summary>
    /// <param name="items">The wanted items, the most important first.</param>
    /// <returns>The text to paste, or null when the guide names no stats that can be searched for.</returns>
    public static string? Create(IEnumerable<StageItem> items)
    {
        // The most important stat of every item first, then the second of every item, and so on.
        var stats = items.SelectMany(x => x.Stats.Select((stat, index) => (stat.Text, Index: index))).OrderBy(x => x.Index).Select(x => new StatText(x.Text));
        var parts = new List<string>();
        var length = 2;
        foreach (var part in stats.SelectMany(GetSearches).Distinct())
        {
            if (length + part.Length + 1 > MaximumLength) continue;

            parts.Add(part);
            length += part.Length + 1;
        }

        return parts.Count == 0 ? null : $"\"{string.Join('|', parts)}\"";
    }

    private static IEnumerable<string> GetSearches(StatText stat)
    {
        // "Resistances" stands for several stats. All kinds have this in common.
        if (stat.IsResistance && Searches.Count(x => stat.IsGivenBy(x.Stat)) > 1) return ["resis"];

        return Searches.Where(x => stat.IsGivenBy(x.Stat)).Select(x => x.Search).Take(1);
    }
}
