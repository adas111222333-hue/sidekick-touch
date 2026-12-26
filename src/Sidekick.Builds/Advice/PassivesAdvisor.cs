using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Works out which passives come next, along the connections of the tree and within the points the character has.
/// </summary>
/// <remarks>
/// Points work like this: every level and every weapon set point adds one point to the total. A weapon set point can be used like any other, or once in
/// each weapon set. So a passive in set 1 and one in set 2 together cost one point of the total.
/// </remarks>
internal sealed class PassivesAdvisor(IBuildGameData gameData)
{
    private readonly PassiveGraphBuilder graphs = new(gameData);

    /// <summary>Works out the passives.</summary>
    /// <param name="facts">The character.</param>
    /// <param name="next">The stage after this one, for points that are left over.</param>
    /// <param name="options">The settings.</param>
    public PassivesAdvice GetAdvice(CharacterFacts facts, BuildStage? next, AdviceOptions options)
    {
        var (shared, sets, ascendancy) = GetWanted(facts);
        var known = facts.KnownPassives;
        var start = gameData.FindClass(facts.ClassName)?.StartNodeId ?? 0;

        // Without a single passive at a higher level the log just doesn't have them.
        var isExact = facts.Character.PassivesAreComplete && (known.Count > 0 || facts.Level < 4);

        // Weapon set points the build will use in its sets are kept free for that.
        var setPoints = facts.WeaponSetPoints + facts.WeaponSetPointsFromPassives;
        var setGoal = sets.Count == 0 ? 0 : Math.Min(setPoints, sets.Values.Max(x => x.Count));
        var total = facts.Level - 1 + facts.WeaponSetPoints + facts.ExtraPoints;

        var takenInSets = Enumerable.Range(1, 3).ToDictionary(x => x, x => facts.Character.Passives.Count(p => p.Value == x && Costs(p.Key)) + (sets.TryGetValue(x, out var own) ? own.Count(p => facts.Character.Passives.TryGetValue(p.NodeId, out var set) && set == 0) : 0));
        var takenShared = known.Count(x => Costs(x) && gameData.FindPassive(x)?.IsAscendancy == false) - takenInSets.Values.Sum();
        var budget = Math.Max(0, total - Math.Max(setGoal, takenInSets.Values.Max()));

        var taken = new HashSet<int>(known);
        if (start > 0) taken.Add(start);
        var order = OrderRest(shared, taken, facts.Stage.PassiveOrderIsGuessed);
        if (!isExact)
        {
            // The app didn't see all passives. Assume the player followed the guide until the last level, so the list starts where the player is.
            var assumed = Assume(shared, order, budget - takenShared);
            foreach (var passive in assumed) taken.Add(passive.NodeId);
            takenShared += assumed.Count;
            order = order.Except(assumed).ToList();
        }

        var free = Math.Max(0, budget - takenShared);
        var extra = new List<StagePassive>();
        if (order.Count < Math.Max(1, free) && shared.Count > 0 && next != null)
        {
            // Everything of this stage is taken before the next one starts. Go on with what comes then.
            var inStage = shared.Select(x => x.NodeId).ToHashSet();
            extra = OrderRest(next.Passives.Where(x => x.WeaponSet == 0 && gameData.FindPassive(x.NodeId) != null && !inStage.Contains(x.NodeId)).ToList(), [.. taken, .. order.Select(x => x.NodeId)], next.PassiveOrderIsGuessed)
                .Take(Math.Max(free, options.MaxPassives) - order.Count)
                .ToList();
            order.AddRange(extra);
        }

        var setOrders = new Dictionary<int, List<StagePassive>>();
        var freeSets = new List<int>();
        foreach (var set in Enumerable.Range(1, Math.Max(2, sets.Keys.DefaultIfEmpty(0).Max())))
        {
            var own = sets.GetValueOrDefault(set) ?? [];
            var rest = OrderRest(own, taken, facts.Stage.PassiveOrderIsGuessed);
            var points = Math.Max(0, Math.Min(setPoints, own.Count) - takenInSets[set]);
            if (!isExact)
            {
                var assumed = Assume(own, rest, points);
                foreach (var passive in assumed) taken.Add(passive.NodeId);
                rest = rest.Except(assumed).ToList();
                points -= assumed.Count;
            }

            setOrders[set] = rest;
            freeSets.Add(points);
        }

        var freeAscendancy = Math.Max(0, facts.TrialsDone * 2 - facts.AscendancyPointsUsed);
        var ascendancyStarts = ascendancy.Select(x => gameData.FindAscendancy(gameData.FindPassive(x.NodeId)?.Ascendancy)?.StartNodeId ?? 0).Where(x => x > 0).Distinct();
        var ascendancyOrder = OrderRest(ascendancy, [.. taken, .. ascendancyStarts], false);

        var nextShared = Describe(order, free, options.MaxPassives);
        var nextSets = setOrders.SelectMany(x => Describe(x.Value, freeSets[x.Key - 1], options.MaxPassives).Select((advice, index) => (advice, index))).OrderBy(x => x.index).Select(x => x.advice).Take(options.MaxPassives).ToList();
        var nextAscendancy = Describe(ascendancyOrder, freeAscendancy, options.MaxPassives);

        // A passive with a set needs its own place in the list, the same one can be in both sets.
        var upcoming = nextShared.Concat(nextSets).Concat(nextAscendancy).Where(x => x.State == AdviceState.Next).Select(x => (x.Node.Id, x.Passive.WeaponSet)).ToHashSet();
        var all = shared.Concat(extra).Concat(sets.Values.SelectMany(x => x)).Concat(ascendancy)
            .Select(x => new PassiveAdvice(GetNode(x.NodeId, facts), x, taken.Contains(x.NodeId) ? AdviceState.Done : upcoming.Contains((x.NodeId, x.WeaponSet)) ? AdviceState.Next : AdviceState.Later, null))
            .ToList();

        // Nobody gives a passive back that the next stage takes again.
        var wanted = all.Select(x => x.Passive.NodeId).Concat(next == null ? [] : next.Passives.Concat(next.AscendancyPassives).Select(x => x.NodeId)).ToHashSet();
        var advice = new PassivesAdvice
        {
            PointsFromLevels = facts.Level - 1,
            PointsFromRewards = facts.ExtraPoints,
            WeaponSetPoints = setPoints,
            Taken = takenShared + takenInSets.Values.Sum(),
            Free = free,
            FreeWeaponSet = freeSets,
            FreeAscendancy = freeAscendancy,
            IsExact = isExact,
            Next = nextShared,
            NextWeaponSet = nextSets,
            NextAscendancy = nextAscendancy,
            All = all,
            ToRefund = known.Where(x => !wanted.Contains(x)).Select(gameData.FindPassive).OfType<PassiveNode>()
                .Where(x => x.CostsPoint)
                .Select(x => new PassiveAdvice(x, new StagePassive
                {
                    NodeId = x.Id,
                    WeaponSet = facts.Character.Passives.GetValueOrDefault(x.Id),
                }, AdviceState.Remove, null))
                .ToList(),
        };

        return advice with
        {
            Graph = graphs.BuildAround(advice, options.TreeRadius, start),
            AscendancyGraph = graphs.BuildAscendancy(advice),
        };

        // All but the last point are spent, or even that one, when the player ticked a passive that far in the guide.
        List<StagePassive> Assume(List<StagePassive> wanted, List<StagePassive> rest, int points)
        {
            var all = OrderRest(wanted, start > 0 ? [start] : [], facts.Stage.PassiveOrderIsGuessed);
            var before = all.Take(all.FindLastIndex(x => known.Contains(x.NodeId)) + 1).Select(x => x.NodeId).ToHashSet();
            var count = Math.Min(points, Math.Max(points - 1, rest.Count(x => before.Contains(x.NodeId))));
            return rest.Where(x => before.Contains(x.NodeId)).Concat(rest.Where(x => !before.Contains(x.NodeId))).Take(Math.Max(0, count)).ToList();
        }

        List<PassiveAdvice> Describe(List<StagePassive> passives, int points, int count)
        {
            var result = new List<PassiveAdvice>();
            var listed = passives.Take(Math.Max(count, points)).ToList();
            for (var i = 0; i < Math.Min(listed.Count, count); i++)
            {
                var goal = passives.Skip(i).Select(x => gameData.FindPassive(x.NodeId)).FirstOrDefault(PassiveRoute.IsGoal);

                // Without a free point the first one is still "next": it is what the next level up is for.
                result.Add(new PassiveAdvice(GetNode(listed[i].NodeId, facts), listed[i], i < Math.Max(1, points) ? AdviceState.Next : AdviceState.Later, goal?.Id == listed[i].NodeId ? null : goal));
            }

            return result;
        }
    }

