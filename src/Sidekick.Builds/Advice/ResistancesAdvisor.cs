using System.Text.RegularExpressions;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Adds up the resistances of what the app knows about the character.
/// </summary>
internal sealed partial class ResistancesAdvisor(ICampaignData campaign)
{
    private const int Limit = 75;

    /// <summary>With fewer known items the sum would only scare the player.</summary>
    private const int MinItems = 4;

    /// <summary>Works out the resistances.</summary>
    /// <param name="facts">The character.</param>
    /// <param name="passives">The passives, for what they give.</param>
    public ResistancesAdvice GetAdvice(CharacterFacts facts, PassivesAdvice passives)
    {
        var penalty = campaign.ResistancePenalties.LastOrDefault(x => x.AfterAct <= facts.ActsDone);
        var elemental = penalty?.ElementalTotal ?? 0;
        var start = new ResistanceValues(elemental, elemental, elemental, penalty?.ChaosTotal ?? 0);
        foreach (var (_, values, _) in facts.Rewards) start += new ResistanceValues(values.FireResistance, values.ColdResistance, values.LightningResistance, values.ChaosResistance);

        var first = start + GetGear(facts, WeaponSets.Set1) + GetPassives(facts, passives, 1);
        var second = start + GetGear(facts, WeaponSets.Set2) + GetPassives(facts, passives, 2);
        var isKnown = facts.Items.Keys.Count(x => !x.IsFlaskOrCharm() && x.GetWeaponSet() is WeaponSets.None or WeaponSets.Set1) >= MinItems;
        return new ResistancesAdvice
        {
            IsKnown = isKnown,
            WithSet1 = first,
            WithSet2 = second,
            Limit = Limit,
            Penalty = elemental,
            Summary = isKnown ? GetSummary((first.Fire, "fire"), (first.Cold, "cold"), (first.Lightning, "lightning"), (first.Chaos, "chaos")) : "Read your gear in the Gear tab to see your resistances.",
        };
    }

    private static ResistanceValues GetGear(CharacterFacts facts, WeaponSets set) => facts.Items
        .Where(x => !x.Key.IsFlaskOrCharm() && (x.Key.GetWeaponSet() == WeaponSets.None || x.Key.GetWeaponSet() == set))
        .Aggregate(default(ResistanceValues), (sum, x) => sum + ResistanceValues.Of(x.Value));

    /// <summary>What passives give with a weapon set. Those that the guide doesn't have count as well, as long as the character has them.</summary>
    private static ResistanceValues GetPassives(CharacterFacts facts, PassivesAdvice passives, int set)
    {
        var sum = default(ResistanceValues);
        var taken = passives.All.Where(x => x.State == AdviceState.Done).Concat(passives.ToRefund).DistinctBy(x => x.Node.Id)
            .Where(x => (facts.Character.Passives.TryGetValue(x.Node.Id, out var own) ? own : x.Passive.WeaponSet) is var used && (used == 0 || used == set));
        foreach (var match in taken.SelectMany(x => x.Node.Stats).Select(x => ResistanceExpression().Match(x)).Where(x => x.Success))
        {
            var amount = CharacterFacts.ToInt(match);
            sum += match.Groups[2].Value switch
            {
                "Fire" => new ResistanceValues(amount, 0, 0, 0),
                "Cold" => new ResistanceValues(0, amount, 0, 0),
                "Lightning" => new ResistanceValues(0, 0, amount, 0),
                "Chaos" => new ResistanceValues(0, 0, 0, amount),
                _ => new ResistanceValues(amount, amount, amount, 0),
            };
        }

        return sum;
    }

    private static string GetSummary(params (int Value, string Name)[] resistances)
    {
        var open = resistances.Where(x => x.Name != "chaos" && x.Value < Limit).OrderBy(x => x.Value).ToList();
        if (open.Count > 0) return $"Below {Limit}%: {string.Join(", ", open.Select(x => $"{x.Name} {x.Value}%"))}.";

        var chaos = resistances[^1].Value;
        return chaos < 0 ? $"All at {Limit}%. Chaos is at {chaos}%, raise it when you can." : $"Fire, cold and lightning are at {Limit}%.";
    }

    [GeneratedRegex(@"^([+-]\d+)% to (Fire|Cold|Lightning|Chaos|all Elemental) Resistances?$")]
    private static partial Regex ResistanceExpression();
}
