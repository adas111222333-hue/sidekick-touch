using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Turns the parts of the advice into a short list of things to do. Titles and details stay short, they are read while playing.
/// </summary>
internal sealed class StepsAdvisor
{
    /// <summary>Two lines of the panel in the game. Only names from a guide are longer.</summary>
    private const int MaxTitle = 56;

    /// <summary>A difference between the levels of area and character that makes fights much harder.</summary>
    private const int DangerousLevels = 5;

    /// <summary>What comes first when two steps are equally urgent.</summary>
    private static readonly StepKind[] Order =
    [
        StepKind.Tip,
        StepKind.CampaignReward,
        StepKind.AreaLevel,
        StepKind.WrongSet,
        StepKind.Attributes,
        StepKind.SkillGem,
        StepKind.AscendancyPassive,
        StepKind.Passive,
        StepKind.AscendancyTrial,
        StepKind.WeaponSetPassive,
        StepKind.SkillSets,
        StepKind.SupportGem,
        StepKind.SpiritGem,
        StepKind.Spirit,
        StepKind.Stage,
        StepKind.GemUpgrade,
        StepKind.Resistance,
        StepKind.Gear,
        StepKind.Runes,
        StepKind.Anoint,
    ];

    /// <summary>Makes the list of all steps, the most important first.</summary>
    /// <param name="advice">All other parts of the advice.</param>
    /// <param name="facts">The character.</param>
    /// <param name="options">The settings.</param>
    public List<NextStep> GetSteps(BuildAdvice advice, CharacterFacts facts, AdviceOptions options)
    {
        var steps = new List<NextStep>();
        AddClass(steps, facts);
        if (options.ShowCampaign) AddCampaign(steps, advice, facts, options);
        AddTrials(steps, advice, facts);
        AddSkills(steps, advice, facts, options);
        AddSpirit(steps, advice, facts);
        AddPassives(steps, advice);
        AddWeaponSets(steps, advice);
        AddAttributes(steps, advice, facts, options);
        AddStage(steps, advice, facts, options);
        AddGear(steps, advice);
        AddRunes(steps, advice, facts);
        AddAnointment(steps, advice);
        AddResistances(steps, advice, facts);
        AddAreaLevel(steps, facts);

        // The order inside a kind is on purpose (the author's order), so the sort has to keep it.
        return steps
            .Select(x => x with
            {
                Title = Cut(x.Title),
                IsDone = x.IsDone || x.CanTick && facts.Character.DoneSteps.Contains(x.Id),
            })
            .DistinctBy(x => x.Id)
            .OrderBy(x => x.IsDone)
            .ThenBy(x => x.Urgency)
            .ThenBy(x => Array.IndexOf(Order, x.Kind))
            .ToList();
    }

    private static string Cut(string title) => title.Length <= MaxTitle ? title : title[..(MaxTitle - 1)].TrimEnd() + "…";

    /// <summary>Easy to happen: the guide was saved while the app still knew the last character only.</summary>
    private static void AddClass(List<NextStep> steps, CharacterFacts facts)
    {
        if (facts.Character.ClassName is not { } own || facts.Guide.ClassName is not { } wanted || string.Equals(own, wanted, StringComparison.OrdinalIgnoreCase)) return;

        steps.Add(new NextStep
        {
            Id = "class",
            Kind = StepKind.Tip,
            Title = $"This guide is for a {wanted}",
            Detail = $"{facts.Character.Name} is a {own}. A new {wanted} follows the guide on its own.",
            Urgency = StepUrgency.Now,

            // Some play a guide with another class on purpose, and then it would take the first place forever.
            CanTick = true,
        });
    }

