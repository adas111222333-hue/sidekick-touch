using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Import;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// Writes a stage of a guide as a file of Path of Building, as if a character of that level had been saved there. It has no gear.
/// </summary>
/// <param name="gameData">The gems, the passives and the classes.</param>
/// <param name="campaign">What the campaign gives and takes.</param>
internal sealed partial class PlannedCharacterCode(IBuildGameData gameData, ICampaignData campaign)
{
    /// <summary>
    /// The mark of skills that come with an item or a passive, see engine.lua.
    /// </summary>
    private const string GrantedLabel = "granted";

    /// <summary>
    /// Writes a character.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>What to load, or null when the class isn't known.</returns>
    public PlannedCode? Create(PlannedCharacter character)
    {
        var stage = character.Stage;
        var level = Math.Clamp(character.Level, 1, 100);
        var ascendancy = gameData.FindAscendancy(character.Ascendancy)
                         ?? stage.AscendancyPassives.Select(x => gameData.FindAscendancy(gameData.FindPassive(x.NodeId)?.Ascendancy)).FirstOrDefault(x => x != null);
        if (gameData.FindClass(character.ClassName ?? ascendancy?.ClassName) is not { } info) return null;
        if (ascendancy?.ClassName != info.Name) ascendancy = null;

        var skills = GetSkills(stage, level).ToList();
        var ascendancyPassives = GetAscendancyPassives(stage, ascendancy, level);
        var passives = GetPassives(stage, ascendancyPassives, level);
        var jewels = GetJewels(stage, passives).ToList();
        var root = new XElement(
            "PathOfBuilding2",
            new XElement(
                "Build",
                new XAttribute("level", level),
                new XAttribute("characterLevelAutoMode", "false"),
                new XAttribute("className", info.Name),
                new XAttribute("ascendClassName", ascendancy?.Name ?? "None"),
                new XAttribute("mainSocketGroup", 1),
                new XAttribute("viewMode", "ITEMS"),

                // The engine puts the newest version in.
                new XAttribute("targetVersion", "0_1")),
            CreateTree(info, ascendancy, [.. ascendancyPassives, .. passives], GetAttributes(stage, info, skills, passives, level), jewels),
            CreateSkills(skills),
            new XElement(
                "Items",
                new XAttribute("activeItemSet", 1),
                jewels.Select((x, index) => new XElement("Item", new XAttribute("id", index + 1), x.Text)),
                new XElement("ItemSet", new XAttribute("id", 1), new XAttribute("weaponSet", 1))),
            new XElement(
                "Config",
                new XAttribute("activeConfigSet", 1),
                new XElement(
                    "ConfigSet",
                    new XAttribute("id", 1),
                    new XAttribute("title", "Default"),
                    new XElement("Input", new XAttribute("name", "resistancePenalty"), new XAttribute("number", GetPenalty(level))),
                    GetFight(character.Played))));
        var shared = passives.Where(x => x.WeaponSet > 0).GroupBy(x => x.NodeId).Where(x => x.Count() > 1).Select(x => x.Key).ToList();
        return new PlannedCode(root, info.Name, GetRewards(level), shared);
    }

    /// <summary>
    /// What is true in a fight of the played character, like a poisoned enemy. poe.ninja says it for every character. What quests gave is a matter of the
    /// plan.
    /// </summary>
    internal static IEnumerable<XElement> GetFight(CharacterState? played)
    {
        if (played?.Code is not { } code || PobCode.Decode(code)?.Element("Config") is not { } config) return [];

        var set = config.Elements("ConfigSet").FirstOrDefault(x => (string?)x.Attribute("id") == (string?)config.Attribute("activeConfigSet")) ?? config;
        return set.Elements("Input")
            .Where(x => (string?)x.Attribute("name") is { } name && !name.StartsWith("quest", StringComparison.Ordinal) && name != "resistancePenalty")
            .Select(x => new XElement(x));
    }

    /// <summary>
    /// What the campaign has taken from the elemental resistances at a level, for a character that is where most are at that level.
    /// </summary>
    /// <param name="level">The level.</param>
    internal int GetPenalty(int level)
    {
        var done = campaign.Acts.Where(x => x.MaxLevel < level).Select(x => x.Number).DefaultIfEmpty(0).Max();
        return campaign.ResistancePenalties.Where(x => x.AfterAct <= done).Select(x => x.ElementalTotal).DefaultIfEmpty(0).Min();
    }

