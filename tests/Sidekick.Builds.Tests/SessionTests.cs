using Microsoft.Extensions.DependencyInjection;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Import;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Sidekick.Builds.Planner;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// The whole library as an app uses it, with its own folder and without a game.
/// </summary>
public sealed class SessionTests : IDisposable
{
    private const string Ring = """
        Item Class: Rings
        Rarity: Magic
        Ruby Ring of the Whelpling
        --------
        Item Level: 10
        --------
        +10% to Fire Resistance
        """;

    private const string Maul = """
        Item Class: Two Hand Maces
        Rarity: Normal
        Felled Greatclub
        --------
        Item Level: 1
        """;

    private const string Buckler = """
        Item Class: Bucklers
        Rarity: Normal
        Leather Buckler
        --------
        Item Level: 1
        """;

    private readonly string home = Directory.CreateTempSubdirectory("sidekick-home-").FullName;

    private readonly ServiceProvider provider;

    private readonly IBuildSession session;

    private readonly ICharacterTracker tracker;

    public SessionTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton(new BuildsOptions
        {
            DataFolder = Path.Combine(home, "data"),
            HomeFolder = home,
            LogInterval = TimeSpan.FromMilliseconds(20),
        });
        services.AddSidekickBuilds(Path.Combine(home, "data"));
        provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        session = provider.GetRequiredService<IBuildSession>();
        tracker = provider.GetRequiredService<ICharacterTracker>();
    }

    public void Dispose()
    {
        tracker.StopAsync().GetAwaiter().GetResult();
        provider.Dispose();
        Directory.Delete(home, true);
    }

    private static async Task<bool> WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10);
        return condition();
    }

    [Fact]
    public void AllServicesAreRegistered()
    {
        Assert.NotNull(provider.GetService<IBuildLibrary>());
        Assert.NotNull(provider.GetService<IGuideImporter>());
        Assert.NotNull(provider.GetService<IBuildAdvisor>());
        Assert.NotNull(provider.GetService<IItemAdvisor>());
        Assert.NotNull(provider.GetService<IGamePlanner>());
        Assert.NotNull(provider.GetService<IBuildGameData>());
        Assert.NotNull(provider.GetService<ICampaignData>());
        Assert.Same(provider.GetService<IBuildSession>(), session);
    }

    [Fact]
    public async Task WithoutAGuideThereIsNoAdvice()
    {
        await session.StartAsync();

        Assert.Null(session.Guide);
        Assert.Null(session.Advice);
        Assert.Null(session.Evaluate(Ring));
        Assert.Equal((1, ""), (session.Character.Level, session.Character.Name));
    }

    [Fact]
    public async Task AGuideCanBeFollowedBeforeTheGameWasStarted()
    {
        await session.StartAsync();
        var raised = 0;
        session.Changed += (_, _) => raised++;

        await session.FollowAsync(Sample.Guide);

        Assert.True(raised > 0);
        Assert.Equal(Sample.Guide.Id, session.Guide?.Id);
        Assert.Equal("Cut Earthquake", session.Advice!.NextSteps[0].Title);
        Assert.Equal("Duelist", session.Character.ClassName);
    }

    [Fact]
    public async Task TicksChangeTheAdviceAtOnce()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        await tracker.SetLevelAsync(session.Character.Id, 12);
        await session.TickAsync(session.Advice!.AllSteps.First(x => x.Kind == StepKind.SkillGem), true);

        var gem = session.Advice.AllSteps.Single(x => x.Kind == StepKind.SkillGem);
        Assert.True(gem.IsDone);
        Assert.DoesNotContain(session.Advice.NextSteps, x => x.Id == gem.Id);
        Assert.Contains(gem.GemId!, session.Character.Gems.Keys);

        var reward = session.Advice.NextSteps.First(x => x.Kind == StepKind.CampaignReward);
        await session.TickAsync(reward, true);
        Assert.Contains(reward.RewardId!, session.Character.Rewards.Keys);
        Assert.DoesNotContain(session.Advice.AllSteps, x => x.Id == reward.Id);

        var passive = session.Advice.NextSteps.First(x => x.Kind == StepKind.Passive);
        await session.TickAsync(passive, true);
        Assert.True(passive.NodeIds.All(session.Character.Passives.ContainsKey));
        Assert.True(session.Advice.NextSteps.First(x => x.Kind == StepKind.Passive).Id != passive.Id);

        // And everything back.
        await session.TickAsync(gem, false);
        await session.TickAsync(reward, false);
        await session.TickAsync(passive, false);
        Assert.Empty(session.Character.Gems);
        Assert.Empty(session.Character.Rewards);
        Assert.Empty(session.Character.Passives);
        Assert.Contains(session.Advice.NextSteps, x => x.Id == gem.Id);
    }

    [Fact]
    public async Task ATrialBringsAscendancyPoints()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        await tracker.SetLevelAsync(session.Character.Id, 35);
        await WaitForAsync(() => session.Advice?.Character.Level == 35);

        await session.TickAsync(session.Advice!.AllSteps.Single(x => x.Kind == StepKind.AscendancyTrial), true);

        Assert.Equal(1, session.Character.TrialsDone);
        Assert.Equal(2, session.Advice.Passives.FreeAscendancy);
        var step = session.Advice.NextSteps.First(x => x.Kind == StepKind.AscendancyPassive);
        Assert.Equal(StepUrgency.Now, step.Urgency);
    }

    [Fact]
    public async Task ADifferentLogCharacterTakesOverWhatWasTicked()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        await session.TickAsync(session.Advice!.NextSteps[0], true);
        Assert.Equal("My character", session.Character.Name);

        var log = Path.Combine(Directory.CreateDirectory(Path.Combine(home, "game", "logs")).FullName, "Client.txt");
        await File.WriteAllTextAsync(log, "2026/12/20 18:00:00 1234567 3ef232c2 [INFO Client 312] : Smuk (Duelist) is now level 2\r\n");
        Assert.True(await tracker.SetLogPathAsync(Path.Combine(home, "game")));

        // The tracker looks for a log only now and then when there was none.
        await tracker.StopAsync();
        await tracker.StartAsync();
        Assert.True(await WaitForAsync(() => session.Character.Name == "Smuk"));

        Assert.Equal(Sample.Guide.Id, session.Guide?.Id);
        Assert.Single(session.Character.Gems);
        Assert.Single(tracker.Characters);
    }

    [Fact]
    public async Task ANewCharacterFollowsTheGuideForItsClass()
    {
        await session.StartAsync();
        await tracker.AddAsync("OldWitch", "Witch", 90);
        await session.FollowAsync(Sample.Guide);

        await tracker.AddAsync("NewDuelist", "Duelist", 2);
        Assert.True(await WaitForAsync(() => session is { Character.Name: "NewDuelist", Guide: not null }));

        await tracker.AddAsync("NewMonk", "Monk", 2);
        Assert.True(await WaitForAsync(() => session.Character.Name == "NewMonk"));
        Assert.Null(session.Guide);
    }

    [Fact]
    public async Task NoGuideStaysNoGuide()
    {
        await session.StartAsync();
        await tracker.AddAsync("Smuk", "Duelist", 5);
        await session.FollowAsync(Sample.Guide);
        await session.FollowAsync((string?)null);
        await tracker.SetLevelAsync("smuk", 6);
        await Task.Delay(300);

        Assert.Null(session.Guide);
        Assert.Null(session.Advice);
    }

    [Fact]
    public async Task AStageCanBePinned()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);

        await session.PinStageAsync("main");
        Assert.Equal(("main", StageReason.Pinned), (session.Advice!.Stage.Id, session.Advice.StageReason));
        await session.PinStageAsync("unknown");
        Assert.Equal("main", session.Advice.Stage.Id);
        await session.PinStageAsync(null);
        Assert.Equal(("early", StageReason.Level), (session.Advice.Stage.Id, session.Advice.StageReason));
    }

    [Fact]
    public async Task CopiedItemsAreWorn()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);

        Assert.Equal(GearSlot.Ring1, await session.EquipAsync(Ring));
        Assert.Equal(GearSlot.Ring1, await session.EquipAsync(Ring));
        Assert.Equal(GearSlot.Ring2, await session.EquipAsync(Ring.Replace("10%", "11%")));
        Assert.Null(await session.EquipAsync(Ring, GearSlot.Boots));
        Assert.Null(await session.EquipAsync("Hello"));
        Assert.NotNull(session.Evaluate(Ring));
        Assert.Equal(2, session.Character.Equipment.Count);
    }

    [Fact]
    public async Task ABigWeaponNeedsBothHands()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);

        await session.EquipAsync(Buckler, GearSlot.Offhand1);
        await session.EquipAsync(Buckler, GearSlot.Offhand2);
        Assert.Equal(GearSlot.Weapon1, await session.EquipAsync(Maul, GearSlot.Weapon1));

        Assert.Equal([GearSlot.Weapon1, GearSlot.Offhand2], session.Character.Equipment.Keys.Order());
    }

    [Fact]
    public async Task TheLastTickCanBeTakenBack()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        Assert.Null(session.LastTick);

        var before = session.Character;
        var step = session.Advice!.AllSteps.First(x => x is { CanTick: true, Kind: StepKind.SkillGem, IsDone: false });
        await session.TickAsync(step, true);
        Assert.Equal(step.Title, session.LastTick?.Title);
        Assert.NotEmpty(session.Character.Gems);

        await session.UndoAsync();
        Assert.Null(session.LastTick);
        Assert.Equal(before.Gems.Count, session.Character.Gems.Count);
        Assert.Contains(session.Advice!.AllSteps, x => x.Id == step.Id && !x.IsDone);

        // A second time there is nothing left to take back.
        await session.UndoAsync();
        Assert.Equal(before.Gems.Count, session.Character.Gems.Count);
    }

    [Fact]
    public async Task RewardsCanBeTakenBackToo()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        var reward = provider.GetRequiredService<ICampaignData>().Rewards.First(x => x.Options.Count == 0);

        await session.TickAsync(new NextStep { Id = "reward:" + reward.Id, Kind = StepKind.CampaignReward, RewardId = reward.Id, Title = "Reward" }, true);
        Assert.Contains(reward.Id, session.Character.Rewards.Keys);
        Assert.NotNull(session.LastTick);

        await session.UndoAsync();
        Assert.DoesNotContain(reward.Id, session.Character.Rewards.Keys);
    }

    [Fact]
    public async Task SeveralPassivesAreOneTick()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        var passives = Sample.Nearest.Take(4).Select(x => (x, 0)).ToList();

        await session.TickPassivesAsync(passives, true);
        Assert.Equal(4, session.Character.Passives.Count);
        Assert.Equal("4 passives", session.LastTick?.Title);

        await session.TickPassivesAsync(passives.Take(1).ToList(), false);
        Assert.Equal(3, session.Character.Passives.Count);

        await session.UndoAsync();
        Assert.Equal(4, session.Character.Passives.Count);
    }

    [Fact]
    public async Task GemsAreTickedWithoutAStep()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        var skill = session.Advice!.Skills.All.First(x => x.Supports.Count > 0 && x.State != AdviceState.Done);

        await session.TickGemAsync(skill, null, true);
        await session.TickGemAsync(skill, skill.Supports[0], true);
        var ticked = session.Advice!.Skills.All.First(x => x.Skill.Name == skill.Skill.Name);
        Assert.Equal(AdviceState.Done, ticked.State);
        Assert.Equal(AdviceState.Done, ticked.Supports[0].State);

        await session.TickGemAsync(ticked, ticked.Supports[0], false);
        Assert.NotEqual(AdviceState.Done, session.Advice!.Skills.All.First(x => x.Skill.Name == skill.Skill.Name).Supports[0].State);
    }

    [Fact]
    public async Task AnImportedCharacterMakesTheAdviceExact()
    {
        await session.StartAsync();
        await session.FollowAsync(Sample.Guide);
        await tracker.ApplySnapshotAsync(null, new CharacterSnapshot
        {
            ClassName = "Duelist",
            Level = 30,
            Passives = Sample.Nearest.Take(20).ToDictionary(x => x, _ => 0),
            Spirit = 45,
            Attributes = new AttributeValues(100, 100, 100),
        });
        Assert.True(await WaitForAsync(() => session.Advice?.Character.Level == 30));

        Assert.True(session.Advice!.Passives.IsExact);
        Assert.Equal(45, session.Advice.Spirit.Available);
        Assert.False(session.Advice.Attributes.IsEstimate);
    }

    [Fact]
    public async Task AStageThatCantBeShownLeavesTheOthers()
    {
        var folder = Path.Combine(home, "other");
        await using var other = new ServiceCollection()
            .AddSingleton(new BuildsOptions { DataFolder = folder, HomeFolder = home })
            .AddSingleton<IBuildAdvisor, BrokenAdvisor>()
            .AddSidekickBuilds(folder)
            .BuildServiceProvider();
        var broken = other.GetRequiredService<IBuildSession>();
        await broken.StartAsync();
        await broken.FollowAsync(Sample.Guide);
        Assert.Null(broken.Problem);

        await broken.PinStageAsync("main");

        Assert.Equal("early", broken.Advice!.Stage.Id);
        Assert.Contains("Endgame", broken.Problem);

        await broken.PinStageAsync(null);
        Assert.Null(broken.Problem);
        await other.GetRequiredService<ICharacterTracker>().StopAsync();
    }

    /// <summary>Fails for a pinned stage, as with a guide that nobody thought of.</summary>
    private sealed class BrokenAdvisor : IBuildAdvisor
    {
        public GearNeed GetNeed(BuildAdvice advice, GearSlot slot, Guides.StageItem? wish) => throw new NotSupportedException();

        public BuildAdvice GetAdvice(Guides.BuildGuide guide, CharacterState character, AdviceOptions? options = null) => character.PinnedStageId == null ? Sample.Advisor.GetAdvice(guide, character, options) : throw new InvalidOperationException("Broken on purpose");

        public (Guides.BuildStage Stage, StageReason Reason) GetStage(Guides.BuildGuide guide, CharacterState character) => throw new NotSupportedException();

        public StageChange Compare(Guides.BuildStage from, Guides.BuildStage to, CharacterState? character = null) => throw new NotSupportedException();

        public IReadOnlyList<WantedItem> GetWantedItems(Guides.BuildGuide guide, CharacterState character, Guides.BuildStage? stage = null) => throw new NotSupportedException();

        public IReadOnlyList<StageOverview> GetStages(Guides.BuildGuide guide, CharacterState character) => throw new NotSupportedException();

        public StageComparison? CompareWith(Guides.BuildGuide guide, CharacterState character, string stageId) => throw new NotSupportedException();
    }
}
