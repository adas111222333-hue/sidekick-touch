using Microsoft.Extensions.Logging;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds;

/// <summary>
/// Joins the library, the tracker and the advisors.
/// </summary>
internal sealed class BuildSession(IBuildLibrary library, ICharacterTracker tracker, IBuildAdvisor advisor, IItemAdvisor items, BuildGameData gameData, ILogger<BuildSession> logger) : IBuildSession, IDisposable
{
    /// <summary>The log often has several lines for one thing, e.g. an area and a level up. They should draw the UI only once.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    private static readonly CharacterState StandIn = new();

    private readonly Lock gate = new();

    private int isStarted;

    private int isPending;

    private volatile AdviceOptions options = AdviceOptions.Default;

    private volatile State state = new(null, StandIn, null, null);

    /// <summary>The character before the last tick, to take it back.</summary>
    private volatile Before? before;

    /// <summary>True while a tick is saved, since that raises the same event as news from the log.</summary>
    private volatile bool isTicking;

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public BuildGuide? Guide => state.Guide;

    /// <inheritdoc/>
    public CharacterState Character => state.Character;

    /// <inheritdoc/>
    public BuildAdvice? Advice => state.Advice;

    /// <inheritdoc/>
    public string? Problem => state.Problem;

    /// <inheritdoc/>
    public UndoableTick? LastTick => before is { } last && last.Character.Id == state.Character.Id ? last.Tick : null;