    /// <summary>All passives of any stage with their states, for a view of the whole tree.</summary>
    /// <param name="facts">The character with the stage to show.</param>
    public PassiveGraph GetFullGraph(CharacterFacts facts) => graphs.BuildWhole(GetAdvice(facts, null, new AdviceOptions
    {
        TreeRadius = 0,
    }));

    /// <summary>The passives of the stage. While leveling, a tree of the author for the level counts instead of the final one.</summary>
    private (List<StagePassive> Shared, Dictionary<int, List<StagePassive>> Sets, List<StagePassive> Ascendancy) GetWanted(CharacterFacts facts)
    {
        var stage = facts.Stage;
        var tree = stage.OtherTrees.Where(x => x.FromLevel <= facts.Level).MaxBy(x => x.FromLevel);

        // A guide that was saved before a change of the game can have passives that are gone.
        var passives = (tree is { Passives.Count: > 0 } ? tree.Passives : stage.Passives).Where(x => gameData.FindPassive(x.NodeId) != null).ToList();
        var ascendancy = (tree is { AscendancyPassives.Count: > 0 } ? tree.AscendancyPassives : stage.AscendancyPassives).Where(x => gameData.FindPassive(x.NodeId) != null);
        return (
            passives.Where(x => x.WeaponSet == 0).ToList(),
            passives.Where(x => x.WeaponSet > 0).GroupBy(x => x.WeaponSet).ToDictionary(x => x.Key, x => x.ToList()),
            ascendancy.ToList());
    }

