using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Compares the worn gear with what the guide wants.
/// </summary>
internal sealed class GearAdvisor
{
    /// <summary>From this score on, an item is good enough to do something else first.</summary>
    internal const int GoodScore = 70;

    /// <summary>Works out the gear.</summary>
    /// <param name="facts">The character.</param>
    public GearAdvice GetAdvice(CharacterFacts facts)
    {
        var slots = GearSlots.All
            .Where(x => facts.Items.ContainsKey(x) || facts.Stage.GetGear(x).Any())
            .Select(x => GetSlot(x, facts))
            .ToList();
        var noGear = facts.Items.Count == 0;
        return new GearAdvice
        {
            Slots = slots,
            NoGearKnown = noGear,
            FurthestBehind = noGear
                ? []
                : slots.Where(x => x.Wanted.Any(item => (item.FromLevel ?? 1) <= facts.Level) && x.Score is null or < GoodScore && (x.Wanted[0].UniqueName != null || x.Wanted[0].Stats.Count > 0 || x.Equipped == null))
                    .Where(x => x.Wanted.Count > 0 && !x.Slot.IsFlaskOrCharm())
                    .OrderByDescending(x => (100 - (x.Score ?? 0)) * GetWeight(x.Slot, facts.Stage))
                    .Select(x => x.Slot)
                    .ToList(),
        };
    }

    /// <summary>The author's order counts most. Without one the weapon comes first, it is the damage of most builds.</summary>
    private static double GetWeight(GearSlot slot, BuildStage stage)
    {
        var place = stage.GearPriority.ToList().IndexOf(slot);
        if (place >= 0) return 2 - (double)place / stage.GearPriority.Count;

        return slot is GearSlot.Weapon1 ? 1.6 : slot.IsWeapon() ? 1.1 : 1;
    }

    private static GearSlotAdvice GetSlot(GearSlot slot, CharacterFacts facts)
    {
        var wanted = facts.Stage.GetGear(slot).ToList();
        var item = facts.Items.GetValueOrDefault(slot);
        var first = wanted.FirstOrDefault(x => (x.FromLevel ?? 1) <= facts.Level) ?? wanted.FirstOrDefault();
        if (first == null)
        {
            return new GearSlotAdvice
            {
                Slot = slot,
                Equipped = item,
                Summary = "The guide says nothing about this slot.",
            };
        }

        if (item == null)
        {
            return new GearSlotAdvice
            {
                Slot = slot,
                Wanted = wanted,
                Missing = first.Stats.Select(x => x.Text).ToList(),
                Summary = $"Get {first.GetTitle()}",
            };
        }

        // Good stats on another kind of weapon look like progress, but the skills can't use it.
        if (slot.IsWeapon() && wanted.All(x => x.ItemClass != null && !string.Equals(x.ItemClass, item.ItemClass, StringComparison.OrdinalIgnoreCase)))
        {
            return new GearSlotAdvice
            {
                Slot = slot,
                Wanted = wanted,
                Equipped = item,
                Score = 0,
                Missing = first.Stats.Select(x => x.Text).ToList(),
                Summary = $"Get {first.GetTitle()}",
            };
        }

        // Any of the author's choices is fine, the best one counts.
        var best = wanted.Select(x => Rate(x, item, facts.Level)).MaxBy(x => x.Score ?? -1);
        return new GearSlotAdvice
        {
            Slot = slot,
            Wanted = wanted,
            Equipped = item,
            Score = best.Score,
            Missing = best.Missing,
            Summary = best.Summary,
        };
    }

    /// <summary>Says how good an item is for one of the author's choices.</summary>
    /// <param name="wanted">What the guide wants.</param>
    /// <param name="item">The item.</param>
    /// <param name="level">The character's level.</param>
    /// <returns>0 to 100 or null when the guide only names a base, the wanted stats it lacks, and a short sentence.</returns>
    internal static (int? Score, IReadOnlyList<string> Missing, string Summary) Rate(StageItem wanted, CopiedItem item, int level)
    {
        if (wanted.UniqueName != null)
        {
            return NameKey.Of(item.Name) == NameKey.Of(wanted.UniqueName)
                ? (100, [], "This is the unique of your build")
                : (item.IsUnique ? 20 : 35, [wanted.UniqueName], $"Your build uses {wanted.UniqueName}");
        }

        var hasBase = wanted.BaseType != null && NameKey.Of(item.BaseType) == NameKey.Of(wanted.BaseType);
        if (wanted.Stats.Count == 0) return hasBase ? (100, [], "The base your build wants") : (null, wanted.BaseType == null ? [] : [wanted.BaseType], $"Your build uses {wanted.GetTitle()}");

        var (score, stats) = ItemScore.Rate(wanted.Stats, item, level);
        var missing = stats.Where(x => !x.IsMatch).Select(x => x.Wanted.Text).ToList();
        return (score, missing, missing.Count == 0 ? "Has all wanted stats" : $"Missing: {string.Join(", ", missing.Take(3).Select(StatName.Get))}{(missing.Count > 3 ? " and more" : "")}");
    }
}