    private static void AddCampaign(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts, AdviceOptions options)
    {
        var assumed = facts.Rewards.Where(x => x.IsAssumed).Select(x => x.Reward.Id).ToHashSet();
        var ahead = 0;
        foreach (var item in advice.Campaign.Rewards.Where(x => !x.IsDone && !assumed.Contains(x.Reward.Id)))
        {
            var reward = item.Reward;
            StepUrgency urgency;
            string when;
            if (item.IsHere)
            {
                // Some areas are only on the way to a reward, e.g. the one where its key drops.
                urgency = StepUrgency.Now;
                when = "In this area";
            }
            else if (item.IsPassed)
            {
                if (reward.IsOptional) continue;

                urgency = StepUrgency.Soon;
                when = $"Missed in act {reward.Act}";
            }
            else if (reward.Act > 0 && reward.Act == facts.Act && !reward.IsOptional && ahead < 3)
            {
                ahead++;
                urgency = reward.AreaLevel <= Math.Max(facts.Level, facts.Character.AreaLevel) + options.LookAheadLevels ? StepUrgency.Soon : StepUrgency.Later;
                when = reward.AreaName;
            }
            else
            {
                continue;
            }

            var hasOptions = reward.Options.Count > 0;
            if (hasOptions && !item.IsHere) when = $"Pick 1 of {reward.Options.Count}";
            var pick = item.GuideOption is { } option && option < reward.Options.Count ? $"Pick: {reward.Options[option].Text}" : null;
            steps.Add(new NextStep
            {
                Id = StepIds.Reward(reward.Id),
                Kind = StepKind.CampaignReward,
                Title = hasOptions ? reward.AreaName : reward.Reward,
                Detail = $"{(item.IsPassed && !hasOptions ? $"{reward.AreaName}: " : "")}{reward.Task}{(pick == null ? "" : $" {pick}.")}",
                When = when,
                Urgency = urgency,
                CanTick = true,
                RewardId = reward.Id,
                RewardOptionIndex = item.GuideOption,
            });
        }
    }

    private static void AddTrials(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts)
    {
        var trial = advice.Campaign.Trials.FirstOrDefault(x => x.CanDoNow);
        if (trial == null) return;

        steps.Add(new NextStep
        {
            Id = StepIds.Trial(trial.Trial.Step),
            Kind = StepKind.AscendancyTrial,
            Title = $"{trial.Trial.Points} ascendancy points",
            Detail = trial.Trial.Task,
            When = trial.Trial.Act > 0 ? $"Act {trial.Trial.Act}" : $"Level {trial.Trial.Level}+",
            Urgency = facts.Level >= trial.Trial.Level + 3 ? StepUrgency.Now : StepUrgency.Soon,
            CanTick = true,
            Level = trial.Trial.Level,
        });
    }

    private static void AddSkills(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts, AdviceOptions options)
    {
        // The author's list says which gem to level first. It is only used for that, the skills themselves keep the order of the page.
        var priority = advice.Stage.GemPriority.Where(x => x.ForSkill == null).Select(x => x.GemId).ToList();
        var skills = advice.Skills.All.OrderBy(x => priority.IndexOf(x.Skill.GemId) is >= 0 and var place ? place : int.MaxValue);

        var upgrades = 0;
        foreach (var skill in skills)
        {
            var id = skill.Skill.GemId ?? skill.Skill.Name;
            var isPersistent = skill.Spirit > 0;
            var fits = !isPersistent || advice.Spirit.Uses.Any(x => x.GemId == skill.Skill.GemId && x.Name == skill.Skill.Name && x.Fits);
            if (skill.Gem?.Kind != GemKind.Granted && (skill.State != AdviceState.Later || skill.FromLevel <= facts.Level + options.LookAheadLevels))
            {
                steps.Add(new NextStep
                {
                    Id = StepIds.Gem(id),
                    Kind = isPersistent ? StepKind.SpiritGem : StepKind.SkillGem,
                    Title = skill.Gem?.UncutLevel == 0 ? $"Get {skill.Skill.Name}" : $"Cut {skill.Skill.Name}",
                    Detail = GetGemDetail(skill, fits),
                    When = skill.State == AdviceState.Later ? $"Level {skill.FromLevel}" : null,
                    Urgency = skill.State == AdviceState.Later ? StepUrgency.Soon : fits ? StepUrgency.Now : StepUrgency.Later,
                    CanTick = true,
                    IsDone = skill.State == AdviceState.Done,
                    Level = skill.FromLevel,
                    GemId = skill.Skill.GemId,
                    GemLevel = skill.UsableGemLevel > 0 ? skill.UsableGemLevel : skill.Gem?.UncutLevel,
                });
            }

            if (skill.State != AdviceState.Later && fits) AddSupports(steps, skill, facts, options);

            // Damage comes from the level of the main skills. The others can wait for a spare gem.
            if (skill is { State: AdviceState.Done, Gem.UncutLevel: > 0, Skill.GemId: not null } && skill.UsableGemLevel > (skill.GemLevel ?? skill.Gem.UncutLevel) && upgrades < (skill.GemLevel == null ? 1 : 3))
            {
                upgrades++;
                steps.Add(new NextStep
                {
                    Id = StepIds.Upgrade(skill.Skill.GemId, skill.UsableGemLevel),
                    Kind = StepKind.GemUpgrade,
                    Title = $"{skill.Skill.Name} to level {skill.UsableGemLevel}",
                    Detail = $"Use an {GetUncut(skill.Gem)} of level {skill.UsableGemLevel} on it{(skill.GemLevel is { } level ? $", yours is level {level}" : ", if yours is lower")}.",
                    Urgency = skill.GemLevel == null ? StepUrgency.Later : StepUrgency.Soon,
                    CanTick = true,
                    GemId = skill.Skill.GemId,
                    GemLevel = skill.UsableGemLevel,
                });
            }
        }
    }

