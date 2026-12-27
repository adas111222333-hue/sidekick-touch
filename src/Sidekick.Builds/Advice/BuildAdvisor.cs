using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Puts the parts of the advice together.
/// </summary>
internal sealed class BuildAdvisor(IBuildGameData gameData, ICampaignData campaign, IItemAdvisor items) : IBuildAdvisor
{
    private readonly SkillsAdvisor skills = new(gameData);

    private readonly SpiritAdvisor spirit = new(gameData, new SkillsAdvisor(gameData));

    private readonly PassivesAdvisor passives = new(gameData);

    private readonly AttributesAdvisor attributes = new(gameData);

    private readonly ResistancesAdvisor resistances = new(campaign);

    private readonly WeaponSetsAdvisor weaponSets = new(gameData);

    private readonly GearAdvisor gear = new();

    private readonly GearNeedsAdvisor needs = new(gameData);

    private readonly CampaignAdvisor checklist = new(campaign);

    private readonly StageComparer comparer = new(gameData);

    private readonly StepsAdvisor steps = new();

    private readonly WantedItemsAdvisor wanted = new(gameData);

    /// <inheritdoc/>
    public BuildAdvice GetAdvice(BuildGuide guide, CharacterState character, AdviceOptions? options = null)
    {
        options ??= AdviceOptions.Default;
        var (stage, reason) = StagePicker.Pick(guide, character);
        var next = GetNextStage(guide, stage);
        (var facts, var isSwapped) = GetFacts(guide, stage, character);
        stage = facts.Stage;
        if (isSwapped && next != null) next = WeaponSetsAdvisor.Swap(next);

        var skillsAdvice = skills.GetAdvice(facts);
        var passivesAdvice = passives.GetAdvice(facts, next, options);
        var advice = new BuildAdvice
        {
            Guide = guide,
            Character = character,
            Stage = stage,
            StageReason = reason,
            NextStage = next,
            NextStageChange = next == null ? null : comparer.Compare(stage, next, character),
            Skills = skillsAdvice,
            Passives = passivesAdvice,
            Spirit = spirit.GetAdvice(facts, skillsAdvice, passivesAdvice),
            Attributes = attributes.GetAdvice(facts, skillsAdvice, passivesAdvice, options),
            Resistances = resistances.GetAdvice(facts, passivesAdvice),
            WeaponSets = weaponSets.GetAdvice(facts, skillsAdvice, isSwapped),
            Gear = gear.GetAdvice(facts),
            WantedItems = wanted.GetItems(facts, skillsAdvice),
            Campaign = checklist.GetAdvice(facts),
        };

        advice = advice with { Needs = needs.GetNeeds(advice) };
        var all = steps.GetSteps(advice, facts, options);
        return advice with
        {
            AllSteps = all,
            NextSteps = Shorten(all.Where(x => !x.IsDone).ToList(), options.MaxSteps),
        };
    }

    /// <inheritdoc/>
    public (BuildStage Stage, StageReason Reason) GetStage(BuildGuide guide, CharacterState character) => StagePicker.Pick(guide, character);

    /// <inheritdoc/>
    public StageChange Compare(BuildStage from, BuildStage to, CharacterState? character = null) => comparer.Compare(from, to, character);

    /// <inheritdoc/>
    public GearNeed GetNeed(BuildAdvice advice, GearSlot slot, StageItem? wish) => needs.GetNeed(advice, slot, wish);

    /// <inheritdoc/>
    public IReadOnlyList<WantedItem> GetWantedItems(BuildGuide guide, CharacterState character, BuildStage? stage = null)
    {
        var (facts, _) = GetFacts(guide, stage ?? StagePicker.Pick(guide, character).Stage, character);
        return wanted.GetItems(facts, skills.GetAdvice(facts));
    }

    /// <inheritdoc/>
    public IReadOnlyList<StageOverview> GetStages(BuildGuide guide, CharacterState character)
    {
        var current = StagePicker.Pick(guide, character).Stage.Id;
        var fitting = StagePicker.PickByLevel(guide, character).Id;
        return guide.Stages.Select(x => GetOverview(GetPinned(guide, character, x), current, fitting)).ToList();
    }