    /// <summary>
    /// What the quests up to a level gave. The fights of the endgame aren't expected of anyone. Where there is a choice, resistances are taken,
    /// because gear with less of them is cheaper.
    /// </summary>
    /// <param name="level">The level.</param>
    internal IReadOnlyList<PlannedReward> GetRewards(int level) => campaign.Rewards
        .Where(x => x is { Act: > 0, PassiveId: not null } && x.AreaLevel <= level)
        .Select(x => new PlannedReward(x.PassiveId!, Math.Max(0, x.Options.ToList().FindIndex(y => y.Values.FireResistance + y.Values.ColdResistance + y.Values.LightningResistance > 0))))
        .ToList();

    private List<StagePassive> GetAscendancyPassives(BuildStage stage, AscendancyInfo? ascendancy, int level)
    {
        var points = campaign.Trials.Where(x => x.Level <= level).Sum(x => x.Points);
        var result = new List<StagePassive>();
        foreach (var passive in stage.AscendancyPassives.DistinctBy(x => x.NodeId))
        {
            if (gameData.FindPassive(passive.NodeId) is not { } node || ascendancy == null || node.Ascendancy != ascendancy.Name || passive.FromLevel > level) continue;
            if (node.CostsPoint && --points < 0) break;

            result.Add(passive);
        }

        return result;
    }