    private static string? GetGemDetail(SkillAdvice skill, bool fits)
    {
        if (!fits) return $"Needs {skill.Spirit} spirit, you have too little left.";
        if (skill.Gem == null) return skill.Skill.Note;

        var parts = new List<string>
        {
            skill.Gem.UncutLevel > 0 ? $"{GetUncut(skill.Gem)}, level {skill.Gem.UncutLevel}+" : "Can't be cut, it comes from an item or drops",
        };
        if (skill.Skill.WeaponSets is WeaponSets.Set1 or WeaponSets.Set2 or WeaponSets.Set3) parts.Add($"set {new string('I', (int)Math.Log2((int)skill.Skill.WeaponSets) + 1)}");
        if (skill.Spirit > 0) parts.Add($"{skill.Spirit} spirit{(skill.Gem.IsSpiritPerMinion ? " each" : "")}");
        return string.Join(", ", parts);
    }

    private static string GetUncut(GemInfo gem) => gem.UncutGem switch
    {
        UncutGemKind.Spirit => "Uncut Spirit Gem",
        UncutGemKind.Support => "Uncut Support Gem",
        _ => "Uncut Skill Gem",
    };

    private static void AddSupports(List<NextStep> steps, SkillAdvice skill, CharacterFacts facts, AdviceOptions options)
    {
        var place = 0;
        foreach (var support in skill.Supports)
        {
            if (support.State == AdviceState.Later && support.FromLevel > facts.Level + options.LookAheadLevels) continue;

            // A gem has two sockets. The orbs for more start to drop at these area levels. Until all supports can be used, the later ones get the sockets.
            place++;
            var (orb, orbLevel) = place switch
            {
                3 => ("Lesser Jeweller's Orb", 25),
                4 => ("Greater Jeweller's Orb", 45),
                5 => ("Perfect Jeweller's Orb", 65),
                _ => (null, 1),
            };
            if (orbLevel > facts.Level + options.LookAheadLevels) continue;

            var onlyDrops = support.Gem is { IsLineage: true } or { Kind: GemKind.Support, UncutLevel: 0 };
            steps.Add(new NextStep
            {
                Id = StepIds.Support(skill.Skill.GemId ?? skill.Skill.Name, support.Support.GemId ?? support.Support.Name),
                Kind = StepKind.SupportGem,
                Title = $"Add {support.Support.Name}",
                Detail = $"To {skill.Skill.Name}{(support.Gem is { UncutLevel: > 0 } gem && support.Gem.Kind == GemKind.Support ? $", {GetUncut(gem)} level {gem.UncutLevel}+" : onlyDrops ? ", it only drops or is traded" : "")}{(orb == null ? "" : $", {place} sockets ({orb})")}",
                When = support.State == AdviceState.Later ? $"Level {support.FromLevel}" : null,
                Urgency = support.State == AdviceState.Later ? StepUrgency.Soon : onlyDrops ? StepUrgency.Later : place <= 2 ? StepUrgency.Now : StepUrgency.Soon,
                CanTick = true,
                IsDone = support.State == AdviceState.Done,
                Level = support.FromLevel,
                GemId = support.Support.GemId,
                GemLevel = support.Gem?.UncutLevel,
            });
        }
    }

