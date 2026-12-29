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
    /// Of two sets that are about the same, the cheaper one is better.
    /// </summary>
    private const double PriceWeight = 0.03;

    /// <summary>
    /// An empty slot is worse than the numbers say. The player can put anything in there.
    /// </summary>
    private const double EmptyPenalty = 0.1;

    /// <summary>
    /// Finds the best set.
    /// </summary>
    /// <param name="start">The numbers of the character with the set that the options were tried on.</param>
    /// <param name="worn">Which option of each slot that set has.</param>
    /// <param name="slots">The options of each slot.</param>
    /// <param name="mostChanges">How many slots may change. The more there are, the less the numbers add up.</param>
    /// <returns>The number of the option for each slot.</returns>
    public int[] Solve(CharacterNumbers start, int[] worn, IReadOnlyList<IReadOnlyList<SetOption>> slots, int mostChanges)
    {
        var changes = slots.Select(x => x.Select(y => Change.Between(start, y)).ToArray()).ToArray();
        var ids = slots.Select(x => x.Select(y => y.Item?.Id).ToArray()).ToArray();

        // The same every time, so that the player gets the same answer to the same question.
        var random = new Random(7);
        var best = (int[])worn.Clone();
        var bestValue = Rate(best);
        for (var run = 0; run < Starts; run++)
        {
            var current = (int[])best.Clone();
            var value = bestValue;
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
        }

        return best;

        double Rate(int[] picks)
        {
            var sum = Change.Of(start);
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

            var value = rating.Get(sum.Damage, sum.HitPool, sum.Movement, sum.GetShortage(), sum.Score) - (EmptyPenalty * sum.Empty);

            // A set for more money is better than none when the player has too little for the start, but only until there is one that fits.
            return sum.Price > budget ? value - 100 - (10 * (sum.Price / Math.Max(1, budget))) : value - (PriceWeight * sum.Price / Math.Max(1, budget));
        }
    }

    /// <summary>
    /// What an item changes, in numbers that can be added up.
    /// </summary>
    private readonly record struct Change(double Damage, double HitPool, double Movement, double Fire, double Cold, double Lightning, double Chaos, double Attributes, double Spirit, double Score, double Price, int Empty)
    {
        public static Change Of(CharacterNumbers numbers) => new(
            SetRating.GetLog(numbers.Damage),
            SetRating.GetLog(numbers.HitPool),
            Math.Log(Math.Max(0.1, numbers.Movement)),
            numbers.FireTotal,
            numbers.ColdTotal,
            numbers.LightningTotal,
            numbers.ChaosTotal,
            numbers.Strength + numbers.Dexterity + numbers.Intelligence,
            numbers.FreeSpirit,
            0,
            0,
            0);

        public static Change Between(CharacterNumbers start, SetOption option)
        {
            var (before, after) = (Of(start), Of(option.Numbers));
            return new Change(
                after.Damage - before.Damage,
                after.HitPool - before.HitPool,
                after.Movement - before.Movement,
                after.Fire - before.Fire,
                after.Cold - before.Cold,
                after.Lightning - before.Lightning,
                after.Chaos - before.Chaos,
                after.Attributes - before.Attributes,
                after.Spirit - before.Spirit,
                option.Points,
                option.Item?.Price ?? 0,
                option.Item == null ? 1 : 0);
        }

        public static Change operator +(Change one, Change other) => new(
            one.Damage + other.Damage,
            one.HitPool + other.HitPool,
            one.Movement + other.Movement,
            one.Fire + other.Fire,
            one.Cold + other.Cold,
            one.Lightning + other.Lightning,
            one.Chaos + other.Chaos,
            one.Attributes + other.Attributes,
            one.Spirit + other.Spirit,
            one.Score + other.Score,
            one.Price + other.Price,
            one.Empty + other.Empty);

        public SetShortage GetShortage() => new(
            Math.Max(0, SetRating.UsualLimit - Fire) + Math.Max(0, SetRating.UsualLimit - Cold) + Math.Max(0, SetRating.UsualLimit - Lightning),
            Math.Max(0, SetRating.UsualLimit - Chaos),
            Math.Max(0, Attributes),
            Math.Max(0, -Spirit));
    }
}
