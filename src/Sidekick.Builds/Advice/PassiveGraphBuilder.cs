using Sidekick.Builds.Data;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Cuts the parts out of the passive tree that the UI draws.
/// </summary>
internal sealed class PassiveGraphBuilder(IBuildGameData gameData)
{
    /// <summary>The tree around the next passives.</summary>
    /// <param name="advice">The passives.</param>
    /// <param name="radius">How far it reaches. Nothing is drawn for 0.</param>
    /// <param name="startId">The class start, for a character that has no passives yet.</param>
    public PassiveGraph BuildAround(PassivesAdvice advice, float radius, int startId)
    {
        if (radius <= 0) return new PassiveGraph();

        var focus = advice.Next.Take(3).Select(x => x.Node).ToList();
        if (focus.Count == 0) focus = advice.NextWeaponSet.Take(3).Select(x => x.Node).ToList();
        if (focus.Count == 0) focus = advice.All.Where(x => !x.Node.IsAscendancy).TakeLast(1).Select(x => x.Node).ToList();
        if (focus.Count == 0 && gameData.FindPassive(startId) is { } start) focus = [start];
        if (focus.Count == 0) return new PassiveGraph();

        var x = focus.Average(node => node.X);
        var y = focus.Average(node => node.Y);
        var nodes = gameData.Passives.Values.Where(node => !node.IsAscendancy && Math.Pow(node.X - x, 2) + Math.Pow(node.Y - y, 2) <= radius * radius);
        return Build(nodes, advice, x, y);
    }

    /// <summary>The ascendancy tree.</summary>
    /// <param name="advice">The passives.</param>
    public PassiveGraph BuildAscendancy(PassivesAdvice advice)
    {
        var names = advice.All.Concat(advice.ToRefund).Select(x => x.Node.Ascendancy).OfType<string>().ToHashSet();
        if (names.Count == 0) return new PassiveGraph();

        var nodes = gameData.Passives.Values.Where(x => x.Ascendancy != null && names.Contains(x.Ascendancy)).ToList();
        return Build(nodes, advice, (nodes.Min(x => x.X) + nodes.Max(x => x.X)) / 2, (nodes.Min(x => x.Y) + nodes.Max(x => x.Y)) / 2);
    }

    /// <summary>All passives of the stage, and those to give back.</summary>
    /// <param name="advice">The passives.</param>
    public PassiveGraph BuildWhole(PassivesAdvice advice)
    {
        var nodes = advice.All.Concat(advice.ToRefund).Select(x => x.Node).Where(x => !x.IsAscendancy).DistinctBy(x => x.Id).ToList();
        if (nodes.Count == 0) return new PassiveGraph();

        // The class start is where every way begins, it looks cut off without it.
        nodes.AddRange(nodes.SelectMany(x => x.Connections).Distinct().Select(gameData.FindPassive).OfType<PassiveNode>().Where(x => x.Kind == PassiveKind.ClassStart).ToList());
        var focus = advice.Next.Count > 0 ? advice.Next[0].Node : nodes[^1];
        return Build(nodes, advice, focus.X, focus.Y);
    }

    private PassiveGraph Build(IEnumerable<PassiveNode> passives, PassivesAdvice advice, float x, float y)
    {
        var known = advice.All.Concat(advice.ToRefund).GroupBy(item => item.Node.Id).ToDictionary(item => item.Key, item => item.First());
        var orders = new Dictionary<int, int>();
        foreach (var list in new[] { advice.Next, advice.NextWeaponSet, advice.NextAscendancy })
        {
            for (var i = 0; i < list.Count; i++) orders.TryAdd(list[i].Node.Id, i + 1);
        }

        var nodes = passives.Select(node =>
        {
            var item = known.GetValueOrDefault(node.Id);
            var state = item?.State ?? (node.CostsPoint ? AdviceState.Outside : AdviceState.Done);
            return new PassiveGraphNode(item?.Node ?? node, state, item?.Passive.WeaponSet ?? 0, item?.Passive.Attribute, orders.TryGetValue(node.Id, out var order) ? order : null);
        }).DistinctBy(node => node.Node.Id).ToList();
        if (nodes.Count == 0) return new PassiveGraph();

        var byId = nodes.ToDictionary(node => node.Node.Id);
        var edges = new List<PassiveGraphEdge>();
        foreach (var node in nodes)
        {
            foreach (var other in node.Node.Connections.Where(id => id > node.Node.Id))
            {
                // The start of the class is linked to the ascendancies in the data, but not in the game.
                if (!byId.TryGetValue(other, out var target) || node.Node.IsAscendancy != target.Node.IsAscendancy) continue;

                edges.Add(new PassiveGraphEdge(node.Node.Id, other, GetFurther(node.State, target.State), Math.Max(node.WeaponSet, target.WeaponSet)));
            }
        }

        return new PassiveGraph
        {
            Nodes = nodes,
            Edges = edges,
            FocusX = x,
            FocusY = y,
            MinX = nodes.Min(node => node.Node.X),
            MinY = nodes.Min(node => node.Node.Y),
            MaxX = nodes.Max(node => node.Node.X),
            MaxY = nodes.Max(node => node.Node.Y),
        };
    }

    private static AdviceState GetFurther(AdviceState first, AdviceState second)
    {
        return GetRank(first) >= GetRank(second) ? first : second;

        static int GetRank(AdviceState state) => state switch
        {
            AdviceState.Done => 0,
            AdviceState.Next => 1,
            AdviceState.Remove => 2,
            AdviceState.Later => 3,
            _ => 4,
        };
    }
}