    private static void AddSpirit(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts)
    {
        var spirit = advice.Spirit;
        if (spirit.Missing == 0) return;

        var next = advice.Campaign.Rewards.FirstOrDefault(x => !x.IsDone && x.Reward.Values.Spirit > 0 && facts.Rewards.All(r => r.Reward.Id != x.Reward.Id));
        steps.Add(new NextStep
        {
            Id = "spirit",
            Kind = StepKind.Spirit,
            Title = $"{spirit.Missing} spirit missing",
            Detail = next == null ? spirit.Summary : $"Next: +{next.Reward.Values.Spirit} in {next.Reward.AreaName}{(next.Reward.Act > 0 ? $", act {next.Reward.Act}" : "")}. Or on an amulet or body armour.",
            Urgency = StepUrgency.Later,
        });
    }

    private static void AddWeaponSets(List<NextStep> steps, BuildAdvice advice)
    {
        var sets = advice.WeaponSets;
        if (sets.WrongPassives.Count > 0)
        {
            var first = sets.WrongPassives[0];
            steps.Add(new NextStep
            {
                Id = "wrong-set",
                Kind = StepKind.WrongSet,
                Title = sets.WrongPassives.Count == 1 ? $"{first.Node.Name} is in the wrong weapon set" : $"{sets.WrongPassives.Count} passives are in the wrong weapon set",
                Detail = sets.PassivesAreSwapped ? "Those of set I and set II are mixed up." : $"{first.Node.Name} is in set {first.WeaponSet} and belongs {(first.WantedSet == 0 ? "to both, as a normal point" : $"in set {first.WantedSet}")}.",
                Urgency = StepUrgency.Now,
                NodeIds = sets.WrongPassives.Select(x => x.Node.Id).Reverse().ToList(),
            });
        }

        var open = sets.Skills.Where(x => !x.IsDone && x.Skill.State == AdviceState.Done).ToList();
        if (open.Count > 0)
        {
            steps.Add(new NextStep
            {
                Id = "skill-sets",
                Kind = StepKind.SkillSets,
                Title = "Check the weapon set of your skills",
                Detail = string.Join(". ", open.GroupBy(x => x.WeaponSet).Select(x => $"Set {x.Key}: {string.Join(", ", x.Select(skill => skill.Skill.Skill.Name))}")),
                Urgency = StepUrgency.Soon,
            });
        }
    }

