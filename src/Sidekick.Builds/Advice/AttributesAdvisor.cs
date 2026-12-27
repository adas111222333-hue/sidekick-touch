using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Compares the attributes the build needs with those the character has.
/// </summary>
internal sealed partial class AttributesAdvisor(IBuildGameData gameData)
{
    /// <summary>Works out the attributes.</summary>
    /// <param name="facts">The character.</param>
    /// <param name="skills">The skills.</param>
    /// <param name="passives">The passives, for what they give.</param>
    /// <param name="options">The settings.</param>
    public AttributesAdvice GetAdvice(CharacterFacts facts, SkillsAdvice skills, PassivesAdvice passives, AdviceOptions options)
    {
        var now = GetNeeds(facts, skills, facts.Level);
        var soon = GetNeeds(facts, skills, facts.Level + options.LookAheadLevels);
        var current = facts.Character.Attributes ?? Estimate(facts, passives);
        var supports = gameData.GetSupportRequirement(skills.All.SelectMany(x => x.Supports).Select(x => x.Gem).OfType<GemInfo>());
        return new AttributesAdvice
        {
            Current = current,
            IsEstimate = facts.Character.Attributes == null,
            Unassigned = facts.Character.Attributes == null ? GetUnassigned(passives) : 0,
            BestPick = GetBestPick((current ?? default).MissingFor(Sum(soon))),
            NeededNow = Sum(now),
            NeededSoon = Sum(soon),
            Supports = supports,
            NeededForStage = GetStageNeed(facts, skills).Max(supports),
            Needs = now.Concat(soon.Where(x => x.Level > facts.Level))
                .Where(x => !x.Values.IsZero)
                .OrderBy(x => x.Level)
                .ThenByDescending(x => Math.Max(x.Values.Strength, Math.Max(x.Values.Dexterity, x.Values.Intelligence)))
                .Take(8)
                .ToList(),
        };

        // Needs don't add up: the highest one counts for each attribute.
        static AttributeValues Sum(List<AttributeNeed> needs) => needs.Aggregate(default(AttributeValues), (sum, x) => sum.Max(x.Values));
    }

    /// <summary>What the skills and the gear of the guide need, whatever the character has now.</summary>
    private AttributeValues GetStageNeed(CharacterFacts facts, SkillsAdvice skills)
    {
        const int LastLevel = 100;
        var gems = skills.All.Where(x => x.Gem != null && x.Gem.Kind != GemKind.Granted).Select(x => gameData.GetAttributeRequirement(x.Gem!, Math.Max(1, Math.Min(x.Skill.GemLevel ?? LastLevel, gameData.GetUsableGemLevel(x.Gem!, Math.Max(facts.Level, facts.Stage.MaxLevel))))));
        var gear = facts.Stage.Gear.Select(x => gameData.FindBase(x.BaseType)?.Requirements ?? default);
        return gems.Concat(gear).Aggregate(default(AttributeValues), (sum, x) => sum.Max(x));
    }

    private static int GetUnassigned(PassivesAdvice passives) => passives.All
        .Where(x => x is { State: AdviceState.Done, Passive.WeaponSet: 0, Passive.Attribute: null })
        .SelectMany(x => x.Node.Stats)
        .Select(x => AttributeExpression().Match(x))
        .Where(x => x.Success && x.Groups[2].Value == "any Attribute")
        .Sum(CharacterFacts.ToInt);

    private static GameAttribute? GetBestPick(AttributeValues missing)
    {
        if (missing.IsZero) return null;

        return missing.Strength >= missing.Dexterity && missing.Strength >= missing.Intelligence ? GameAttribute.Strength : missing.Dexterity >= missing.Intelligence ? GameAttribute.Dexterity : GameAttribute.Intelligence;
    }

    private List<AttributeNeed> GetNeeds(CharacterFacts facts, SkillsAdvice skills, int level)
    {
        var result = new List<AttributeNeed>();
        foreach (var skill in skills.All.Where(x => x.Gem != null && x.Gem.Kind != GemKind.Granted && x.FromLevel <= level))
        {
            var gemLevel = gameData.GetUsableGemLevel(skill.Gem!, level);
            if (SkillsAdvisor.IsKeptLow(skill.Skill, facts.Stage)) gemLevel = Math.Min(gemLevel, skill.Skill.GemLevel!.Value);
            if (gemLevel == 0) continue;

            result.Add(new AttributeNeed($"{skill.Skill.Name} (gem level {gemLevel})", gameData.GetAttributeRequirement(skill.Gem!, gemLevel), Math.Max(skill.FromLevel, gameData.GetRequiredLevel(skill.Gem!, gemLevel))));
        }

        // All supports together are one need of their own.
        var supports = skills.All.Where(x => x.FromLevel <= level).SelectMany(x => x.Supports).Where(x => x.Gem != null && x.FromLevel <= level).ToList();
        if (supports.Count > 0) result.Add(new AttributeNeed($"{supports.Count} support gems", gameData.GetSupportRequirement(supports.Select(x => x.Gem!)), Math.Min(level, Math.Max(facts.Level, supports.Max(x => x.FromLevel)))));

        foreach (var (slot, item) in facts.Items.Where(x => !x.Value.RequiredAttributes.IsZero)) result.Add(new AttributeNeed($"{item.Name} ({slot.GetName().ToLowerInvariant()})", item.RequiredAttributes, item.RequiredLevel));
        foreach (var wanted in facts.Stage.Gear.Where(x => !facts.Items.ContainsKey(x.Slot)))
        {
            if (gameData.FindBase(wanted.BaseType) is { } baseType && !baseType.Requirements.IsZero && Math.Max(wanted.FromLevel ?? 1, baseType.Level) is var from && from <= level) result.Add(new AttributeNeed(wanted.GetTitle(), baseType.Requirements, from));
        }

        return result;
    }

    private AttributeValues? Estimate(CharacterFacts facts, PassivesAdvice passives)
    {
        if (gameData.FindClass(facts.ClassName) is not { } info) return null;

        var result = info.BaseAttributes;
        foreach (var (_, values, _) in facts.Rewards) result = result.Add(new AttributeValues(values.Strength, values.Dexterity, values.Intelligence));
        foreach (var item in facts.Items.Where(x => x.Key.GetWeaponSet() is WeaponSets.None or WeaponSets.Set1)) result = result.Add(item.Value.Numbers.Attributes);
        foreach (var node in passives.All.Where(x => x.State == AdviceState.Done && x.Passive.WeaponSet == 0))
        {
            foreach (var match in node.Node.Stats.Select(x => AttributeExpression().Match(x)).Where(x => x.Success))
            {
                var amount = CharacterFacts.ToInt(match);
                var kind = match.Groups[2].Value;
                result = result.Add(kind switch
                {
                    "any Attribute" => node.Passive.Attribute switch
                    {
                        GameAttribute.Strength => new AttributeValues(amount, 0, 0),
                        GameAttribute.Dexterity => new AttributeValues(0, amount, 0),
                        GameAttribute.Intelligence => new AttributeValues(0, 0, amount),
                        _ => default,
                    },
                    "all Attributes" => new AttributeValues(amount, amount, amount),
                    _ => new AttributeValues(kind.Contains("Strength") ? amount : 0, kind.Contains("Dexterity") ? amount : 0, kind.Contains("Intelligence") ? amount : 0),
                });
            }
        }

        return result;
    }

    [GeneratedRegex(@"^\+(\d+) to (any Attribute|all Attributes|(?:Strength|Dexterity|Intelligence)(?: and (?:Dexterity|Intelligence))?)$")]
    private static partial Regex AttributeExpression();
}
