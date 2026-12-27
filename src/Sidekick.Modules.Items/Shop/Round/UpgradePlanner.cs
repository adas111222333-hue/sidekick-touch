using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// Spreads money over several slots, so that everything together gets as much better as possible. One great item is often worse than three good ones.
/// </summary>
public static class UpgradePlanner
{
    /// <summary>
    /// Into how many parts the money is divided. More would only change what is left over.
    /// </summary>
    private const int Parts = 400;

    /// <summary>
    /// Less than this isn't worth the way to the shop.
    /// </summary>
    private const double SmallGain = 4;

    /// <summary>
    /// The same for damage and toughness together, in percent.
    /// </summary>
    private const double SmallPercent = 1.5;

    /// <summary>
    /// Finds the best things to buy together.
    /// </summary>
    /// <param name="slots">What was found for the slots.</param>
    /// <param name="money">The money in Exalted Orbs.</param>
    /// <returns>The plan, or null when nothing can be bought.</returns>
    public static UpgradePlan? Create(IReadOnlyList<SlotUpgrade> slots, double money)
    {
        if (money <= 0) return null;

        // Both rings find the same offers, but each of them is there only once.
        var taken = new Dictionary<string, int>();
        for (var tries = 0; tries <= slots.Count; tries++)
        {
            var picks = Pick(slots, money, (slot, offer) => !taken.TryGetValue(offer.Result.Id, out var owner) || owner == slot);
            var twice = picks.GroupBy(x => x.Offer.Result.Id).Where(x => x.Count() > 1).ToList();
            if (twice.Count == 0)
            {
                return picks.Count == 0 ? null : new UpgradePlan(picks.OrderByDescending(x => slots[x.Slot].GetGain(x.Offer)).Select(x => (slots[x.Slot].Slot, x.Offer, Math.Max(0, x.Offer.Score - slots[x.Slot].WornScore))).ToList(), picks.Sum(x => x.Offer.Price ?? 0));
            }

            foreach (var offer in twice) taken[offer.Key] = offer.MaxBy(x => slots[x.Slot].GetGain(x.Offer)).Slot;
        }

        return null;
    }

    private static List<(int Slot, UpgradeOffer Offer)> Pick(IReadOnlyList<SlotUpgrade> slots, double money, Func<int, UpgradeOffer, bool> isFree)
    {
        var best = new double[Parts + 1];
        var picks = new UpgradeOffer?[slots.Count, Parts + 1];
        for (var slot = 0; slot < slots.Count; slot++)
        {
            var options = slots[slot].Offers
                .Where(x => x.Price is { } price && price <= money && isFree(slot, x))
                .Select(x => (Offer: x, Gain: slots[slot].GetGain(x), Cost: (int)Math.Ceiling(x.Price!.Value / money * Parts)))
                .Where(x => x.Gain >= (x.Offer.Effect == null ? SmallGain : SmallPercent) && x.Cost <= Parts)
                .ToList();
            var next = (double[])best.Clone();
            for (var spent = 0; spent <= Parts; spent++)
            {
                foreach (var (offer, gain, cost) in options)
                {
                    if (cost > spent || best[spent - cost] + gain <= next[spent]) continue;

                    next[spent] = best[spent - cost] + gain;
                    picks[slot, spent] = offer;
                }
            }

            best = next;
        }

        // The way back, from the last slot to the first.
        var result = new List<(int Slot, UpgradeOffer Offer)>();
        var left = Parts;
        for (var slot = slots.Count - 1; slot >= 0; slot--)
        {
            if (picks[slot, left] is not { } offer) continue;

            result.Add((slot, offer));
            left -= (int)Math.Ceiling(offer.Price!.Value / money * Parts);
        }

        return result;
    }
}
