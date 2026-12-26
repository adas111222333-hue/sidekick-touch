using System.Globalization;
using System.Text;
using System.Text.Json;
using Sidekick.Apis.Poe.Trade.Models;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Providers.Extensions;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Writes an item of the trade site the way the game copies items, so everything that reads copied items can read it as well.
/// </summary>
internal static class TradeItemText
{
    private const string Separator = "--------";

    /// <summary>
    /// The numbers the trade site uses for the kinds of damage in one line.
    /// </summary>
    private static readonly Dictionary<int, string> DamageTypes = new()
    {
        [4] = "Fire Damage",
        [5] = "Cold Damage",
        [6] = "Lightning Damage",
        [7] = "Chaos Damage",
    };

    /// <summary>
    /// Writes an item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="itemClass">Its class in English, like "Rings". The trade site doesn't say it.</param>
    public static string Create(ApiItem item, string itemClass)
    {
        var text = new StringBuilder();
        text.Append("Item Class: ").Append(itemClass).Append('\n');
        text.Append("Rarity: ").Append(item.Rarity is Rarity.Unknown ? Rarity.Rare : item.Rarity).Append('\n');
        if (!string.IsNullOrWhiteSpace(item.Name))
        {
            text.Append(item.Name.RemoveSquareBrackets()).Append('\n');
        }

        text.Append((item.BaseType ?? item.TypeLine ?? string.Empty).RemoveSquareBrackets()).Append('\n');
        AddSection(item.Properties.SelectMany(GetProperty));
        AddSection(item.Requirements.SelectMany(GetProperty).ToList() is { Count: > 0 } requirements ? requirements.Prepend("Requirements:") : []);
        AddSection(item.Sockets.Count > 0 ? [$"Sockets: {string.Join(' ', item.Sockets.Select(_ => "S"))}"] : []);
        AddSection([$"Item Level: {item.ItemLevel}"]);
        AddSection(GetStats(item.EnchantMods, " (enchant)"));
        AddSection(GetStats(item.RuneMods, " (rune)"));
        AddSection(GetStats(item.ImplicitMods, " (implicit)"));
        AddSection(item.GrantedSkills.SelectMany(GetProperty).Select(x => x.StartsWith("Grants Skill", StringComparison.Ordinal) ? x : $"Grants Skill: {x}"));
        AddSection(item.Identified
                       ?
                       [
                           .. GetStats(item.FracturedMods, " (fractured)"),
                           .. GetStats(item.ExplicitMods, string.Empty),
                           .. GetStats(item.MutatedMods, string.Empty),
                           .. GetStats(item.CraftedMods, " (crafted)"),
                           .. GetStats(item.DesecratedMods, " (desecrated)"),
                       ]
                       : ["Unidentified"]);
        AddSection(item.TwiceCorrupted ? ["Twice Corrupted"] : item.Corrupted ? ["Corrupted"] : []);
        AddSection(item.Sanctified ? ["Sanctified"] : []);
        AddSection(item.Mirrored ? ["Mirrored"] : []);
        return text.ToString().TrimEnd();

        void AddSection(IEnumerable<string> lines)
        {
            var content = string.Join('\n', lines);
            if (content.Length > 0)
            {
                text.Append(Separator).Append('\n').Append(content).Append('\n');
            }
        }
    }

    /// <summary>
    /// Gets the stats of an item as text.
    /// </summary>
    /// <param name="item">The item.</param>
    public static IEnumerable<string> GetStats(ApiItem item) => GetStats([.. item.ImplicitMods, .. item.FracturedMods, .. item.ExplicitMods, .. item.MutatedMods, .. item.CraftedMods, .. item.DesecratedMods], string.Empty);

    private static IEnumerable<string> GetStats(IEnumerable<ApiItemModifier> modifiers, string ending) => modifiers
        .Select(x => x.Description?.RemoveSquareBrackets())
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .SelectMany(x => x!.Split('\n'))
        .Select(x => x + ending);

    private static IEnumerable<string> GetProperty(ApiItemLineContent property)
    {
        var name = property.Name?.RemoveSquareBrackets() ?? string.Empty;
        var values = property.Values
            .Where(x => x.Count > 0)
            .Select(x => (Text: x[0].ToString(), Type: x.Count > 1 && x[1].ValueKind == JsonValueKind.Number ? x[1].GetInt32() : 0))
            .ToList();
        if (values.Count == 0 || name.Length == 0)
        {
            return name.Length == 0 ? [] : [name];
        }

        // One line for all elements here, but one for each in the game.
        if (values.All(x => DamageTypes.ContainsKey(x.Type)))
        {
            return values.Select(x => $"{DamageTypes[x.Type]}: {x.Text}");
        }

        if (name.Contains("{0}", StringComparison.Ordinal))
        {
            for (var i = 0; i < values.Count; i++)
            {
                name = name.Replace(string.Create(CultureInfo.InvariantCulture, $"{{{i}}}"), values[i].Text);
            }

            return [name];
        }

        return [$"{name}: {string.Join(", ", values.Select(x => x.Text))}"];
    }
}
