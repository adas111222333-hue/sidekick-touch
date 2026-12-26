using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Small values in the data of Mobalytics that can be written in several ways.
/// </summary>
internal static partial class MobalyticsValues
{
    /// <summary>
    /// The weapon sets of a skill. The page shows a badge such as "Set II" on some skills. The name of the value behind it isn't documented,
    /// so anything about weapon sets is read.
    /// </summary>
    /// <param name="item">The skill.</param>
    public static WeaponSets ReadWeaponSets(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return WeaponSets.None;

        var result = WeaponSets.None;
        foreach (var property in item.EnumerateObject())
        {
            if (SetNameExpression().IsMatch(property.Name)) result |= ToWeaponSets(property.Value);
        }

        return result;
    }

    /// <summary>The spirit the author gives for a skill, or null.</summary>
    /// <param name="item">The skill.</param>
    public static int? ReadSpirit(JsonElement item) => item.ValueKind != JsonValueKind.Object
        ? null
        : item.EnumerateObject().Where(x => x.Name.Contains("spirit", StringComparison.OrdinalIgnoreCase)).Select(x => item.Number(x.Name)).FirstOrDefault(x => x > 0);

    /// <summary>The author's note on anything, or null.</summary>
    /// <param name="item">The thing.</param>
    public static string? ReadNote(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object) return null;

        foreach (var name in (string[])["note", "notes", "description", "comment"])
        {
            if (RichText.FromJson(item.At(name)) is { Length: > 0 } text) return text;
        }

        return null;
    }

    /// <summary>The short name of a thing: lists hold either the name itself or an object with it.</summary>
    /// <param name="item">The entry.</param>
    public static string? GetSlug(JsonElement item) => item.ValueKind == JsonValueKind.String ? item.GetString() : item.Text("slug") ?? item.Text("nodeSlug");

    /// <summary>An attribute from "str", "dex" or "int".</summary>
    /// <param name="text">The text.</param>
    public static GameAttribute? ToAttribute(string? text) => text?.ToLowerInvariant() switch
    {
        "str" or "strength" => GameAttribute.Strength,
        "dex" or "dexterity" => GameAttribute.Dexterity,
        "int" or "intelligence" => GameAttribute.Intelligence,
        _ => null,
    };

    /// <summary>"supportrapidattacksplayertwo" to "Rapidattacks II", for things that are newer than the app.</summary>
    /// <param name="slug">The short name.</param>
    public static string ToName(string slug)
    {
        var text = slug.ToLowerInvariant();
        var tier = text.EndsWith("three", StringComparison.Ordinal) ? " III" : text.EndsWith("two", StringComparison.Ordinal) ? " II" : "";
        text = TierExpression().Replace(text, "");
        text = AffixExpression().Replace(text, "").Replace('-', ' ').Trim();
        return text.Length == 0 ? slug : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text) + tier;
    }

    private static WeaponSets ToWeaponSets(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                return FromNumber(value.TryGetInt32(out var number) ? number : 0);
            case JsonValueKind.String:
                return SetValueExpression().Replace(NameKey.Of(value.GetString()), "") switch
                {
                    "1" or "i" or "one" => WeaponSets.Set1,
                    "2" or "ii" or "two" => WeaponSets.Set2,
                    "3" or "iii" or "three" => WeaponSets.Set3,
                    "both" or "all" or "12" => WeaponSets.Both,
                    _ => WeaponSets.None,
                };
            case JsonValueKind.Array:
                return value.EnumerateArray().Aggregate(WeaponSets.None, (sets, x) => sets | ToWeaponSets(x));
            case JsonValueKind.Object:
                return value.EnumerateObject().Where(x => x.Value.ValueKind == JsonValueKind.True).Aggregate(WeaponSets.None, (sets, x) => sets | FromNumber(GetLastDigit(x.Name)));
            default:
                return WeaponSets.None;
        }

        static int GetLastDigit(string text) => text.Length > 0 && char.IsAsciiDigit(text[^1]) ? text[^1] - '0' : 0;

        static WeaponSets FromNumber(int number) => number switch
        {
            1 => WeaponSets.Set1,
            2 => WeaponSets.Set2,
            3 => WeaponSets.Set3,
            _ => WeaponSets.None,
        };
    }

    // "weaponSet", "setNumber", "activeSets", but not "asset" or "offset".
    [GeneratedRegex("^set|Set(?!tings)|_set", RegexOptions.CultureInvariant)]
    private static partial Regex SetNameExpression();

    [GeneratedRegex("^(?:weapon|gear|equipment)?sets?")]
    private static partial Regex SetValueExpression();

    [GeneratedRegex("(?:one|two|three|four|five)$")]
    private static partial Regex TierExpression();

    [GeneratedRegex("^(?:support|summon)|player$")]
    private static partial Regex AffixExpression();
}
