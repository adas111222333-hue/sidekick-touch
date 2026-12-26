using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads .build files of the game's own Build Planner. A file is one stage, guides usually come with one for each part of the game.
/// </summary>
internal sealed partial class BuildFileParser(BuildGameData gameData)
{
    /// <summary>The slots by the names in the files. Some tools write them without the number.</summary>
    private static readonly Dictionary<string, GearSlot> Slots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Weapon1"] = GearSlot.Weapon1,
        ["Weapon"] = GearSlot.Weapon1,
        ["Offhand1"] = GearSlot.Offhand1,
        ["Offhand"] = GearSlot.Offhand1,
        ["Weapon2"] = GearSlot.Weapon2,
        ["Offhand2"] = GearSlot.Offhand2,
        ["Weapon3"] = GearSlot.Weapon3,
        ["Offhand3"] = GearSlot.Offhand3,
        ["Helm1"] = GearSlot.Helmet,
        ["Helm"] = GearSlot.Helmet,
        ["BodyArmour1"] = GearSlot.BodyArmour,
        ["BodyArmour"] = GearSlot.BodyArmour,
        ["Gloves1"] = GearSlot.Gloves,
        ["Gloves"] = GearSlot.Gloves,
        ["Boots1"] = GearSlot.Boots,
        ["Boots"] = GearSlot.Boots,
        ["Amulet1"] = GearSlot.Amulet,
        ["Amulet"] = GearSlot.Amulet,
        ["Ring1"] = GearSlot.Ring1,
        ["Ring"] = GearSlot.Ring1,
        ["Ring2"] = GearSlot.Ring2,
        ["Ring3"] = GearSlot.Ring3,
        ["Belt1"] = GearSlot.Belt,
        ["Belt"] = GearSlot.Belt,
        ["Flask2"] = GearSlot.ManaFlask,
        ["Charm1"] = GearSlot.Charm1,
        ["Charm2"] = GearSlot.Charm2,
        ["Charm3"] = GearSlot.Charm3,
    };

    /// <summary>True when a text looks like the content of a .build file.</summary>
    /// <param name="text">The text.</param>
    public static bool IsBuildFile(string text)
    {
        if (!text.TrimStart().StartsWith('{')) return false;

        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            return root.At("passives") != null || root.At("skills") != null || root.At("inventory_slots") != null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Reads files into one guide.</summary>
    /// <param name="files">The name (without folder, can be null) and content of each file.</param>
    /// <returns>The guide without level ranges, or null when no file could be read.</returns>
    public BuildGuide? Parse(IReadOnlyList<(string? Name, string Content)> files)
    {
        var parsed = new List<(string? FileName, JsonDocument Document)>();
        var warnings = new List<string>();
        try
        {
            foreach (var (name, content) in files)
            {
                if (!IsBuildFile(content))
                {
                    warnings.Add($"{name ?? "A file"} is not a build file and was left out.");
                    continue;
                }

                parsed.Add((name == null ? null : Path.GetFileNameWithoutExtension(name), JsonDocument.Parse(content)));
            }

            if (parsed.Count == 0) return null;

            // Files are named by stage, sometimes with a number in front for the order.
            parsed = parsed.OrderBy(x => x.FileName, NaturalOrder.Instance).ToList();
            var names = parsed.Select(x => (File: x.FileName, Build: x.Document.RootElement.Text("name"))).ToList();
            var guideName = GetGuideName(names);
            var stages = parsed.Select((x, index) => ReadStage(x.Document.RootElement, GetStageName(names[index], guideName, index), index, warnings)).ToList();
            var first = parsed[0].Document.RootElement;
            return new BuildGuide
            {
                Id = "file-" + Hash(guideName + first.Text("author") + first.Text("ascendancy")),
                Name = guideName,
                Author = first.Text("author"),
                Url = LinkExpression().Match(first.Text("description") ?? "") is { Success: true } link ? link.Value : null,
                Source = GuideSource.BuildFile,
                Ascendancy = parsed.Select(x => x.Document.RootElement.Text("ascendancy")).FirstOrDefault(x => x != null),
                Notes = RichText.FromGameMarkup(first.Text("description")) is { Length: > 0 } text ? [new GuideNote("About this build", text)] : [],
                Stages = stages,
                Warnings = warnings,
            };
        }
        finally
        {
            foreach (var (_, document) in parsed) document.Dispose();
        }
    }

    /// <summary>A short id that is the same for the same text.</summary>
    /// <param name="text">The text.</param>
    public static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];

    private BuildStage ReadStage(JsonElement build, string name, int index, List<string> warnings)
    {
        var unknown = 0;
        var passives = new List<StagePassive>();
        foreach (var item in build.Items("passives"))
        {
            if (gameData.FindPassive(GetId(item)) is not { } node)
            {
                unknown++;
                continue;
            }

            passives.Add(new StagePassive
            {
                NodeId = node.Id,
                WeaponSet = item.Number("weapon_set") is >= 1 and <= 3 and var set ? set : 0,
                FromLevel = GetInterval(item).From,
                Note = GetNote(item),
                IsPriority = GetNote(item) != null,
            });
        }

        if (unknown > 0) warnings.Add($"{name}: {unknown} passives are not in the current tree. The file may be for an older version of the game.");

        var skills = build.Items("skills").Select(ReadSkill).ToList();
        var unknownGems = skills.Where(x => x.GemId == null).Select(x => x.Name).Concat(skills.SelectMany(x => x.Supports).Where(x => x.GemId == null).Select(x => x.Name)).Distinct().ToList();
        if (unknownGems.Count > 0) warnings.Add($"{name}: unknown gems {string.Join(", ", unknownGems.Take(6))}.");

        return new BuildStage
        {
            Id = $"stage-{index + 1}",
            Name = name,
            Notes = index > 0 && RichText.FromGameMarkup(build.Text("description")) is { Length: > 0 } text ? [new GuideNote(name, text)] : [],
            Skills = skills,
            Passives = passives.Where(x => gameData.FindPassive(x.NodeId)?.IsAscendancy != true).ToList(),
            AscendancyPassives = passives.Where(x => gameData.FindPassive(x.NodeId)?.IsAscendancy == true).ToList(),
            Gear = build.Items("inventory_slots").Select(ReadItem).OfType<StageItem>().ToList(),
        };
    }

    private StageSkill ReadSkill(JsonElement item)
    {
        var id = GetId(item) ?? "";
        var gem = gameData.FindGem(id);
        var (from, to) = GetInterval(item);
        return new StageSkill
        {
            GemId = gem?.Id,
            Name = gem?.Name ?? GetFallbackName(id),
            Kind = gem?.Kind ?? GemKind.Unknown,
            FromLevel = from,
            ToLevel = to,
            Note = GetNote(item),
            Supports = item.Items("support_skills").Select(ReadSupport).ToList(),
        };
    }

    private StageSupport ReadSupport(JsonElement item)
    {
        var id = GetId(item) ?? "";
        var gem = gameData.FindGem(id);
        return new StageSupport
        {
            GemId = gem?.Id,
            Name = gem?.Name ?? GetFallbackName(id),
            Kind = gem?.Kind ?? GemKind.Unknown,
            FromLevel = GetInterval(item).From,
            Note = GetNote(item),
        };
    }

    private StageItem? ReadItem(JsonElement item)
    {
        var inventory = item.Text("inventory_id");
        var column = item.Number("slot_x") ?? 0;
        GearSlot slot;
        if (inventory is "Flask1")
        {
            // The belt is one row: life flask, mana flask, then the charms.
            slot = column switch
            {
                0 => GearSlot.LifeFlask,
                1 => GearSlot.ManaFlask,
                2 => GearSlot.Charm1,
                3 => GearSlot.Charm2,
                _ => GearSlot.Charm3,
            };
        }
        else if (inventory == null || !Slots.TryGetValue(inventory, out slot))
        {
            return null;
        }

        var unique = gameData.FindUnique(item.Text("unique_name"));
        var lines = RichText.FromGameMarkup(item.Text("additional_text")).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        BaseItemInfo? baseType = null;
        if (lines.Count > 0)
        {
            // Exports of web sites start with the unique or the base type, then the stats as a numbered list.
            var title = AttributeHintExpression().Replace(lines[0], "").Trim();
            var titleUnique = unique == null ? gameData.FindUnique(title) : null;
            unique ??= titleUnique;
            baseType = titleUnique == null && title.Split(' ').Length <= 5 ? gameData.FindBase(title) : null;
            if (titleUnique != null || baseType != null && string.Equals(baseType.Name, title, StringComparison.OrdinalIgnoreCase)) lines.RemoveAt(0);
        }

        baseType ??= gameData.FindBase(unique?.BaseType);
        var stats = lines.Select(x => NumberedExpression().Match(x)).Where(x => x.Success).Select(x => GearText.ToStat(x.Groups[1].Value)).ToList();
        var note = string.Join("\n", lines.Where(x => !NumberedExpression().IsMatch(x)));
        return new StageItem
        {
            Slot = slot,
            UniqueName = unique?.Name ?? item.Text("unique_name"),
            BaseType = baseType?.Name,
            ItemClass = baseType?.ItemClass ?? unique?.ItemClass,
            Stats = unique != null ? [] : stats,
            FromLevel = GetInterval(item).From,
            Note = note.Length > 0 ? note : null,
        };
    }

    private static string? GetId(JsonElement item) => item.ValueKind == JsonValueKind.String ? item.GetString() : item.Text("id");

    private static string? GetNote(JsonElement item) => item.ValueKind == JsonValueKind.Object && RichText.FromGameMarkup(item.Text("additional_text")) is { Length: > 0 } text ? text : null;

    /// <summary>The levels are a list of two numbers, or only the first one. The full range says nothing.</summary>
    private static (int? From, int? To) GetInterval(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object || item.At("level_interval") is not { } value) return (null, null);

        var numbers = value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number).Select(x => (int)x.GetDouble()).ToList() : item.Number("level_interval") is { } single ? [single] : [];
        return (numbers.Count > 0 && numbers[0] > 1 ? numbers[0] : null, numbers.Count > 1 && numbers[1] < 100 ? numbers[1] : null);
    }

    private static string GetFallbackName(string id) => CamelExpression().Replace(PrefixExpression().Replace(id[(id.LastIndexOf('/') + 1)..], ""), " $1").Trim() is { Length: > 0 } name ? name : "Unknown gem";

    /// <summary>What the names of all files have in common, e.g. "Giga Bonk" of "Giga Bonk - Act 1" and "Giga Bonk - Endgame".</summary>
    private static string GetGuideName(List<(string? File, string? Build)> names)
    {
        var builds = names.Select(x => x.Build).OfType<string>().Distinct().ToList();
        if (builds.Count == 1) return builds[0];

        var all = builds.Count == names.Count ? builds : names.Select(x => x.File ?? x.Build ?? "").ToList();
        if (all.Count == 1) return all[0].Length > 0 ? all[0] : "Imported build";

        var separated = all.Select(x => x.Split(" - ", StringSplitOptions.TrimEntries)).ToList();
        var common = separated[0].Where(part => separated.All(x => x.Contains(part)) && !int.TryParse(part, out _)).ToList();
        return common.Count > 0 ? string.Join(" - ", common) : builds.FirstOrDefault() ?? "Imported build";
    }

    private static string GetStageName((string? File, string? Build) name, string guideName, int index)
    {
        // The name in the file is the better one, unless it is the same in all of them.
        var text = name.Build != null && name.Build != guideName ? name.Build : name.File ?? name.Build ?? "";
        var parts = text.Split(" - ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(x => x != guideName && !int.TryParse(x, out _)).ToList();
        if (parts.Count > 0) return string.Join(" - ", parts);

        return text.Length > 0 ? text : $"Stage {index + 1}";
    }

    [GeneratedRegex(@"https?://[^\s""<>]+")]
    private static partial Regex LinkExpression();

    [GeneratedRegex(@"\s+\((?:Str|Dex|Int)(?:/(?:Str|Dex|Int))* Base\)$", RegexOptions.IgnoreCase)]
    private static partial Regex AttributeHintExpression();

    [GeneratedRegex(@"^(?:\d+[.)]|[-•*])\s+(.+)$")]
    private static partial Regex NumberedExpression();

    [GeneratedRegex("([A-Z])")]
    private static partial Regex CamelExpression();

    [GeneratedRegex("^(?:SkillGem|SupportGem)")]
    private static partial Regex PrefixExpression();
}