    /// <summary>
    /// The passives that are still open, so that each one can be taken after the ones before it. The author's order is kept as far as the tree allows it.
    /// </summary>
    private List<StagePassive> OrderRest(List<StagePassive> passives, HashSet<int> taken, bool isGuessed)
    {
        var open = passives.Where(x => !taken.Contains(x.NodeId)).ToList();
        if (open.Count == 0) return open;

        if (isGuessed)
        {
            var goals = open.Where(x => x.IsPriority).Select(x => x.NodeId);
            return PassiveRoute.Order(gameData, open.Select(x => x.NodeId), taken, goals).Select(id => open.First(x => x.NodeId == id)).ToList();
        }

        var reached = new HashSet<int>(taken);
        var result = new List<StagePassive>(open.Count);
        while (open.Count > 0)
        {
            // When nothing is connected, a jewel or an anointment made the connection. Then the author's order is all there is.
            var index = Math.Max(0, open.FindIndex(x => gameData.FindPassive(x.NodeId)?.Connections.Any(reached.Contains) == true));
            reached.Add(open[index].NodeId);
            result.Add(open[index]);
            open.RemoveAt(index);
        }

        return result;
    }

    private PassiveNode GetNode(int id, CharacterFacts facts) => gameData.GetPassiveFor(gameData.FindPassive(id)!, facts.ClassName);

    private bool Costs(int id) => gameData.FindPassive(id)?.CostsPoint == true;
}
