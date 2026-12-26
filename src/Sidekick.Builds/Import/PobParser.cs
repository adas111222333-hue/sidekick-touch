using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads the XML of Path of Building 2, as a guide or as the player's own character.
/// </summary>
internal sealed partial class PobParser(BuildGameData gameData, ICampaignData campaign, RewardMatcher rewards)
{
    private static readonly Dictionary<string, GearSlot> Slots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Weapon 1"] = GearSlot.Weapon1,
        ["Weapon 2"] = GearSlot.Offhand1,
        ["Weapon 1 Swap"] = GearSlot.Weapon2,
        ["Weapon 2 Swap"] = GearSlot.Offhand2,
        ["Weapon 1 Set 3"] = GearSlot.Weapon3,
        ["Weapon 2 Set 3"] = GearSlot.Offhand3,
        ["Helmet"] = GearSlot.Helmet,
        ["Body Armour"] = GearSlot.BodyArmour,
        ["Gloves"] = GearSlot.Gloves,
        ["Boots"] = GearSlot.Boots,
        ["Amulet"] = GearSlot.Amulet,
        ["Ring 1"] = GearSlot.Ring1,
        ["Ring 2"] = GearSlot.Ring2,
        ["Ring 3"] = GearSlot.Ring3,
        ["Belt"] = GearSlot.Belt,
        ["Flask 1"] = GearSlot.LifeFlask,
        ["Flask 2"] = GearSlot.ManaFlask,
        ["Charm 1"] = GearSlot.Charm1,
        ["Charm 2"] = GearSlot.Charm2,
        ["Charm 3"] = GearSlot.Charm3,
    };

    /// <summary>True when the build is for the first Path of Exile.</summary>
    /// <param name="root">The root of the XML.</param>
    public static bool IsFirstGame(XElement root) => root.Name.LocalName != "PathOfBuilding2";

    /// <summary>Reads a build as a guide. Every passive tree in the file is a stage, with the skills and items of the same name.</summary>
    /// <param name="root">The root of the XML.</param>
    /// <param name="url">The link it is from, or null.</param>
    /// <param name="code">The code, to keep it.</param>
    public BuildGuide ParseGuide(XElement root, string? url, string? code)
    {
        var build = root.Element("Build");
        var specs = root.Elements("Tree").Elements("Spec").ToList();
        var skillSets = GetSets(root.Element("Skills"), "SkillSet");
        var itemSets = GetSets(root.Element("Items"), "ItemSet");
        var items = ReadItems(root);
        var warnings = new List<string>();

        // Usually there is a tree for each part of the game. Some authors only change the gems.
        var leading = specs.Count >= skillSets.Count ? specs : skillSets;
        var stages = new List<BuildStage>();
        for (var i = 0; i < Math.Max(1, leading.Count); i++)
        {
            var title = i < leading.Count ? GetTitle(leading[i]) : null;
            var name = title ?? (leading.Count > 1 ? $"Stage {i + 1}" : "All levels");
            var spec = Pick(specs, title, i, leading.Count);
            var skills = Pick(skillSets, title, i, leading.Count);
            var gear = Pick(itemSets, title, i, leading.Count);
            stages.Add(ReadStage(name, i, spec, skills, gear, items, warnings));
        }

        var ascendancy = GetAscendancy(build);
        var notes = ColorExpression().Replace(root.Element("Notes")?.Value ?? "", "").Trim();
        var className = build?.Attribute("className")?.Value;
        return new BuildGuide
        {
            Id = "pob-" + BuildFileParser.Hash(url ?? code ?? root.ToString()),
            Name = $"{ascendancy ?? className ?? "Path of Building"} build",
            Url = url,
            Source = GuideSource.PathOfBuilding,
            ClassName = className,
            Ascendancy = ascendancy,
            Notes = RichText.FromHtml(notes) is { Length: > 0 } text ? [new GuideNote("Notes", text)] : [],
            Stages = stages,
            PathOfBuildingCode = code,
            Warnings = warnings.Distinct().ToList(),
        };
    }

    /// <summary>Reads the build that is open in the file as the player's character.</summary>
    /// <param name="root">The root of the XML.</param>
    public CharacterSnapshot ParseCharacter(XElement root)
    {
        var build = root.Element("Build");
        var spec = GetActive(root.Element("Tree"), "activeSpec", root.Elements("Tree").Elements("Spec").ToList(), useIndex: true);
        var skills = GetActive(root.Element("Skills"), "activeSkillSet", GetSets(root.Element("Skills"), "SkillSet"));
        var itemSet = GetActive(root.Element("Items"), "activeItemSet", GetSets(root.Element("Items"), "ItemSet"));
        var items = ReadItems(root);
        var warnings = new List<string>();

        var gems = new List<SnapshotGem>();
        foreach (var group in skills?.Elements("Skill").Where(IsOn) ?? [])
        {
            string? skillName = null;
            foreach (var element in group.Elements("Gem").Where(IsOn))
            {
                var gem = FindGem(element);
                var name = gem?.Name ?? element.Attribute("nameSpec")?.Value ?? "Unknown gem";
                gems.Add(new SnapshotGem(gem?.Id, name, GetNumber(element, "level") ?? 1, GetNumber(element, "quality") ?? 0, gem?.Kind == GemKind.Support ? skillName : null));
                if (gem?.Kind != GemKind.Support) skillName ??= name;
            }
        }

        var passives = ReadPassives(spec).ToDictionary(x => x.NodeId, x => x.WeaponSet);
        if (passives.Count == 0) warnings.Add("The code has no passives.");

        var equipment = new Dictionary<GearSlot, string>();
        foreach (var (slot, item) in GetEquipped(itemSet, items)) equipment.TryAdd(slot, item.ToGameText(gameData));
        if (equipment.Count == 0) warnings.Add("The code has no items.");

        var strength = GetStat(build, "Str");
        var dexterity = GetStat(build, "Dex");
        var intelligence = GetStat(build, "Int");
        return new CharacterSnapshot
        {
            ClassName = gameData.FindClass(build?.Attribute("className")?.Value)?.Name,
            Ascendancy = gameData.FindAscendancy(GetAscendancy(build))?.Name,
            Level = Math.Clamp(build == null ? 1 : GetNumber(build, "level") ?? 1, 1, 100),
            Equipment = equipment,
            Passives = passives,
            Gems = gems,
            Attributes = strength + dexterity + intelligence > 0 ? new AttributeValues(strength ?? 0, dexterity ?? 0, intelligence ?? 0) : null,
            Spirit = GetStat(build, "Spirit"),
            Rewards = ReadRewards(root),
            Warnings = warnings,
        };
    }

    /// <summary>
    /// Reads what was picked for quests. They are settings with names like "questAct 4Abandoned PrisonGoddess of Justice", and the reward as text.
    /// </summary>
    private Dictionary<string, int?> ReadRewards(XElement root)
    {
        var config = root.Element("Config");
        var set = GetActive(config, "activeConfigSet", GetSets(config, "ConfigSet")) ?? config;
        var result = new Dictionary<string, int?>();
        foreach (var input in set?.Elements("Input") ?? [])
        {
            if (input.Attribute("string")?.Value is not { Length: > 0 } text || QuestExpression().Match(input.Attribute("name")?.Value ?? "") is not { Success: true } quest) continue;

            // The name of the area and that of the quest have nothing between them.
            var place = NameKey.Of(quest.Groups["place"].Value);
            var area = campaign.Areas.Where(x => place.StartsWith(NameKey.Of(x.Name), StringComparison.Ordinal)).MaxBy(x => x.Name.Length);
            if (rewards.Find(area?.Name, quest.Groups["act"].Value, text) is ({ } id, var option)) result.TryAdd(id, option);
        }

        return result;
    }

    [GeneratedRegex(@"^quest(?<act>Act \d)(?<place>.+)$")]
    private static partial Regex QuestExpression();

    private BuildStage ReadStage(string name, int index, XElement? spec, XElement? skillSet, XElement? itemSet, Dictionary<string, PobItem> items, List<string> warnings)
    {
        var passives = ReadPassives(spec);
        var known = passives.Count;
        var listed = GetIds(spec?.Attribute("nodes")).Count();
        if (listed - known > 5) warnings.Add($"{name}: {listed - known} passives are not in the current tree. The build may be for an older version of the game.");

        var skills = new List<StageSkill>();
        foreach (var group in skillSet?.Elements("Skill").Where(IsOn) ?? [])
        {
            // Skills that come with an item have no gems to cut.
            if (!string.IsNullOrEmpty(group.Attribute("source")?.Value)) continue;
            if (ReadSkill(group) is { } skill) skills.Add(skill);
        }

        var unknownGems = skills.Where(x => x.GemId == null).Select(x => x.Name).Concat(skills.SelectMany(x => x.Supports).Where(x => x.GemId == null).Select(x => x.Name)).Distinct().ToList();
        if (unknownGems.Count > 0) warnings.Add($"{name}: unknown gems {string.Join(", ", unknownGems.Take(6))}.");

        return new BuildStage
        {
            Id = $"stage-{index + 1}",
            Name = name,
            Skills = skills,
            Passives = passives.Where(x => gameData.FindPassive(x.NodeId)?.IsAscendancy != true).ToList(),
            AscendancyPassives = passives.Where(x => gameData.FindPassive(x.NodeId)?.IsAscendancy == true).ToList(),
            Gear = GetEquipped(itemSet, items).Select(x => ToStageItem(x.Slot, x.Item)).ToList(),
            Jewels = ReadJewels(spec, items),
        };
    }

    private StageSkill? ReadSkill(XElement group)
    {
        var gems = group.Elements("Gem").Where(IsOn).Select(x => (Element: x, Gem: FindGem(x), Name: x.Attribute("nameSpec")?.Value ?? "")).Where(x => x.Gem != null || x.Name.Length > 0).ToList();
        if (gems.Count == 0) return null;

        // The skill is mostly the first gem. In a meta gem more skills can follow.
        var main = gems.FirstOrDefault(x => x.Gem?.Kind is GemKind.Meta);
        if (main.Element == null) main = gems.FirstOrDefault(x => x.Gem?.Kind is not GemKind.Support);
        if (main.Element == null) return null;

        var sets = WeaponSets.None;
        if (IsFor("set1")) sets |= WeaponSets.Set1;
        if (IsFor("set2")) sets |= WeaponSets.Set2;
        if (group.Attribute("set3")?.Value == "true") sets |= WeaponSets.Set3;

        return new StageSkill
        {
            GemId = main.Gem?.Id,
            Name = main.Gem?.Name ?? main.Name,
            Kind = main.Gem?.Kind ?? GemKind.Unknown,
            GemLevel = GetNumber(main.Element, "level"),

            // "Both" is what the program writes when the author chose nothing.
            WeaponSets = sets.HasFlag(WeaponSets.Both) ? WeaponSets.None : sets,
            Note = main.Element.Attribute("note")?.Value is { Length: > 0 } note ? note : null,
            Supports = gems.Where(x => x.Element != main.Element).Select(x => new StageSupport
            {
                GemId = x.Gem?.Id,
                Name = x.Gem?.Name ?? x.Name,
                Kind = x.Gem?.Kind ?? GemKind.Unknown,
                Note = x.Element.Attribute("note")?.Value is { Length: > 0 } text ? text : null,
            }).ToList(),
        };

        bool IsFor(string name) => group.Attribute(name)?.Value != "false";
    }

    private GemInfo? FindGem(XElement element) => gameData.FindGem(element.Attribute("gemId")?.Value) is { } byId && (element.Attribute("nameSpec")?.Value is not { Length: > 0 } name || byId.Name == name)
        ? byId
        : gameData.FindGem(element.Attribute("nameSpec")?.Value) ?? gameData.FindGem(element.Attribute("skillId")?.Value) ?? gameData.FindGem(element.Attribute("gemId")?.Value);

    private List<StagePassive> ReadPassives(XElement? spec)
    {
        if (spec == null) return [];

        var sets = new Dictionary<int, int>();
        for (var set = 1; set <= 3; set++)
        {
            foreach (var id in GetIds(spec.Element($"WeaponSet{set}")?.Attribute("nodes"))) sets.TryAdd(id, set);
        }

        var attributes = new Dictionary<int, GameAttribute>();
        foreach (var choice in spec.Descendants("AttributeOverride"))
        {
            foreach (var id in GetIds(choice.Attribute("strNodes"))) attributes.TryAdd(id, GameAttribute.Strength);
            foreach (var id in GetIds(choice.Attribute("dexNodes"))) attributes.TryAdd(id, GameAttribute.Dexterity);
            foreach (var id in GetIds(choice.Attribute("intNodes"))) attributes.TryAdd(id, GameAttribute.Intelligence);
        }

        return GetIds(spec.Attribute("nodes"))
            .Concat(sets.Keys)
            .Distinct()
            .Select(gameData.FindPassive)
            .OfType<PassiveNode>()
            .Where(x => x.Kind is not (PassiveKind.ClassStart or PassiveKind.AscendancyStart))
            .Select(x => new StagePassive
            {
                NodeId = x.Id,
                WeaponSet = sets.GetValueOrDefault(x.Id),
                Attribute = attributes.TryGetValue(x.Id, out var attribute) ? attribute : null,
            })
            .ToList();
    }

    private List<StageJewel> ReadJewels(XElement? spec, Dictionary<string, PobItem> items) => spec?.Descendants("Socket")
        .Select(x => (Node: GetNumber(x, "nodeId"), Item: items.GetValueOrDefault(x.Attribute("itemId")?.Value ?? "")))
        .Where(x => x.Item != null)
        .Select(x => new StageJewel
        {
            NodeId = x.Node,
            UniqueName = x.Item!.IsUnique ? x.Item.Name : null,
            BaseType = x.Item.BaseType,
            Stats = x.Item.IsUnique ? [] : x.Item.Explicits.Select(stat => GearText.ToStat(stat)).ToList(),
        })
        .ToList() ?? [];

    private StageItem ToStageItem(GearSlot slot, PobItem item)
    {
        var baseType = gameData.FindBase(item.BaseType);
        return new StageItem
        {
            Slot = slot,
            UniqueName = item.IsUnique ? item.Name : null,
            BaseType = baseType?.Name ?? item.BaseType,
            ItemClass = baseType?.ItemClass,
            Stats = item.IsUnique ? [] : item.Explicits.Select(x => GearText.ToStat(x)).ToList(),
            Runes = item.Runes,
        };
    }

    private static Dictionary<string, PobItem> ReadItems(XElement root)
    {
        var result = new Dictionary<string, PobItem>();
        foreach (var element in root.Elements("Items").Elements("Item"))
        {
            // The text is between the child elements that hold the program's own data.
            var text = string.Concat(element.Nodes().OfType<XText>().Select(x => x.Value));
            if (element.Attribute("id")?.Value is { } id && PobItem.Parse(text) is { } item) result.TryAdd(id, item);
        }

        return result;
    }

    private static IEnumerable<(GearSlot Slot, PobItem Item)> GetEquipped(XElement? itemSet, Dictionary<string, PobItem> items)
    {
        foreach (var element in itemSet?.Elements("Slot") ?? [])
        {
            if (Slots.TryGetValue(element.Attribute("name")?.Value ?? "", out var slot) && items.TryGetValue(element.Attribute("itemId")?.Value ?? "", out var item)) yield return (slot, item);
        }
    }

    /// <summary>The sets in a part of the file. Files of older versions have the content right in it.</summary>
    private static List<XElement> GetSets(XElement? parent, string name)
    {
        if (parent == null) return [];

        var sets = parent.Elements(name).ToList();
        return sets.Count > 0 ? sets : [parent];
    }

    /// <summary>The set that belongs to a stage: the one with the same name, else the one at the same place, else the last one before it.</summary>
    private static XElement? Pick(List<XElement> sets, string? title, int index, int count)
    {
        if (sets.Count == 0) return null;

        var key = NameKey.Of(title);
        if (key.Length > 0 && sets.FirstOrDefault(x => NameKey.Of(GetTitle(x)) == key) is { } same) return same;

        return sets.Count == count ? sets[index] : sets[Math.Min(index, sets.Count - 1)];
    }

    private static XElement? GetActive(XElement? parent, string attribute, List<XElement> sets, bool useIndex = false)
    {
        var active = parent?.Attribute(attribute)?.Value;
        if (active != null && !useIndex && sets.FirstOrDefault(x => x.Attribute("id")?.Value == active) is { } byId) return byId;

        return int.TryParse(active, out var index) && index >= 1 && index <= sets.Count ? sets[index - 1] : sets.FirstOrDefault();
    }

    private static string? GetTitle(XElement element) => ColorExpression().Replace(element.Attribute("title")?.Value ?? "", "").Trim() is { Length: > 0 } title ? title : null;

    private static string? GetAscendancy(XElement? build) => build?.Attribute("ascendClassName")?.Value is { Length: > 0 } name && name != "None" ? name : null;

    private static bool IsOn(XElement element) => element.Attribute("enabled")?.Value != "false";

    private static int? GetNumber(XElement element, string name) => double.TryParse(element.Attribute(name)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? (int)value : null;

    private static int? GetStat(XElement? build, string name) => build?.Elements("PlayerStat").FirstOrDefault(x => x.Attribute("stat")?.Value == name) is { } element ? GetNumber(element, "value") : null;

    private static IEnumerable<int> GetIds(XAttribute? attribute) => (attribute?.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => int.TryParse(x, out var id) ? id : 0).Where(x => x > 0);

    [GeneratedRegex(@"\^x[0-9A-Fa-f]{6}|\^\d|\{\d+\}")]
    private static partial Regex ColorExpression();
}