    /// <summary>
    /// The passives a character of this level has points for, in the order of the stage. A point of a quest gives a passive to every weapon set at once,
    /// so only the set with the most of them costs something.
    /// </summary>
    private List<StagePassive> GetPassives(BuildStage stage, List<StagePassive> ascendancyPassives, int level)
    {
        var questPoints = campaign.Rewards.Where(x => x.Act > 0 && x.AreaLevel <= level).Sum(x => x.Values.WeaponSetPoints);
        var stats = ascendancyPassives.SelectMany(x => gameData.FindPassive(x.NodeId)?.Stats ?? []).ToList();
        var points = level - 1 + questPoints + Sum(MorePointsExpression());
        var setPoints = questPoints + Sum(MoreSetPointsExpression());

        var result = new List<StagePassive>();
        var used = new int[4];
        foreach (var passive in stage.Passives.DistinctBy(x => (x.NodeId, x.WeaponSet)))
        {
            if (gameData.FindPassive(passive.NodeId) is not { IsAscendancy: false } node || passive.FromLevel > level) continue;

            var set = Math.Clamp(passive.WeaponSet, 0, 3);
            if (node.CostsPoint)
            {
                used[set]++;
                if (used[0] + used.Skip(1).Max() > points || (set > 0 && used[set] > setPoints))
                {
                    used[set]--;
                    continue;
                }
            }

            result.Add(passive);
        }

        return result;

        int Sum(Regex expression) => stats.Select(x => expression.Match(x)).Where(x => x.Success).Sum(x => int.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The attribute of each travel node. When the guide says nothing, a player takes what the gems and the gear need. The gear is that of the stage and
    /// not the one that is tried, so an item never looks better only because the passives changed with it.
    /// </summary>
    private Dictionary<int, GameAttribute> GetAttributes(BuildStage stage, ClassInfo info, List<PlannedSkill> skills, List<StagePassive> passives, int level)
    {
        var gems = skills.SelectMany(x => x.Gems).ToList();
        var need = gems.Where(x => x.Info != null).Select(x => gameData.GetAttributeRequirement(x.Info!, x.Level))
            .Concat(stage.Gear.Select(x => gameData.FindWearableBase(x.BaseType, level)?.Requirements ?? default))
            .Append(gameData.GetSupportRequirement(gems.Select(x => x.Info).OfType<GemInfo>()))
            .Aggregate(default(AttributeValues), (sum, x) => sum.Max(x));

        var result = new Dictionary<int, GameAttribute>();
        var open = new List<int>();
        var have = info.BaseAttributes;
        foreach (var passive in passives.DistinctBy(x => x.NodeId))
        {
            foreach (var match in (gameData.FindPassive(passive.NodeId)?.Stats ?? []).Select(x => AttributeExpression().Match(x)).Where(x => x.Success))
            {
                var amount = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                var kind = match.Groups[2].Value;
                if (kind == "any Attribute")
                {
                    if (passive.Attribute is { } chosen)
                    {
                        result[passive.NodeId] = chosen;
                        have = have.Add(ToValues(chosen, amount));
                    }
                    else
                    {
                        open.Add(passive.NodeId);
                    }
                }
                else if (passive.WeaponSet == 0)
                {
                    var isAll = kind == "all Attributes";
                    have = have.Add(new AttributeValues(isAll || kind.Contains("Strength") ? amount : 0, isAll || kind.Contains("Dexterity") ? amount : 0, isAll || kind.Contains("Intelligence") ? amount : 0));
                }
            }
        }

        const int Amount = 5;
        foreach (var node in open)
        {
            var missing = have.MissingFor(need);

            // With enough of everything, more of what is needed the most lets the character wear better versions of the same gear.
            var next = GetHighest(missing.IsZero ? need : missing);
            result[node] = next;
            have = have.Add(ToValues(next, Amount));
        }

        return result;

        static AttributeValues ToValues(GameAttribute attribute, int amount) => new(attribute == GameAttribute.Strength ? amount : 0, attribute == GameAttribute.Dexterity ? amount : 0, attribute == GameAttribute.Intelligence ? amount : 0);

        static GameAttribute GetHighest(AttributeValues values) => values.Strength >= values.Dexterity && values.Strength >= values.Intelligence ? GameAttribute.Strength : values.Dexterity >= values.Intelligence ? GameAttribute.Dexterity : GameAttribute.Intelligence;
    }

    private XElement CreateTree(ClassInfo info, AscendancyInfo? ascendancy, List<StagePassive> passives, Dictionary<int, GameAttribute> attributes, List<(int NodeId, string Text)> jewels) => new(
        "Tree",
        new XAttribute("activeSpec", 1),
        new XElement(
            "Spec",
            new XAttribute("title", "Default"),
            new XAttribute("treeVersion", gameData.TreeVersion),

            // Only the engine knows the number of the class.
            new XAttribute("classInternalId", ""),
            new XAttribute("ascendancyInternalId", ascendancy?.Id ?? ""),
            new XAttribute("nodes", Join(new[] { info.StartNodeId, ascendancy?.StartNodeId ?? 0 }.Where(x => x > 0).Concat(passives.Select(x => x.NodeId)))),
            passives.Where(x => x.WeaponSet is >= 1 and <= 3).GroupBy(x => x.WeaponSet).OrderBy(x => x.Key).Select(x => new XElement($"WeaponSet{x.Key}", new XAttribute("nodes", Join(x.Select(y => y.NodeId))))),
            new XElement("Sockets", jewels.Select((x, index) => new XElement("Socket", new XAttribute("nodeId", x.NodeId), new XAttribute("itemId", index + 1)))),
            new XElement(
                "Overrides",
                new XElement(
                    "AttributeOverride",
                    new XAttribute("strNodes", Join(attributes.Where(x => x.Value == GameAttribute.Strength).Select(x => x.Key))),
                    new XAttribute("dexNodes", Join(attributes.Where(x => x.Value == GameAttribute.Dexterity).Select(x => x.Key))),
                    new XAttribute("intNodes", Join(attributes.Where(x => x.Value == GameAttribute.Intelligence).Select(x => x.Key)))))));

    private static string Join(IEnumerable<int> ids) => string.Join(',', ids.Distinct());

    /// <summary>
    /// The skills and supports a character of this level uses, with their levels.
    /// </summary>
    private IEnumerable<PlannedSkill> GetSkills(BuildStage stage, int level)
    {
        var known = new HashSet<string>();
        foreach (var skill in stage.Skills)
        {
            if (skill.FromLevel > level || skill.ToLevel < level || GetGem(skill.GemId, skill.Name, skill.GemLevel) is not { } main) continue;

            // Some files list everything twice, and a buff must not take spirit twice.
            var supports = skill.Supports.Where(x => !(x.FromLevel > level)).Select(x => GetGem(x.GemId, x.Name, null)).OfType<PlannedGem>().ToList();
            if (known.Add($"{main.Name}|{skill.WeaponSets}|{string.Join('|', supports.Select(x => x.Name))}")) yield return new PlannedSkill(skill.WeaponSets, skill.Kind == GemKind.Granted, [main, .. supports]);
        }

        PlannedGem? GetGem(string? id, string name, int? wantedLevel)
        {
            var gem = gameData.FindGem(id) ?? gameData.FindGem(name);
            if (gem == null) return new PlannedGem(null, name, 1);

            var usable = gameData.GetUsableGemLevel(gem, level);
            if (usable == 0) return null;

            // The engine has a level for supports as well, but each of them only has the first.
            return new PlannedGem(gem, gem.Name, gem.Kind == GemKind.Support ? 1 : Math.Max(1, Math.Min(usable, wantedLevel ?? usable)));
        }
    }

    private static XElement CreateSkills(List<PlannedSkill> skills) => new(
        "Skills",
        new XAttribute("activeSkillSet", 1),
        new XElement(
            "SkillSet",
            new XAttribute("id", 1),
            skills.Select(skill => new XElement(
                "Skill",
                new XAttribute("enabled", "true"),
                new XAttribute("label", skill.IsGranted ? GrantedLabel : ""),
                new XAttribute("set1", IsIn(skill, WeaponSets.Set1)),
                new XAttribute("set2", IsIn(skill, WeaponSets.Set2)),
                new XAttribute("set3", IsIn(skill, WeaponSets.Set3)),
                new XAttribute("mainActiveSkill", 1),
                skill.Gems.Select(gem => new XElement(
                    "Gem",
                    new XAttribute("nameSpec", gem.Name),

                    // The id of the effect is clearer than that of the gem, which several gems can share.
                    gem.Info is { EffectId.Length: > 0 } info ? new XAttribute("skillId", info.EffectId) : null,
                    new XAttribute("level", gem.Level),
                    new XAttribute("quality", 0),
                    new XAttribute("enabled", "true")))))));

    private static string IsIn(PlannedSkill skill, WeaponSets set) => skill.WeaponSets == WeaponSets.None || skill.WeaponSets.HasFlag(set) ? "true" : "false";

    /// <summary>
    /// The jewels whose stats the guide says completely. Unique ones need more than their name, like a roll or a passive, so they are left out.
    /// </summary>
    private IEnumerable<(int NodeId, string Text)> GetJewels(BuildStage stage, List<StagePassive> passives)
    {
        var sockets = passives.Where(x => x.WeaponSet == 0).Select(x => x.NodeId).ToHashSet();
        foreach (var jewel in stage.Jewels)
        {
            if (jewel.NodeId is not { } node || jewel.UniqueName != null || jewel.BaseType is not { Length: > 0 } baseType || !sockets.Remove(node)) continue;

            var stats = jewel.Stats.Select(x => WithUsualRoll(x.Text)).ToList();
            if (stats.Count == 0 || stats.Any(x => x.Contains('#'))) continue;

            var text = new StringBuilder("Item Class: Jewels\nRarity: Rare\nPlanned Jewel\n").Append(baseType).Append("\n--------\n").AppendJoin('\n', stats);
            yield return (node, text.ToString());
        }
    }

    private static string WithUsualRoll(string text) => RollExpression().Replace(text, x =>
    {
        var low = double.Parse(x.Groups[1].Value, CultureInfo.InvariantCulture);
        var high = double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture);
        return Math.Round((low + high) / 2, x.Value.Contains('.') ? 2 : 0).ToString(CultureInfo.InvariantCulture);
    });

    [GeneratedRegex(@"^Grants (\d+) Passive Skill Points?$")]
    private static partial Regex MorePointsExpression();

    [GeneratedRegex(@"^(\d+) Passive Skill Points become Weapon Set Skill Points$")]
    private static partial Regex MoreSetPointsExpression();

    [GeneratedRegex(@"^\+(\d+) to (any Attribute|all Attributes|(?:Strength|Dexterity|Intelligence)(?: and (?:Dexterity|Intelligence))?)$")]
    private static partial Regex AttributeExpression();

    [GeneratedRegex(@"\((\d+(?:\.\d+)?)-(\d+(?:\.\d+)?)\)")]
    private static partial Regex RollExpression();
}