    /// <inheritdoc/>
    public AdviceOptions Options
    {
        get => options;
        set
        {
            options = value;
            Refresh();
        }
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref isStarted, 1) == 1) return;

        await library.LoadAsync();
        library.Changed += OnLibraryChanged;
        tracker.Changed += OnCharacterChanged;
        await tracker.StartAsync(cancellationToken);
        await ChooseGuideAsync();
        Refresh();
    }

    /// <inheritdoc/>
    public async Task FollowAsync(BuildGuide guide)
    {
        await library.SaveAsync(guide);
        await FollowAsync(guide.Id);
    }

    /// <inheritdoc/>
    public async Task FollowAsync(string? guideId)
    {
        var guide = library.Find(guideId);
        if (guide == null && tracker.Current == null) return;

        var character = await GetCharacterAsync(guide);
        before = null;
        await tracker.UpdateAsync(character.Id, x => x with
        {
            // Empty means that the player wants none, so the app doesn't choose one again.
            GuideId = guide?.Id ?? "",
            PinnedStageId = x.GuideId == guide?.Id ? x.PinnedStageId : null,
            DoneSteps = x.GuideId == guide?.Id ? x.DoneSteps : KeepSteps(x.DoneSteps),
        });
        Refresh();
    }

    /// <inheritdoc/>
    public async Task PinStageAsync(string? stageId)
    {
        if (Guide is not { } guide || stageId != null && guide.FindStage(stageId) == null) return;

        var character = await GetCharacterAsync(guide);
        await tracker.UpdateAsync(character.Id, x => x with
        {
            PinnedStageId = stageId,
        });
        Refresh();
    }

    /// <inheritdoc/>
    public async Task TickAsync(NextStep step, bool isDone)
    {
        var character = await GetCharacterAsync(Guide);
        await SaveTickAsync(character, step.Title, () => step is { Kind: StepKind.CampaignReward, RewardId: { } reward }
                                                      ? tracker.SetRewardAsync(character.Id, reward, isDone, step.RewardOptionIndex)
                                                      : tracker.UpdateAsync(character.Id, x => Tick(x, step, isDone)));
    }

    /// <inheritdoc/>
    public Task TickGemAsync(SkillAdvice skill, SupportAdvice? support, bool isDone) => TickAsync(GetGemStep(skill, support), isDone);

    /// <inheritdoc/>
    public async Task TickSkillAsync(SkillAdvice skill, bool isDone)
    {
        var steps = skill.Supports.Where(x => x.State != AdviceState.Later).Select(x => GetGemStep(skill, x)).ToList();
        if (skill.Gem?.Kind != GemKind.Granted) steps.Insert(0, GetGemStep(skill, null));

        var character = await GetCharacterAsync(Guide);
        await SaveTickAsync(character, skill.Skill.Name, () => tracker.UpdateAsync(character.Id, x => steps.Aggregate(x, (all, step) => Tick(all, step, isDone))));
    }

    /// <inheritdoc/>
    public async Task TickSkillSetsAsync(IReadOnlyList<SkillSet> skills, bool isDone)
    {
        if (skills.Count == 0) return;

        var character = await GetCharacterAsync(Guide);
        await SaveTickAsync(character, skills.Count == 1 ? skills[0].Skill.Skill.Name : $"{skills.Count} skills", () => tracker.UpdateAsync(character.Id, x => x with
        {
            DoneSteps = skills.Aggregate(x.DoneSteps, (all, skill) => With(all, StepIds.SkillSet(skill.Skill.Skill.GemId ?? skill.Skill.Skill.Name, skill.WeaponSet), isDone)),
        }));
    }

    private static NextStep GetGemStep(SkillAdvice skill, SupportAdvice? support)
    {
        var id = skill.Skill.GemId ?? skill.Skill.Name;
        return new NextStep
        {
            Id = support == null ? StepIds.Gem(id) : StepIds.Support(id, support.Support.GemId ?? support.Support.Name),
            Kind = support == null ? StepKind.SkillGem : StepKind.SupportGem,
            Title = support?.Support.Name ?? skill.Skill.Name,
            GemId = support == null ? skill.Skill.GemId : support.Support.GemId,
        };
    }

    /// <inheritdoc/>
    public async Task TickPassivesAsync(IReadOnlyList<(int NodeId, int WeaponSet)> passives, bool isTaken)
    {
        if (passives.Count == 0) return;

        var character = await GetCharacterAsync(Guide);
        var title = passives.Count == 1 ? gameData.FindPassive(passives[0].NodeId)?.Name ?? "1 passive" : $"{passives.Count} passives";
        await SaveTickAsync(character, title, () => tracker.UpdateAsync(character.Id, x => x with
        {
            Passives = passives.Aggregate(x.Passives, (all, passive) => With(all, passive.NodeId, passive.WeaponSet, isTaken)),
        }));
    }

    /// <inheritdoc/>
    public async Task UndoAsync()
    {
        if (LastTick == null || before is not { Character: { } old }) return;

        before = null;

        // Only what can be ticked. The log may have changed the level or the area since then.
        await tracker.UpdateAsync(old.Id, x => x with
        {
            Passives = old.Passives,
            Gems = old.Gems,
            DoneSteps = old.DoneSteps,
            Rewards = old.Rewards,
            TrialsDone = old.TrialsDone,
            Spirit = old.Spirit,
            Attributes = old.Attributes,
        });
        Refresh();
    }

    /// <inheritdoc/>
    public ItemVerdict? Evaluate(string? itemText)
    {
        var (guide, character, advice, _) = state;
        return guide == null ? null : items.Evaluate(itemText, guide, character, advice?.Stage, advice?.Needs);
    }

    /// <inheritdoc/>
    public async Task<GearSlot?> EquipAsync(string itemText, GearSlot? slot = null)
    {
        if (items.Parse(itemText) is not { } item) return null;

        var character = await GetCharacterAsync(Guide);
        var slots = items.GetSlots(item, character);
        var chosen = slot ?? ChooseSlot(item, slots, character);
        if (chosen is not { } place || !slots.Contains(place) && slot == null) return null;

        // Some slots are only listed for a few characters, but the player knows best. An amulet still can't be worn as boots.
        if (!slots.Contains(place) && !ItemSlots.Get(item.ItemClass).Contains(place)) return null;

        await tracker.SetEquipmentAsync(character.Id, place, itemText);
        if (GetBlockedSlot(place, item, character) is { } blocked) await tracker.SetEquipmentAsync(character.Id, blocked, null);

        Refresh();
        return place;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        library.Changed -= OnLibraryChanged;
        tracker.Changed -= OnCharacterChanged;
    }

    /// <summary>Changes a character for a ticked step. What a step is about is kept in its own place, because the log and an import change it too.</summary>
    private static CharacterState Tick(CharacterState character, NextStep step, bool isDone)
    {
        switch (step.Kind)
        {
            case StepKind.AscendancyTrial when int.TryParse(step.Id.Split(':')[^1], out var trial):
                return character with
                {
                    TrialsDone = isDone ? Math.Max(character.TrialsDone ?? 0, trial) : trial - 1,
                };

            case StepKind.Passive or StepKind.WeaponSetPassive or StepKind.AscendancyPassive when step.NodeIds.Count > 0:
                // A step to give passives back is the other way around.
                var isTaken = step.Id == StepIds.Refund ? !isDone : isDone;
                var passives = character.Passives;
                for (var i = 0; i < step.NodeIds.Count; i++) passives = With(passives, step.NodeIds[i], step.NodeSets.Count > i ? step.NodeSets[i] : step.WeaponSet, isTaken);
                return character with
                {
                    Passives = passives,
                };

            case StepKind.SkillGem or StepKind.SpiritGem when step.GemId != null:
                // The step says the best level that can be used, not the one the player really got. So the level stays unknown.
                return character with
                {
                    Gems = With(character.Gems, step.GemId, character.Gems.GetValueOrDefault(step.GemId), isDone),
                    DoneSteps = With(character.DoneSteps, step.Id, isDone),
                };

            case StepKind.GemUpgrade when step is { GemId: { } gem, GemLevel: { } level }:
                return character with
                {
                    Gems = With(character.Gems, gem, isDone ? level : 0, true),
                };

            case StepKind.SupportGem when !isDone && step.GemId != null && character.Gems.ContainsKey(step.GemId):
                // It came with an import. Take it out there too, or the tick would come back at once.
                return character with
                {
                    Gems = With(character.Gems, step.GemId, 0, false),
                    DoneSteps = With(character.DoneSteps, step.Id, false),
                };

            default:
                return character with
                {
                    DoneSteps = With(character.DoneSteps, step.Id, isDone),
                };
        }
    }

    private static Dictionary<TKey, TValue> With<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> values, TKey key, TValue value, bool isIn) where TKey : notnull
    {
        var result = new Dictionary<TKey, TValue>(values);
        if (isIn) result[key] = value;
        else result.Remove(key);
        return result;
    }

    private static HashSet<string> With(IReadOnlySet<string> values, string value, bool isIn)
    {
        var result = new HashSet<string>(values);
        if (isIn) result.Add(value);
        else result.Remove(value);
        return result;
    }

    /// <summary>Another guide has other supports in the same skill, but the gems and items the player has stay the same.</summary>
    private static HashSet<string> KeepSteps(IReadOnlySet<string> steps) => steps.Where(x => x.StartsWith("gem:", StringComparison.Ordinal) || x.StartsWith("support:", StringComparison.Ordinal) || x.StartsWith("skipped:", StringComparison.Ordinal) || x.StartsWith("item:", StringComparison.Ordinal)).ToHashSet();

    /// <summary>
    /// The slot for an item that fits into more than one: where it is worn already, else an empty one, except when the guide clearly wants it in another.
    /// </summary>
    private GearSlot? ChooseSlot(CopiedItem item, IReadOnlyList<GearSlot> slots, CharacterState character)
    {
        if (slots.Count == 0) return null;

        foreach (var worn in slots)
        {
            if (character.Equipment.GetValueOrDefault(worn) == item.Text) return worn;
        }

        var ratings = Guide is { } guide ? items.Evaluate(item.Text, guide, character, Advice?.Stage).Slots.Where(x => slots.Contains(x.Slot)).ToList() : [];
        var empty = slots.Where(x => !character.Equipment.ContainsKey(x)).ToList();
        if (ratings.Count == 0) return empty.Count > 0 ? empty[0] : slots[0];

        const int ClearlyBetter = 20;
        var best = ratings[0];
        var free = ratings.FirstOrDefault(x => empty.Contains(x.Slot));
        return free == null || best.IsBuildUnique || best.Score >= free.Score + ClearlyBetter ? best.Slot : free.Slot;
    }

    /// <summary>The other hand, when it can't hold anything any more because of a weapon for two hands.</summary>
    private GearSlot? GetBlockedSlot(GearSlot slot, CopiedItem item, CharacterState character)
    {
        if (!slot.IsWeapon()) return null;

        var other = slot switch
        {
            GearSlot.Weapon1 => GearSlot.Offhand1,
            GearSlot.Offhand1 => GearSlot.Weapon1,
            GearSlot.Weapon2 => GearSlot.Offhand2,
            GearSlot.Offhand2 => GearSlot.Weapon2,
            GearSlot.Weapon3 => GearSlot.Offhand3,
            _ => GearSlot.Weapon3,
        };
        if (!character.Equipment.TryGetValue(other, out var text) || items.Parse(text) is not { } held) return null;

        var (main, off) = slot.IsMainHand() ? (item, held) : (held, item);
        if (!ItemSlots.IsTwoHanded(main.ItemClass) || off.ItemClass == "Quivers") return null;

        // Giant's Blood allows a big weapon in one hand.
        if (main.ItemClass.StartsWith("Two Hand", StringComparison.OrdinalIgnoreCase) && gameData.FindNotable("Giant's Blood") is { } passive
            && (character.Passives.ContainsKey(passive.Id) || Advice?.Stage.Passives.Any(x => x.NodeId == passive.Id) == true)) return null;

        return other;
    }

    /// <summary>Saves a tick, and remembers how the character was before it.</summary>
    private async Task SaveTickAsync(CharacterState character, string title, Func<Task> save)
    {
        isTicking = true;
        try
        {
            await save();
        }
        finally
        {
            isTicking = false;
        }

        before = new Before(character, new UndoableTick(title, DateTimeOffset.Now));
        Refresh();
    }

    /// <summary>The played character. When the game's log didn't show one yet, one is made that the real one takes over later.</summary>
    private async Task<CharacterState> GetCharacterAsync(BuildGuide? guide) => tracker.Current ?? await tracker.AddAsync(CharacterBook.PlaceholderName, guide?.ClassName, 1);

    /// <summary>
    /// A new character of the class of a saved guide follows it at once. Most players save the guide first and then make the character, while the app still
    /// thinks that the last one is played.
    /// </summary>
    private async Task ChooseGuideAsync()
    {
        if (tracker.Current is not { GuideId: null, ClassName: { } className } character) return;

        var recent = tracker.Characters.Select(x => library.Find(x.GuideId)).OfType<BuildGuide>();
        var guide = recent.Concat(library.Guides).FirstOrDefault(x => string.Equals(x.ClassName, className, StringComparison.OrdinalIgnoreCase)
                                                                     && (character.Ascendancy == null || x.Ascendancy == null || x.Ascendancy == character.Ascendancy));
        if (guide == null) return;

        await tracker.UpdateAsync(character.Id, x => x.GuideId != null ? x : x with
        {
            GuideId = guide.Id,
        });
    }

    private void OnLibraryChanged(object? sender, EventArgs args) => Schedule();

    private void OnCharacterChanged(object? sender, CharacterChangedEventArgs args)
    {
        // The log or an import brought something new, which would be lost with an undo.
        const CharacterChange News = CharacterChange.Selected | CharacterChange.Passives | CharacterChange.Rewards;
        if (!isTicking && (args.Change & News) != CharacterChange.None) before = null;

        Schedule();
    }

    private void Schedule()
    {
        if (Interlocked.Exchange(ref isPending, 1) == 1) return;

        _ = Task.Run(async () =>
        {
            await Task.Delay(Pause);

            // A call of the player was faster and has everything already.
            if (Volatile.Read(ref isPending) == 0) return;

            try
            {
                await ChooseGuideAsync();
                Refresh();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[Builds] The advice could not be updated.");
            }
        });
    }

    private void Refresh()
    {
        lock (gate)
        {
            Interlocked.Exchange(ref isPending, 0);
            var character = tracker.Current ?? StandIn;
            var guide = library.Find(character.GuideId);
            var advice = GetAdvice(guide, character);
            string? problem = null;
            if (advice == null && guide?.FindStage(character.PinnedStageId) is { } pinned)
            {
                // The other stages still work, and with nothing at all the player would be stuck without knowing why.
                advice = GetAdvice(guide, character with
                {
                    PinnedStageId = null,
                });
                problem = $"The stage {pinned.Name} could not be shown, so this is the one for your level.";
            }
            else if (advice == null && guide != null)
            {
                problem = $"{guide.Name} could not be shown. Get it again on this page.";
            }

            state = new State(guide, character, advice, problem);
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private BuildAdvice? GetAdvice(BuildGuide? guide, CharacterState character)
    {
        if (guide is not { Stages.Count: > 0 }) return null;

        try
        {
            return advisor.GetAdvice(guide, character, options);
        }
        catch (Exception exception)
        {
            // A guide is data from outside. One strange guide must not stop the app from following the game.
            logger.LogError(exception, "[Builds] No advice for the guide {GuideId} in the stage {StageId}.", guide.Id, character.PinnedStageId);
            return null;
        }
    }

    /// <summary>A character before something was ticked.</summary>
    private sealed record Before(CharacterState Character, UndoableTick Tick);

    /// <summary>All results of one calculation, so that they always fit together.</summary>
    private sealed record State(BuildGuide? Guide, CharacterState Character, BuildAdvice? Advice, string? Problem);
}