    /// <inheritdoc/>
    public StageComparison? CompareWith(BuildGuide guide, CharacterState character, string stageId)
    {
        if (guide.FindStage(stageId) is not { } stage) return null;

        var before = GetAdvice(guide, character);
        var after = GetPinned(guide, character, stage);
        var have = before.Attributes.Current;
        return new StageComparison
        {
            Change = comparer.Compare(before.Stage, after.Stage, character),
            Overview = GetOverview(after, before.Stage.Id, StagePicker.PickByLevel(guide, character).Id),
            OpenSkills = after.Skills.All.Where(x => x.State != AdviceState.Done || x.Supports.Any(support => support.State != AdviceState.Done)).ToList(),
            OpenItems = after.WantedItems.Where(x => !x.IsOwned).ToList(),
            Spirit = after.Spirit.Available,
            IsSpiritEstimate = after.Spirit.IsEstimate,
            Attributes = have,
            AreAttributesEstimated = before.Attributes.IsEstimate,
            MissingAttributes = have is { } values ? values.MissingFor(after.Attributes.NeededForStage) : default,
            SupportAttributes = after.Attributes.Supports,
        };
    }

    /// <summary>The advice as if the player had pinned a stage.</summary>
    private BuildAdvice GetPinned(BuildGuide guide, CharacterState character, BuildStage stage) => GetAdvice(guide, character with
    {
        PinnedStageId = stage.Id,
    });

    private static StageOverview GetOverview(BuildAdvice advice, string current, string fitting)
    {
        // Gems that come with an item are there with the item.
        var gems = advice.Skills.All.SelectMany(x => x.Supports.Select(support => support.State).Concat(x.Gem?.Kind == GemKind.Granted ? [] : [x.State])).ToList();
        var slots = advice.WantedItems.Where(x => x is { Kind: WantedKind.Gear, Slot: not null }).GroupBy(x => x.Slot).ToList();
        var passives = advice.Stage.Passives.Concat(advice.Stage.AscendancyPassives).Select(x => (x.NodeId, x.WeaponSet)).Distinct().ToList();
        return new StageOverview
        {
            Stage = advice.Stage,
            IsCurrent = advice.Stage.Id == current,
            FitsLevel = advice.Stage.Id == fitting,
            Gems = new Progress(gems.Count(x => x == AdviceState.Done), gems.Count),
            Gear = new Progress(slots.Count(x => x.Any(item => item.IsOwned)), slots.Count),
            Passives = new Progress(passives.Count(x => advice.Character.Passives.ContainsKey(x.NodeId)), passives.Count),
            IsGearKnown = !advice.Gear.NoGearKnown,
            ArePassivesKnown = advice.Character.Passives.Count > 0,
            Spirit = advice.Spirit.NeededForStage,
            Attributes = advice.Attributes.NeededForStage,
        };
    }

    /// <summary>The character in a stage, with the stage the way the character plays it.</summary>
    private (CharacterFacts Facts, bool IsSwapped) GetFacts(BuildGuide guide, BuildStage stage, CharacterState character)
    {
        // A player who picks a stage before its level wants to use it now. Only what the gems themselves need still counts, or everything would be for later.
        if (character.Level < stage.MinLevel) stage = WithoutStart(stage);

        // Which set is called 1 makes no difference in the game. So the guide is turned around for those who have it the other way.
        var facts = new CharacterFacts(gameData, campaign, items, guide, stage, character);
        return weaponSets.IsSwapped(facts) ? (new CharacterFacts(gameData, campaign, items, guide, WeaponSetsAdvisor.Swap(stage), character), true) : (facts, false);
    }

    private static BuildStage WithoutStart(BuildStage stage) => stage with
    {
        Skills = stage.Skills.Select(skill => skill with
        {
            FromLevel = skill.FromLevel <= stage.MinLevel ? null : skill.FromLevel,
            Supports = skill.Supports.Select(support => support with
            {
                FromLevel = support.FromLevel <= stage.MinLevel ? null : support.FromLevel,
            }).ToList(),
        }).ToList(),
    };

    /// <summary>The stage after one, without those that are only other ways to play at the same level.</summary>
    private static BuildStage? GetNextStage(BuildGuide guide, BuildStage stage)
    {
        var later = guide.Stages.SkipWhile(x => x.Id != stage.Id).Skip(1).ToList();
        return later.FirstOrDefault(x => x.MinLevel > stage.MinLevel) ?? later.FirstOrDefault();
    }

    /// <summary>
    /// The short list. A new stage can bring a dozen gems at once, and they would hide everything else, so a kind gets only a few places at first.
    /// </summary>
    private static List<NextStep> Shorten(List<NextStep> open, int count)
    {
        const int PlacesPerKind = 3;
        var first = open.GroupBy(x => x.Kind).SelectMany(x => x.Take(PlacesPerKind)).ToHashSet();
        var chosen = open.Where(first.Contains).Take(count).ToHashSet();
        foreach (var step in open.TakeWhile(_ => chosen.Count < count)) chosen.Add(step);
        return open.Where(chosen.Contains).ToList();
    }
}