    private static void AddPassives(List<NextStep> steps, BuildAdvice advice)
    {
        var passives = advice.Passives;
        var main = passives.Now.Where(x => !x.IsForSets).SelectMany(x => x.Passives).ToList();
        Add(main, main.Count, StepKind.Passive, "passive points", "passive point");
        AddSets(passives.Now.Where(x => x.IsForSets).ToList());
        if (passives.Now.Count == 0 && passives.Later.Count > 0)
        {
            // Only one, since the next point can only be spent once.
            var next = passives.Later[0];
            if (next.IsForSets) AddSets([next]);
            else Add(next.Passives, 0, StepKind.Passive, "", "", next.Reason);
        }

        if (passives.FreeAscendancy > 0) Add(passives.NextAscendancy, passives.FreeAscendancy, StepKind.AscendancyPassive, "ascendancy points", "ascendancy point");

        if (passives is { IsExact: true, ToRefund.Count: > 0 })
        {
            steps.Add(new NextStep
            {
                Id = StepIds.Refund,
                Kind = StepKind.Passive,
                Title = $"Refund {passives.ToRefund.Count} passives",
                Detail = $"Your build doesn't use {string.Join(", ", passives.ToRefund.OrderByDescending(x => PassiveRoute.IsGoal(x.Node)).Take(3).Select(x => x.Node.Name).Distinct())}.",
                Urgency = StepUrgency.Soon,
                CanTick = true,
                NodeIds = passives.ToRefund.Select(x => x.Node.Id).ToList(),
            });
        }

        void AddSets(IReadOnlyList<PassiveSpend> spends)
        {
            if (spends.Count == 0) return;

            var taken = spends.SelectMany(x => x.Passives).ToList();
            var count = spends.Count(x => !x.IsFree);
            var sets = taken.GroupBy(x => x.Passive.WeaponSet).OrderBy(x => x.Key).ToList();
            var last = taken[^1];
            steps.Add(new NextStep
            {
                Id = StepIds.Passive(last.Node.Id, last.Passive.WeaponSet),
                Kind = StepKind.WeaponSetPassive,
                Title = taken.Count == 1 ? $"Take {last.Node.Name} in set {GetRoman(last.Passive.WeaponSet)}" : $"Take {taken.Count} passives in your weapon sets",
                Detail = string.Join(". ", sets.Select(x => $"Set {GetRoman(x.Key)}: {string.Join(", ", GetNames(x))}")),
                When = spends[0].Reason ?? (count == 0 ? "Costs no point" : $"{count} weapon set {(count == 1 ? "point" : "points")}"),
                Urgency = spends[0].Reason == null ? StepUrgency.Now : StepUrgency.Soon,
                CanTick = true,
                NodeIds = taken.Select(x => x.Node.Id).ToList(),
                NodeSets = taken.Select(x => x.Passive.WeaponSet).ToList(),
                WeaponSet = last.Passive.WeaponSet,
            });
        }

        // The notables say enough, the small ones are on the way.
        static IEnumerable<string> GetNames(IEnumerable<PassiveAdvice> passives)
        {
            const int Most = 3;
            var all = passives.ToList();
            var goals = all.Where(x => x.Goal == null).Select(x => x.Node.Name).Distinct().ToList();
            return (goals.Count > 0 ? goals : [$"{all.Count} to {(all[^1].Goal ?? all[^1].Node).Name}"]).Take(Most);
        }

        static string GetRoman(int set) => new('I', set);

        void Add(IReadOnlyList<PassiveAdvice> next, int free, StepKind kind, string points, string point, string? reason = null)
        {
            if (next.Count == 0) return;

            // One step leads to the next notable, or as far as the points reach.
            var way = new List<PassiveAdvice>();
            foreach (var passive in next)
            {
                way.Add(passive);
                if (passive.Goal == null || way.Count >= Math.Max(1, free)) break;
            }

            var last = way[^1];
            var goal = last.Goal ?? last.Node;
            var pick = way.Where(x => x.Node.Stats.Any(stat => stat.EndsWith("any Attribute", StringComparison.Ordinal))).Select(x => x.Passive.Attribute ?? advice.Attributes.BestPick).OfType<GameAttribute>().Distinct().ToList();
            steps.Add(new NextStep
            {
                Id = StepIds.Passive(last.Node.Id, last.Passive.WeaponSet),
                Kind = kind,
                Title = way.Count == 1 ? $"Take {last.Node.Name}{(pick.Count == 1 ? $" ({pick[0]})" : "")}" : $"Take {way.Count} to {goal.Name}",
                Detail = last.Goal != null ? $"On the way to {goal.Name}{(goal.Stats.Count > 0 ? $": {goal.Stats[0]}" : "")}" : $"{string.Join(", ", last.Node.Stats.Take(2))}{(way.Count > 1 && pick.Count > 0 ? $". Pick {string.Join(" or ", pick)} on the way" : "")}",
                When = free > 0 ? $"{free} {(free == 1 ? point : points)}" : reason ?? "Next level",
                Urgency = free > 0 ? StepUrgency.Now : StepUrgency.Soon,
                CanTick = true,
                NodeIds = way.Select(x => x.Node.Id).ToList(),
                WeaponSet = last.Passive.WeaponSet,
            });
        }
    }

