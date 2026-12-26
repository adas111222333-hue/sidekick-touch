namespace Sidekick.Builds.Data;

/// <summary>
/// Puts passives in an order in which they can be taken: every one is connected to the ones before it.
/// </summary>
internal static class PassiveRoute
{
    /// <summary>
    /// Orders passives. First the goals the author names, each with the way to it, then the closest notables, keystones and jewel sockets, then the rest.
    /// Passives without a connection come last, they can be taken through jewels or ascendancies.
    /// </summary>
    /// <param name="data">The game data.</param>
    /// <param name="wanted">The passives to order.</param>
    /// <param name="taken">Where to start: the class start and passives that are taken already.</param>
    /// <param name="goals">Goals in the author's order.</param>
    public static List<int> Order(IBuildGameData data, IEnumerable<int> wanted, IEnumerable<int> taken, IEnumerable<int> goals)
    {
        var reached = new HashSet<int>(taken);
        var open = new List<int>(wanted.Where(x => !reached.Contains(x)).Distinct());
        var openSet = new HashSet<int>(open);
        var result = new List<int>(open.Count);

        foreach (var goal in goals.Where(openSet.Contains).ToList())
        {
            if (openSet.Contains(goal) && FindWay(data, reached, openSet, x => x == goal) is { } way) Take(way);
        }

        while (openSet.Count > 0 && FindWay(data, reached, openSet, x => IsGoal(data.FindPassive(x))) is { } next) Take(next);
        while (openSet.Count > 0 && FindWay(data, reached, openSet, _ => true) is { } rest) Take(rest);

        result.AddRange(open.Where(openSet.Contains));
        return result;

        void Take(List<int> way)
        {
            foreach (var node in way)
            {
                if (!openSet.Remove(node)) continue;

                reached.Add(node);
                result.Add(node);
            }
        }
    }

    /// <summary>True when passives are already listed in an order in which they can be taken. A few exceptions are fine, see jewels that skip connections.</summary>
    /// <param name="data">The game data.</param>
    /// <param name="passives">The passives as listed.</param>
    /// <param name="start">The class start.</param>
    public static bool IsInOrder(IBuildGameData data, IReadOnlyList<int> passives, int start)
    {
        if (passives.Count < 3) return passives.Count > 0;

        var reached = new HashSet<int>
        {
            start,
        };
        var misses = 0;
        foreach (var id in passives)
        {
            if (data.FindPassive(id) is { } node && !node.Connections.Any(reached.Contains)) misses++;
            reached.Add(id);
        }

        return misses <= passives.Count / 25;
    }

    /// <summary>True for the passives people name when they talk about a build.</summary>
    /// <param name="node">The passive.</param>
    public static bool IsGoal(PassiveNode? node) => node?.Kind is PassiveKind.Notable or PassiveKind.Keystone or PassiveKind.JewelSocket or PassiveKind.AscendancyNotable;

    /// <summary>The shortest way from what is reached to a passive that fits, over open passives only. Null when there is none.</summary>
    private static List<int>? FindWay(IBuildGameData data, HashSet<int> reached, HashSet<int> open, Func<int, bool> isTarget)
    {
        var from = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (var node in open)
        {
            if (data.FindPassive(node)?.Connections.Any(reached.Contains) != true) continue;

            from[node] = 0;
            queue.Enqueue(node);
        }

        while (queue.TryDequeue(out var current))
        {
            if (isTarget(current))
            {
                var way = new List<int>();
                for (var node = current; node != 0; node = from[node]) way.Add(node);
                way.Reverse();
                return way;
            }

            foreach (var next in data.FindPassive(current)?.Connections ?? [])
            {
                if (open.Contains(next) && from.TryAdd(next, current)) queue.Enqueue(next);
            }
        }

        return null;
    }
}
