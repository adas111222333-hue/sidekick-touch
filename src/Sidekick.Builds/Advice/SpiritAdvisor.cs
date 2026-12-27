using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Adds up the spirit there is, and sees which persistent skills fit in.
/// </summary>
internal sealed partial class SpiritAdvisor(IBuildGameData gameData, SkillsAdvisor skillsAdvisor)
{
    private static readonly (GearSlot Main, GearSlot Off)[] WeaponSlots = [(GearSlot.Weapon1, GearSlot.Offhand1), (GearSlot.Weapon2, GearSlot.Offhand2), (GearSlot.Weapon3, GearSlot.Offhand3)];

    /// <summary>Works out the budget.</summary>
    /// <param name="facts">The character.</param>
    /// <param name="skills">The skills.</param>
    /// <param name="passives">The passives, for the ones that give spirit.</param>
    public SpiritAdvice GetAdvice(CharacterFacts facts, SkillsAdvice skills, PassivesAdvice passives)
    {
        var sources = new List<SpiritSource>();
        foreach (var (reward, values, isAssumed) in facts.Rewards.Where(x => x.Values.Spirit > 0)) sources.Add(new SpiritSource(isAssumed ? $"{reward.AreaName} (assumed)" : reward.AreaName, values.Spirit));
        foreach (var (slot, item) in facts.Items.Where(x => !x.Key.IsWeapon() && x.Value.Numbers.Spirit > 0)) sources.Add(new SpiritSource(item.Name, item.Numbers.Spirit));
        foreach (var node in passives.All.Where(x => x.State == AdviceState.Done))
        {
            var spirit = node.Node.Stats.Select(x => SpiritExpression().Match(x)).Where(x => x.Success).Sum(CharacterFacts.ToInt);
            if (spirit > 0) sources.Add(new SpiritSource(node.Node.Name, spirit));
        }

        var shared = sources.Sum(x => x.Amount);
        var setCount = Enumerable.Range(0, 3).Where(x => x == 0 || facts.Stage.Gear.Any(item => item.Slot == WeaponSlots[x].Main || item.Slot == WeaponSlots[x].Off) || facts.Items.ContainsKey(WeaponSlots[x].Main) || facts.Items.ContainsKey(WeaponSlots[x].Off)).Max() + 1;
        var perSet = Enumerable.Range(0, setCount).Select(x => shared + GetWeaponSpirit(facts, x, sources, setCount)).ToList();
        if (facts.Character.Spirit is { } known)
        {
            // The number the player sees is that of the set in use. The differences between the sets stay the same.
            var difference = known - perSet[0];
            perSet = perSet.Select(x => Math.Max(0, x + difference)).ToList();
        }

        var used = new int[setCount];
        var needed = new int[setCount];
        var stageNeeded = new int[setCount];
        var uses = new List<SpiritUse>();
        foreach (var skill in skills.All.Where(x => x.Gem?.Kind == GemKind.Spirit || x.Spirit > 0))
        {
            // A skill that is set to one weapon set only uses the spirit of that set.
            var sets = Enumerable.Range(0, setCount).Where(x => skill.Skill.WeaponSets == WeaponSets.None || skill.Skill.WeaponSets.HasFlag((WeaponSets)(1 << x))).DefaultIfEmpty(0).ToList();
            var canUse = facts.Level >= skill.FromLevel;
            var cost = canUse ? skill.Spirit : skillsAdvisor.GetSpirit(skill.Skill, skill.Gem, skill.Gem?.UncutLevel ?? 1, facts.Level);
            var fits = canUse && sets.All(x => used[x] + cost <= perSet[x]);
            foreach (var set in sets)
            {
                if (fits) used[set] += cost;
                if (canUse) needed[set] += cost;
                stageNeeded[set] += cost;
            }

            uses.Add(new SpiritUse(skill.Skill.GemId, skill.Skill.Name, cost, skill.FromLevel, canUse, fits, skill.Gem?.IsSpiritPerMinion == true));
        }

        var missing = Enumerable.Range(0, setCount).Max(x => Math.Max(0, needed[x] - perSet[x]));
        var free = Enumerable.Range(0, setCount).Min(x => perSet[x] - used[x]);
        return new SpiritAdvice
        {
            Available = perSet[0],
            AvailablePerSet = perSet,
            UsedPerSet = used,
            IsEstimate = facts.Character.Spirit == null,
            Sources = sources,
            NeededNow = needed.Max(),
            NeededForStage = Math.Max(facts.Stage.SpiritBudget ?? 0, stageNeeded.Max()),
            Uses = uses,
            Free = Math.Max(0, free),
            Missing = missing,
            Summary = GetSummary(uses, free, missing),
        };
    }

    private static string GetSummary(List<SpiritUse> uses, int free, int missing)
    {
        if (uses.Count == 0) return "Your build uses no spirit in this stage.";
        if (missing > 0)
        {
            var out_ = uses.Where(x => x is { CanUse: true, Fits: false }).Select(x => x.Name).ToList();
            return $"{missing} spirit missing for {string.Join(", ", out_.Take(2))}{(out_.Count > 2 ? " and more" : "")}.";
        }

        var later = uses.Where(x => !x.CanUse).MinBy(x => x.FromLevel);
        return later != null ? $"All fits. {later.Name} comes at level {later.FromLevel}." : free > 0 ? $"All fits, {free} spirit left." : "All fits.";
    }

    /// <summary>Spirit of the weapons in a set. When they aren't known, a sceptre the guide wants there counts, or minion builds would look impossible.</summary>
    private int GetWeaponSpirit(CharacterFacts facts, int set, List<SpiritSource> sources, int setCount)
    {
        var total = 0;
        foreach (var slot in new[] { WeaponSlots[set].Main, WeaponSlots[set].Off })
        {
            int amount;
            string name;
            if (facts.Items.TryGetValue(slot, out var item))
            {
                amount = item.Numbers.Spirit;
                name = item.Name;
            }
            else
            {
                var wanted = facts.Stage.GetGear(slot).FirstOrDefault();
                amount = gameData.FindBase(wanted?.BaseType)?.Spirit ?? 0;
                name = $"{wanted?.GetTitle()} (from the guide)";
            }

            if (amount == 0) continue;

            total += amount;
            sources.Add(new SpiritSource(setCount > 1 ? $"{name}, set {set + 1}" : name, amount));
        }

        return total;
    }

    [GeneratedRegex(@"^\+(\d+) to Spirit$")]
    private static partial Regex SpiritExpression();
}