    private static void AddAttributes(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts, AdviceOptions options)
    {
        var attributes = advice.Attributes;
        var current = attributes.Current ?? default;
        var isNow = !current.MissingFor(attributes.NeededNow).IsZero;
        var needed = isNow ? attributes.NeededNow : attributes.NeededSoon;
        var missing = current.MissingFor(needed);

        // Free picks on the tree can be exactly what is missing.
        if (GetTotal(missing) <= attributes.Unassigned) return;

        var need = attributes.Needs.Where(x => isNow == x.Level <= facts.Level).MaxBy(x => GetTotal(current.MissingFor(x.Values)));

        // Gear gives most attributes. Without knowing it, a number of what is missing would be wrong.
        const int KnownGear = 6;
        var isGuess = attributes.IsEstimate && facts.Items.Count < KnownGear;
        steps.Add(new NextStep
        {
            Id = "attributes",
            Kind = StepKind.Attributes,
            Title = isGuess ? $"Reach {needed}" : $"Get {missing} more",
            Detail = need == null ? null : $"{need.Name} needs {need.Values}{(isGuess ? ". Check it on your character" : attributes.IsEstimate ? $", you have about {current}" : $", you have {current}")}.",
            When = isNow ? null : $"By level {need?.Level ?? facts.Level + options.LookAheadLevels}",
            Urgency = isGuess ? StepUrgency.Later : isNow && !attributes.IsEstimate ? StepUrgency.Now : StepUrgency.Soon,
        });

        static int GetTotal(AttributeValues values) => values.Strength + values.Dexterity + values.Intelligence;
    }

    private static void AddStage(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts, AdviceOptions options)
    {
        if (advice.StageReason == StageReason.Pinned)
        {
            var byLevel = StagePicker.PickByLevel(facts.Guide, facts.Character);
            if (byLevel.Id != facts.Stage.Id && byLevel.MinLevel > facts.Stage.MinLevel)
            {
                steps.Add(new NextStep
                {
                    Id = $"stage:{byLevel.Id}",
                    Kind = StepKind.Stage,
                    Title = $"Ready for {byLevel.Name}",
                    Detail = $"You pinned {facts.Stage.Name}. Your level fits {byLevel.Name}.",
                    Urgency = StepUrgency.Later,
                    StageId = byLevel.Id,
                });
            }

            return;
        }

        if (advice.NextStage is not { IsOptional: false } next || advice.NextStageChange is not { IsEmpty: false } change || next.MinLevel <= facts.Stage.MinLevel || next.MinLevel > facts.Level + options.LookAheadLevels) return;

        var parts = new List<string>();
        if (change.NewSkills.Count > 0) parts.Add($"new: {string.Join(", ", change.NewSkills.Take(2).Select(x => x.Name))}{(change.NewSkills.Count > 2 ? $" +{change.NewSkills.Count - 2}" : "")}");
        if (change.DroppedSkills.Count > 0) parts.Add($"drop {string.Join(", ", change.DroppedSkills.Take(2).Select(x => x.Name))}");
        if (change.RefundedPassives.Count > 0) parts.Add($"refund {change.RefundedPassives.Count} passives");
        if (parts.Count == 0) parts.Add("new supports or gear");
        steps.Add(new NextStep
        {
            Id = $"stage:{next.Id}",
            Kind = StepKind.Stage,
            Title = $"Soon: {next.Name}",
            Detail = $"{char.ToUpperInvariant(parts[0][0])}{parts[0][1..]}{(parts.Count > 1 ? $", {string.Join(", ", parts.Skip(1))}" : "")}",
            When = $"Level {next.MinLevel}",
            Urgency = StepUrgency.Soon,
            Level = next.MinLevel,
            StageId = next.Id,
        });
    }

    private static void AddGear(List<NextStep> steps, BuildAdvice advice)
    {
        foreach (var slot in advice.Gear.FurthestBehind.Take(2))
        {
            var item = advice.Gear.Slots.First(x => x.Slot == slot);
            var unique = item.Wanted[0].UniqueName;
            steps.Add(new NextStep
            {
                Id = $"gear:{slot}",
                Kind = StepKind.Gear,
                Title = unique != null ? $"Get {unique}" : $"Better {slot.GetName().ToLowerInvariant()}",
                Detail = unique != null ? $"For {slot.GetName().ToLowerInvariant()}" : item.Summary,
                Urgency = StepUrgency.Later,
                Slot = slot,
            });
        }
    }

