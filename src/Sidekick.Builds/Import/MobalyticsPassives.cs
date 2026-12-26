using System.Text.Json;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads the passive trees of a build variant on Mobalytics.
/// </summary>
internal sealed class MobalyticsPassives(BuildGameData gameData)
{
    /// <summary>The passives of the main tree and the weapon sets.</summary>
    public IReadOnlyList<StagePassive> Passives { get; private set; } = [];

    /// <summary>The ascendancy passives.</summary>
    public IReadOnlyList<StagePassive> AscendancyPassives { get; private set; } = [];

    /// <summary>More trees of the variant.</summary>
    public IReadOnlyList<StageTree> OtherTrees { get; private set; } = [];

    /// <summary>How many passives are not in the game data.</summary>
    public int Unknown { get; private set; }

    /// <summary>Reads the trees of a variant.</summary>
    /// <param name="variant">The variant.</param>
    public void Read(JsonElement variant)
    {
        var tree = variant.At("passiveTree") ?? (variant.At("mainTree") != null ? variant : default);
        var attributes = tree.Items("attributeNodes")
            .Select(x => (Node: gameData.FindPassive(x.Text("nodeSlug")), Attribute: MobalyticsValues.ToAttribute(x.Text("attribute"))))
            .Where(x => x.Node != null)
            .DistinctBy(x => x.Node!.Id)
            .ToDictionary(x => x.Node!.Id, x => x.Attribute);

        var all = ReadTree(tree.At("mainTree"), 0, attributes);

        // Some guides list the attribute passives only there.
        if (all.Count > 0) all.AddRange(attributes.Where(x => all.All(p => p.NodeId != x.Key)).Select(x => new StagePassive
        {
            NodeId = x.Key,
            Attribute = x.Value,
        }).ToList());
        for (var set = 1; set <= 3; set++) all.AddRange(ReadTree(tree.At($"set{set}Tree"), set, attributes));
        all.AddRange(ReadTree(tree.At("ascendancyTree"), 0, attributes));

        Passives = all.Where(x => !IsAscendancy(x)).ToList();
        AscendancyPassives = all.Where(IsAscendancy).ToList();

        var others = new List<StageTree>();
        foreach (var item in variant.Items("customTrees", "values"))
        {
            // How these are nested differs, but every tree has its list of passives.
            var passives = item.Objects().Where(x => x.At("selectedSlugs") != null).SelectMany(x => ReadTree(x, 0, attributes)).DistinctBy(x => x.NodeId).ToList();
            if (passives.Count == 0) continue;

            var name = item.Text("title") ?? item.Text("name") ?? $"Tree {others.Count + 1}";
            others.Add(new StageTree
            {
                Name = name,
                FromLevel = StageName.Parse(name).MinLevel,
                Passives = passives.Where(x => !IsAscendancy(x)).ToList(),
                AscendancyPassives = passives.Where(IsAscendancy).ToList(),
                Note = MobalyticsValues.ReadNote(item),
            });
        }

        OtherTrees = others;
    }

    private bool IsAscendancy(StagePassive passive) => gameData.FindPassive(passive.NodeId)?.IsAscendancy == true;

    private List<StagePassive> ReadTree(JsonElement? tree, int weaponSet, Dictionary<int, GameAttribute?> attributes)
    {
        var result = new List<StagePassive>();
        if (tree is not { } value) return result;

        var goals = value.Items("priorityList").Select(x => (Node: gameData.FindPassive(MobalyticsValues.GetSlug(x)), Note: MobalyticsValues.ReadNote(x))).Where(x => x.Node != null).DistinctBy(x => x.Node!.Id).ToList();
        foreach (var slug in value.Items("selectedSlugs").Select(MobalyticsValues.GetSlug).OfType<string>())
        {
            if (gameData.FindPassive(slug) is not { } node)
            {
                Unknown++;
                continue;
            }

            var goal = goals.FirstOrDefault(x => x.Node!.Id == node.Id);
            result.Add(new StagePassive
            {
                NodeId = node.Id,
                WeaponSet = weaponSet,
                Attribute = attributes.GetValueOrDefault(node.Id),
                IsPriority = goal.Node != null,
                Note = goal.Note,
            });
        }

        if (goals.Count == 0 || IsInOrder(result)) return result;

        // The list of passives has no order then, but the author's goals have one. They go first, so the order made later follows them.
        var first = goals.Select(x => result.FirstOrDefault(p => p.NodeId == x.Node!.Id)).OfType<StagePassive>().ToList();
        return [.. first, .. result.Where(x => !x.IsPriority)];
    }

    private bool IsInOrder(List<StagePassive> passives)
    {
        var ids = passives.Select(x => x.NodeId).ToList();
        return gameData.Classes.Select(x => x.StartNodeId).Distinct().Any(x => PassiveRoute.IsInOrder(gameData, ids, x));
    }
}
