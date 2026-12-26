using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class AdviceTests
{
    private const string Sceptre = """
        Item Class: Sceptres
        Rarity: Normal
        Rattling Sceptre
        --------
        Spirit: 100 (augmented)
        --------
        Item Level: 10
        """;

    private static string Id(string gem) => Sample.GameData.FindGem(gem)!.Id;

    private static CharacterState WithGems(CharacterState character, int level, params string[] gems) => character with
    {
        Gems = gems.ToDictionary(Id, _ => level),
    };

    [Fact]
    public void StepsFitOnASmallScreen()
    {
        foreach (var level in Enumerable.Range(1, 100))
        {
            var advice = Sample.GetAdvice(Sample.Character(level, Math.Min(6, level / 11 + 1)));

            Assert.All(advice.AllSteps, x => Assert.InRange(x.Title.Length, 1, 56));
            Assert.All(advice.AllSteps, x => Assert.DoesNotContain("\n", x.Detail ?? ""));
            Assert.InRange(advice.NextSteps.Count, 1, AdviceOptions.Default.MaxSteps);
            Assert.Equal(advice.AllSteps.Count, advice.AllSteps.Select(x => x.Id).Distinct().Count());
        }
    }

    [Fact]
    public void ANewCharacterGetsTheFirstGem()
    {
        var advice = Sample.GetAdvice(Sample.Character(1));

        Assert.Equal("Cut Earthquake", advice.NextSteps[0].Title);
        Assert.Equal(StepUrgency.Now, advice.NextSteps[0].Urgency);
        Assert.Equal("early", advice.Stage.Id);
        Assert.Equal("main", advice.NextStage?.Id);
    }

    [Fact]
    public void AStageBringsTheOtherSteps()
    {
        var advice = Sample.GetAdvice(Sample.Character(28, 3));

        var step = advice.NextSteps.Single(x => x.Kind == StepKind.Stage);
        Assert.Equal("main", step.StageId);
        Assert.Contains("drop Earthquake", step.Detail);
    }

    [Fact]
    public void AreaRewardsComeFirst()
    {
        var reward = Fakes.Campaign.Rewards.First(x => x is { Act: 1, IsOptional: false } && x.AreaIds.Count > 0);
        var advice = Sample.GetAdvice(Sample.Character(6, 1) with
        {
            AreaId = reward.AreaIds[0],
        });

        var step = advice.NextSteps.First(x => x.Kind == StepKind.CampaignReward);
        Assert.Equal((reward.Id, StepUrgency.Now, "In this area"), (step.RewardId!, step.Urgency, step.When!));
    }

    [Fact]
    public void AMissedRewardIsNotForgotten()
    {
        var done = Fakes.Campaign.Rewards.First(x => x is { Act: 1, IsOptional: false });
        var missed = Fakes.Campaign.Rewards.Last(x => x is { Act: 1, IsOptional: false });
        var character = Sample.Character(25, 3) with
        {
            Rewards = new Dictionary<string, RewardProgress>
            {
                [done.Id] = new(),
            },
        };

        // The log only shows some of the rewards, so one that is known says nothing about the others.
        Assert.DoesNotContain(Sample.GetAdvice(character).AllSteps, x => x.RewardId == missed.Id);

        // The player said so.
        Assert.Contains(Sample.GetAdvice(character with { DoneSteps = new HashSet<string> { $"skipped:{missed.Id}" } }).AllSteps, x => x.RewardId == missed.Id);
    }

    [Fact]
    public void TheGuidesPickIsShown()
    {
        var reward = Fakes.Campaign.Rewards.First(x => x is { Act: 2, IsOptional: false, Options.Count: > 1 });
        var guide = Sample.Guide with
        {
            RewardChoices = [new GuideRewardChoice { RewardId = reward.Id, OptionIndex = 1 }],
        };

        var step = Sample.GetAdvice(Sample.Character(20, 2), guide).AllSteps.Single(x => x.RewardId == reward.Id);

        Assert.Equal(1, step.RewardOptionIndex);
        Assert.Contains(reward.Options[1].Text, step.Detail);
    }

    [Fact]
    public void SpiritIsCountedPerWeaponSet()
    {
        var character = Sample.Character(95) with
        {
            ReachedEndgame = true,
            Equipment = new Dictionary<GearSlot, string>
            {
                [GearSlot.Weapon2] = Sceptre,
            },
        };

        var spirit = Sample.GetAdvice(character).Spirit;

        // 100 from the campaign for both, and the sceptre only in its own set.
        Assert.Equal([100, 200], spirit.AvailablePerSet);
        Assert.True(spirit.IsEstimate);

        // War Banner 30 + Berserk 30 (set 1) + Eternal Rage 100.
        Assert.Equal(160, spirit.NeededNow);
        Assert.Equal(60, spirit.Missing);
        Assert.Equal([true, true, false], spirit.Uses.Select(x => x.Fits));
        Assert.Contains("Eternal Rage", spirit.Summary);
    }

    [Fact]
    public void TheSpiritThePlayerSeesCounts()
    {
        var spirit = Sample.GetAdvice(Sample.Character(95) with
        {
            ReachedEndgame = true,
            Spirit = 170,
        }).Spirit;

        Assert.False(spirit.IsEstimate);
        Assert.Equal((170, 0, 10), (spirit.Available, spirit.Missing, spirit.Free));
    }

    [Fact]
    public void PersistentSkillsWaitForSpirit()
    {
        var advice = Sample.GetAdvice(Sample.Character(12, 1));

        var step = advice.AllSteps.Single(x => x.Kind == StepKind.SpiritGem);
        Assert.Equal(StepUrgency.Later, step.Urgency);
        Assert.Contains(advice.AllSteps, x => x is { Kind: StepKind.Spirit, Title: "30 spirit missing" });
    }

    [Fact]
    public void SkillsAreSortedByWeaponSet()
    {
        var skills = Sample.GetAdvice(Sample.Character(60)).Skills;

        Assert.Equal(["Weapon set 1", "Weapon set 2", "Always on"], skills.Groups.Select(x => x.Title));
        Assert.Equal(["Sunder"], skills.Groups[0].Skills.Select(x => x.Skill.Name));
        Assert.Equal(3, skills.Groups[2].Skills.Count);
    }

    [Fact]
    public void AWrongWeaponIsReported()
    {
        const string Bow = """
            Item Class: Bows
            Rarity: Normal
            Crude Bow
            --------
            Item Level: 1
            """;

        var skills = Sample.GetAdvice(Sample.Character(60) with
        {
            Equipment = new Dictionary<GearSlot, string>
            {
                [GearSlot.Weapon1] = Bow,
            },
        }).Skills;

        Assert.Contains("weapon set 1", skills.All.Single(x => x.Skill.Name == "Sunder").Warning);
        Assert.Null(skills.All.Single(x => x.Skill.Name == "Infernal Cry").Warning);
    }

    [Fact]
    public void SupportsWithoutASocketWaitForOrbs()
    {
        var steps = Sample.GetAdvice(WithGems(Sample.Character(60), 13, "Sunder")).AllSteps.Where(x => x.Kind == StepKind.SupportGem && x.Id.Contains("Sunder")).ToList();

        Assert.Equal(["Add Heavy Swing", "Add Heft", "Add Aftershock II"], steps.Select(x => x.Title));
        Assert.Equal([StepUrgency.Now, StepUrgency.Now, StepUrgency.Soon], steps.Select(x => x.Urgency));
        Assert.DoesNotContain("Orb", steps[1].Detail);
        Assert.Contains("3 sockets (Lesser Jeweller's Orb)", steps[2].Detail);
    }

    [Fact]
    public void GemsGetBetterWithTheLevel()
    {
        var steps = Sample.GetAdvice(WithGems(Sample.Character(60), 9, "Sunder")).AllSteps;

        var step = steps.Single(x => x.Kind == StepKind.GemUpgrade);
        Assert.Equal(Id("Sunder"), step.GemId);
        Assert.True(step.GemLevel > 9);
        Assert.True(steps.Single(x => x.Id == $"gem:{Id("Sunder")}").IsDone);
    }

    [Fact]
    public void AttributesAreOnlyAGuessWithoutGear()
    {
        var guess = Sample.GetAdvice(Sample.Character(3, 1));
        var known = Sample.GetAdvice(Sample.Character(40, 4) with
        {
            Attributes = new AttributeValues(20, 100, 100),
        });

        Assert.StartsWith("Reach ", guess.AllSteps.Single(x => x.Kind == StepKind.Attributes).Title);
        var step = known.NextSteps.Single(x => x.Kind == StepKind.Attributes);
        Assert.Equal(StepUrgency.Now, step.Urgency);
        Assert.Equal($"Get {known.Attributes.NeededNow.Strength - 20} Str more", step.Title);
        Assert.Equal(GameAttribute.Strength, known.Attributes.BestPick);
    }

    [Fact]
    public void ResistancesDropWithEachAct()
    {
        var advice = Sample.GetAdvice(Sample.Character(70) with
        {
            ReachedEndgame = true,
            Equipment = Enum.GetValues<GearSlot>().Where(x => !x.IsFlaskOrCharm()).Take(10).ToDictionary(x => x, _ => """
                Item Class: Rings
                Rarity: Magic
                Ruby Ring of the Whelpling
                --------
                Item Level: 60
                --------
                +10% to Fire Resistance
                """),
        });

        Assert.True(advice.Resistances.IsKnown);
        Assert.Contains(advice.AllSteps, x => x is { Kind: StepKind.Resistance, Title.Length: > 0 });
        Assert.True(advice.Resistances.Fire > advice.Resistances.Cold);
    }

    [Fact]
    public void AnAreaThatIsTooHardIsReported()
    {
        var character = Sample.Character(10, 1) with
        {
            AreaId = "G1_4",
            AreaLevel = 16,
        };

        Assert.Equal("6 levels below this area", Sample.GetAdvice(character).AllSteps.Single(x => x.Kind == StepKind.AreaLevel).Title);
    }

    [Fact]
    public void AGuideForAnotherClassIsReported()
    {
        var advice = Sample.GetAdvice(Sample.Character(10, 1) with
        {
            ClassName = "Witch",
        });

        Assert.Equal((StepKind.Tip, "This guide is for a Duelist"), (advice.NextSteps[0].Kind, advice.NextSteps[0].Title));
    }

    [Fact]
    public void StagesAreCompared()
    {
        var (from, to) = (Sample.Guide.Stages[0], Sample.Guide.Stages[1]);
        var change = Sample.Advisor.Compare(from, to);

        Assert.Equal(["Sunder", "Infernal Cry", "Berserk", "Eternal Rage"], change.NewSkills.Select(x => x.Name));
        Assert.Equal(["Earthquake"], change.DroppedSkills.Select(x => x.Name));
        Assert.Equal(to.Passives.Count + to.AscendancyPassives.Count - from.Passives.Count, change.NewPassives.Count);
        Assert.Empty(change.RefundedPassives);
        Assert.True(Sample.Advisor.Compare(from, from).IsEmpty);
    }

    [Fact]
    public void ChangedSupportsAreFound()
    {
        var before = Sample.Guide.Stages[0];
        var after = before with
        {
            Id = "other",
            Skills = [Sample.Skill("Earthquake", WeaponSets.Set1, "Heavy Swing"), before.Skills[1]],
        };

        var change = Assert.Single(Sample.Advisor.Compare(before, after).ChangedSkills);

        Assert.Equal(["Heavy Swing"], change.AddedSupports);
        Assert.Equal(["Heft"], change.RemovedSupports);
        Assert.Equal(WeaponSets.Set1, change.NewWeaponSets);
    }

    [Theory]
    [InlineData(29, null, "early", StageReason.Level)]
    [InlineData(30, null, "main", StageReason.Level)]
    [InlineData(60, "early", "early", StageReason.Pinned)]
    [InlineData(60, "gone", "main", StageReason.Level)]
    public void TheStageFollowsTheLevelOrThePin(int level, string? pinned, string stage, StageReason reason)
    {
        var picked = Sample.Advisor.GetStage(Sample.Guide, Sample.Character(level) with
        {
            PinnedStageId = pinned,
        });

        Assert.Equal((stage, reason), (picked.Stage.Id, picked.Reason));
    }

    [Fact]
    public void ActsBeatLevels()
    {
        var guide = Sample.Guide with
        {
            Stages = [Sample.Guide.Stages[0] with { MinAct = 1, MaxAct = 3 }, Sample.Guide.Stages[1] with { MinAct = 4, MaxAct = 6 }],
        };

        Assert.Equal("early", Sample.Advisor.GetStage(guide, Sample.Character(33, 3)).Stage.Id);
        Assert.Equal("main", Sample.Advisor.GetStage(guide, Sample.Character(28, 4)).Stage.Id);
    }
}