    /// <summary>
    /// Runes are for items that stay. In one that goes at the next upgrade they would be wasted, so only items that are good enough count.
    /// </summary>
    private static void AddRunes(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts)
    {
        const int MostItems = 2;
        foreach (var item in advice.WantedItems.Where(x => x is { Runes.Count: > 0, Slot: not null, Equipped: not null, Score: >= GearAdvisor.GoodScore }).DistinctBy(x => x.Slot).OrderBy(x => facts.Character.DoneSteps.Contains(StepIds.Runes(x.Slot!.Value, x.Equipped!.Name))).Take(MostItems))
        {
            steps.Add(new NextStep
            {
                Id = StepIds.Runes(item.Slot!.Value, item.Equipped!.Name),
                Kind = StepKind.Runes,
                Title = $"Put runes in your {item.Slot.Value.GetName().ToLowerInvariant()}",
                Detail = string.Join(", ", item.Runes.Select(x => x.Count == 1 ? x.Name : $"{x.Count}x {x.Name}")),
                Urgency = StepUrgency.Later,
                CanTick = true,
                Slot = item.Slot,
            });
        }
    }

    private static void AddAnointment(List<NextStep> steps, BuildAdvice advice)
    {
        if (advice.WantedItems.FirstOrDefault(x => x is { Anointment: not null, IsAlternative: false }) is not { Anointment: { } notable } item) return;

        // The amulet shows it by itself. It can still be read with an old one, so the player can tick it too.
        var isDone = item.Equipped?.Stats.Any(x => x.StartsWith($"Allocates {notable}", StringComparison.OrdinalIgnoreCase)) == true;
        steps.Add(new NextStep
        {
            Id = StepIds.Anoint(notable),
            Kind = StepKind.Anoint,
            Title = $"Anoint {notable}",
            Detail = $"On your {item.Slot!.Value.GetName().ToLowerInvariant()}{(item.Emotions.Count > 0 ? $", with {string.Join(", ", item.Emotions)}" : "")}.",
            Urgency = StepUrgency.Later,
            CanTick = true,
            IsDone = isDone,
            Slot = item.Slot,
        });
    }

    private static void AddResistances(List<NextStep> steps, BuildAdvice advice, CharacterFacts facts)
    {
        var resistances = advice.Resistances;
        if (!resistances.IsKnown || facts.ActsDone < 2) return;

        // Full resistances are for the endgame. In the campaign somewhat less is fine.
        var goal = facts.ActsDone >= 6 ? resistances.Limit : 20 + facts.ActsDone * 8;
        var low = new[] { (resistances.Fire, "fire"), (resistances.Cold, "cold"), (resistances.Lightning, "lightning") }.Where(x => x.Item1 < goal).OrderBy(x => x.Item1).ToList();
        if (low.Count == 0) return;

        steps.Add(new NextStep
        {
            Id = "resistance",
            Kind = StepKind.Resistance,
            Title = $"Low {string.Join(" and ", low.Take(2).Select(x => x.Item2))} resistance",
            Detail = $"{string.Join(", ", low.Select(x => $"{x.Item2} {x.Item1}%"))}. Aim for {goal}% now.",
            Urgency = low[0].Item1 < goal - 30 ? StepUrgency.Now : StepUrgency.Soon,
        });
    }

    private static void AddAreaLevel(List<NextStep> steps, CharacterFacts facts)
    {
        var difference = facts.Character.AreaLevel - facts.Level;

        // Towns have the level of the last area of the act.
        if (difference < DangerousLevels || facts.Character.ReachedEndgame || facts.Character.AreaId?.EndsWith("_town", StringComparison.OrdinalIgnoreCase) == true) return;

        steps.Add(new NextStep
        {
            Id = "area-level",
            Kind = StepKind.AreaLevel,
            Title = $"{difference} levels below this area",
            Detail = $"The area is level {facts.Character.AreaLevel}. Gain a few levels before if fights are too hard.",
            Urgency = StepUrgency.Soon,
        });
    }
}
