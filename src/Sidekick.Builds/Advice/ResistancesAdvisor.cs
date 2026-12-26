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
        int fire = penalty?.ElementalTotal ?? 0, cold = fire, lightning = fire, chaos = penalty?.ChaosTotal ?? 0;
        foreach (var (_, values, _) in facts.Rewards)
        {
            fire += values.FireResistance;
            cold += values.ColdResistance;
            lightning += values.LightningResistance;
            chaos += values.ChaosResistance;
        }

        var items = facts.Items.Where(x => !x.Key.IsFlaskOrCharm() && x.Key.GetWeaponSet() is WeaponSets.None or WeaponSets.Set1).Select(x => x.Value.Numbers).ToList();
        foreach (var item in items)
        {
            fire += item.FireResistance;
            cold += item.ColdResistance;
            lightning += item.LightningResistance;
            chaos += item.ChaosResistance;
        }

        foreach (var match in passives.All.Where(x => x.State == AdviceState.Done && x.Passive.WeaponSet == 0).SelectMany(x => x.Node.Stats).Select(x => ResistanceExpression().Match(x)).Where(x => x.Success))
        {
            var amount = CharacterFacts.ToInt(match);
            var kind = match.Groups[2].Value;
            if (kind is "Fire" or "all Elemental") fire += amount;
            if (kind is "Cold" or "all Elemental") cold += amount;
            if (kind is "Lightning" or "all Elemental") lightning += amount;
            if (kind is "Chaos") chaos += amount;
        }

        var isKnown = items.Count >= MinItems;
        return new ResistancesAdvice
        {
            IsKnown = isKnown,
            Fire = fire,
            Cold = cold,
            Lightning = lightning,
            Chaos = chaos,
            Limit = Limit,
            Penalty = penalty?.ElementalTotal ?? 0,
            Summary = isKnown ? GetSummary((fire, "fire"), (cold, "cold"), (lightning, "lightning"), (chaos, "chaos")) : "Read your gear in the Gear tab to see your resistances.",
        };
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
