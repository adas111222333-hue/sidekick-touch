using Sidekick.Builds.Engine;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Finds the items that are the best together for the money. Trying every combination would take longer than the game exists, so it takes what each item
/// changes on its own, adds that up, and improves a set step by step until nothing helps any more.
/// </summary>
/// <param name="rating">Says what is better.</param>
/// <param name="budget">The money in Exalted Orbs.</param>
public sealed class SetSolver(SetRating rating, double budget)
{
    private const int Steps = 60_000;

    private const int Starts = 4;

    /// <summary>
    /// At the start, it also takes steps back of about this size, to get out of a dead end.
    /// </summary>
    private const double Heat = 0.15;

    /// <summary>
    /// Finds the best set.
    /// </summary>
    /// <param name="start">The numbers of the character with the set that the options were tried on.</param>
    /// <param name="worn">Which option of each slot that set has.</param>
    /// <param name="slots">The options of each slot.</param>
    /// <param name="mostChanges">How many slots may change. The more there are, the less the numbers add up.</param>
    /// <returns>The number of the option for each slot.</returns>
    public int[] Solve(CharacterNumbers start, int[] worn, IReadOnlyList<IReadOnlyList<SetOption>> slots, int mostChanges) => Propose(start, worn, slots, mostChanges).FirstOrDefault() ?? worn;

    /// <summary>
    /// Finds several good sets, since the numbers only add up roughly.
    /// </summary>
    /// <param name="start">The numbers of the character with the set that the options were tried on.</param>
    /// <param name="worn">Which option of each slot that set has.</param>
    /// <param name="slots">The options of each slot.</param>
    /// <param name="mostChanges">How many slots may change. The more there are, the less the numbers add up.</param>
    /// <returns>The number of the option for each slot, for sets that should be better than this one, the best first.</returns>
    public IReadOnlyList<int[]> Propose(CharacterNumbers start, int[] worn, IReadOnlyList<IReadOnlyList<SetOption>> slots, int mostChanges)
    {
        var begin = SetChange.Of(start);
        var changes = slots.Select(x => x.Select(y => Change(y)).ToArray()).ToArray();
        var ids = slots.Select(x => x.Select(y => y.Item?.Id).ToArray()).ToArray();

        // The same every time, so that the player gets the same answer to the same question.
        var random = new Random(7);
        var wornValue = Rate(worn);
        var found = new List<(int[] Picks, double Value)>();
        for (var run = 0; run < Starts; run++)
        {
            var best = (int[])worn.Clone();
            var bestValue = wornValue;
            var current = (int[])worn.Clone();
            var value = wornValue;
            for (var step = 0; step < Steps; step++)
            {
                var slot = random.Next(slots.Count);
                var other = random.Next(4) == 0 ? random.Next(slots.Count) : slot;
                var (before, beforeOther) = (current[slot], current[other]);
                current[slot] = random.Next(slots[slot].Count);
                if (other != slot) current[other] = random.Next(slots[other].Count);

                var next = Rate(current);
                var heat = Heat * (1 - (step / (double)Steps));
                if (next >= value || random.NextDouble() < Math.Exp((next - value) / Math.Max(1e-6, heat)))
                {
                    value = next;
                    if (value > bestValue + 1e-9)
                    {
                        bestValue = value;
                        best = (int[])current.Clone();
                    }
                }
                else
                {
                    (current[slot], current[other]) = (before, beforeOther);
                }
            }

            if (bestValue > wornValue) found.Add((best, bestValue));
        }

        return found.OrderByDescending(x => x.Value).Select(x => x.Picks).ToList();

        SetChange Change(SetOption option) => SetChange.Between(begin, option.Numbers) with
        {
            Score = option.Points,
            Price = option.Item?.Price ?? 0,
            Cost = option.Cost,
            Sockets = option.Item?.RuneSockets ?? 0,
        };

        double Rate(int[] picks)
        {
            var sum = begin;
            var count = 0;
            for (var i = 0; i < picks.Length; i++)
            {
                sum += changes[i][picks[i]];
                if (picks[i] != worn[i]) count++;

                // Both rings can be the same offer, but it is there only once.
                for (var j = 0; j < i; j++)
                {
                    if (ids[i][picks[i]] is { } id && id == ids[j][picks[j]]) return double.MinValue;
                }
            }

            if (count > mostChanges) return double.MinValue;

            var value = rating.Get(sum) - sum.Cost;

            // A set for more money is better than none when the player has too little for the start, but only until there is one that fits.
            return sum.Price > budget ? value - 100 - (10 * (sum.Price / Math.Max(1, budget))) : value;
        }
    }
}
