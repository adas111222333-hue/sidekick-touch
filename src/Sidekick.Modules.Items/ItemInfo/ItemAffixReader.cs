using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser.Items;

namespace Sidekick.Modules.Items.ItemInfo;

/// <summary>
/// Reads the affixes with their tiers and ranges from the detailed text of an item, which the game copies while Alt is held.
/// </summary>
public static partial class ItemAffixReader
{
    /// <summary>
    /// Reads the affixes.
    /// </summary>
    /// <param name="itemText">The text of the item, before it was cleaned up.</param>
    /// <returns>The affixes in the order of the text, or none when the text has no details.</returns>
    public static IReadOnlyList<ItemAffix> Read(string itemText)
    {
        var affixes = new List<ItemAffix>();
        Match? header = null;
        var lines = new List<string>();
        foreach (var line in itemText.Split('\n').Select(x => x.Trim()).Append("--------"))
        {
            if (line.StartsWith('{') || line.StartsWith("----", StringComparison.Ordinal))
            {
                if (header != null)
                {
                    affixes.Add(Create(header, lines));
                }

                header = HeaderRegex().Match(line) is { Success: true } match ? match : null;
                lines = [];
            }
            else if (header != null && line.Length > 0 && !line.StartsWith('('))
            {
                // Lines in brackets only explain a word.
                lines.Add(line.Replace(" — Unscalable Value", string.Empty));
            }
        }

        return affixes;
    }

    /// <summary>
    /// Gets how many prefixes and how many suffixes an item can have, or null when that isn't known for its kind. It is the same number for both.
    /// </summary>
    /// <param name="item">The item.</param>
    public static int? GetMostOfEach(Item item) => (item.Properties.Rarity, item.ItemClass?.Type) switch
    {
        (_, null) => null,
        (Rarity.Magic, _) => 1,
        (Rarity.Rare, ItemClass.Jewel or ItemClass.Tablet) => 2,
        (Rarity.Rare, ItemClass.Map) => 3,
        (Rarity.Rare, { } type) when Gear.Contains(type) || item.ItemClass.IsWeapon() => 3,
        _ => null,
    };

    private static readonly ItemClass[] Gear =
    [
        ItemClass.Helmet, ItemClass.BodyArmour, ItemClass.Gloves, ItemClass.Boots, ItemClass.Belt, ItemClass.Ring, ItemClass.Amulet,
        ItemClass.Quiver, ItemClass.Shield, ItemClass.Buckler, ItemClass.Focus, ItemClass.Trap,
    ];

    private static ItemAffix Create(Match header, IReadOnlyList<string> lines) => new(
        Enum.Parse<AffixKind>(header.Groups["kind"].Value),
        header.Groups["name"].Value,
        int.TryParse(header.Groups["tier"].Value, out var tier) ? tier : null,
        header.Groups["origin"].Value.Trim() is { Length: > 0 } origin ? origin : null,
        lines,
        [.. lines.SelectMany(line => RollRegex().Matches(line)).Select(match => new AffixRoll(Parse(match.Groups[1]), Parse(match.Groups[2]), Parse(match.Groups[3])))]);

    private static double Parse(Group group) => double.TryParse(group.Value.Replace(",", string.Empty), CultureInfo.InvariantCulture, out var number) ? number : 0;

    [GeneratedRegex("""^\{ ?(?<origin>[A-Za-z ]*?) ?(?<kind>Prefix|Suffix|Unique) Modifier(?: "(?<name>[^"]*)")?(?: \((?:Tier|Rank): (?<tier>\d+)[^)]*\))?""")]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(@"([+-]?\d[\d,.]*)\(([+-]?\d[\d,.]*?)-([+-]?\d[\d,.]*)\)")]
    private static partial Regex RollRegex();
}
