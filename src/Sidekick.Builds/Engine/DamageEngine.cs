using System.ComponentModel;
using System.Diagnostics;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Import;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// Keeps the engine running while there are questions, with the character that is played now.
/// </summary>
/// <param name="files">Where the engine is.</param>
/// <param name="tracker">Knows the character.</param>
/// <param name="parser">Reads what the character had when its code was made.</param>
/// <param name="gameData">The gems and passives of planned characters.</param>
/// <param name="campaign">What quests give planned characters.</param>
/// <param name="library">Has the guide of the played character, which knows the weapon set of each skill.</param>
/// <param name="logger">The logger.</param>
internal sealed class DamageEngine(EngineFiles files, ICharacterTracker tracker, PobParser parser, IBuildGameData gameData, ICampaignData campaign, IBuildLibrary library, ILogger<DamageEngine> logger) : IDamageEngine, IDisposable
{
    /// <summary>
    /// The engine needs as much memory as a web page. The game can have it back after this time without questions.
    /// </summary>
    private static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How many items are tried with one question. The engine only answers when all are done, and on a slow computer one can take a third of a second.
    /// </summary>
    private const int ItemsPerQuestion = 25;

    private readonly PlannedCharacterCode planner = new(gameData, campaign);

    private readonly SemaphoreSlim gate = new(1, 1);

    private EngineProcess? process;

    private Timer? idle;

    private DateTime lastUse;

    /// <summary>
    /// What the engine has loaded, and what came out of it. Null profile for a character it can't work with.
    /// </summary>
    private (CharacterState Character, IReadOnlyDictionary<string, int> Sets, DamageProfile? Profile)? loaded;

    /// <summary>
    /// The planned character the engine has loaded instead of the played one.
    /// </summary>
    private WornPlan? planned;

    /// <summary>
    /// The key of the last planned character that can't be loaded, so it isn't tried again for every item.
    /// </summary>
    private string? brokenPlan;

    /// <inheritdoc/>
    public event Action? Changed;

    /// <inheritdoc/>
    public bool IsAvailable { get; } = files.Exist;

    /// <inheritdoc/>
    public bool HasCharacter => tracker.Current?.Code != null;

    /// <inheritdoc/>
    public Task<DamageProfile?> GetProfileAsync(CancellationToken cancellationToken = default) => UseAsync((_, profile) => Task.FromResult(profile), cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<IReadOnlyList<ItemEffect>>?> CompareAsync(IReadOnlyList<string> itemTexts, CancellationToken cancellationToken = default) => UseAsync<IReadOnlyList<IReadOnlyList<ItemEffect>>>(async (engine, _) =>
    {
        if (itemTexts.Count == 0) return [];

        var answer = await engine.AskAsync<CompareAnswer>("compare", new Dictionary<string, object?> { ["items"] = itemTexts });
        return answer.Results
            .Select(item => (IReadOnlyList<ItemEffect>)item.Slots
                .Select(x => new ItemEffect(x.Slot, PlaceNames.Find(x.Slot), x.Worn, new NumbersChange(answer.Numbers, x.Numbers)))
                .OrderByDescending(x => x.Change.Worth)
                .ToList())
            .ToList();
    }, cancellationToken);

    /// <inheritdoc/>
    public Task<CraftOptions?> GetCraftAsync(string itemText, CancellationToken cancellationToken = default) => UseAsync<CraftOptions>(async (engine, _) => await AskCraftAsync(engine, itemText, null), cancellationToken, needsCharacter: false);

    /// <inheritdoc/>
    public Task<CraftOptions?> GetCraftAsync(Outfit outfit, GearSlot slot, CancellationToken cancellationToken = default) => outfit.Gear.TryGetValue(slot, out var text)
        ? WearAndAskAsync<CraftOptions>(outfit, async engine => await AskCraftAsync(engine, text, slot), cancellationToken)
        : Task.FromResult<CraftOptions?>(null);

    /// <inheritdoc/>
    public Task<IReadOnlyList<SocketPlace>?> GetSocketsAsync(Outfit? outfit, IReadOnlyList<string>? names, CancellationToken cancellationToken = default) => WearAndAskAsync<IReadOnlyList<SocketPlace>>(outfit, async engine =>
    {
        var answer = await engine.AskAsync<ExtrasAnswer>("sockets", new Dictionary<string, object?> { ["names"] = names });
        return answer.Places
            .Where(x => PlaceNames.Find(x.Slot) != null && x.Numbers != null)
            .Select(x => new SocketPlace(PlaceNames.Find(x.Slot)!.Value, x.Empty, x.Numbers!, x.Runes.Select(ToExtra).ToList()))
            .ToList();
    }, cancellationToken);

    /// <inheritdoc/>
    public Task<AnointChoices?> ListAnointsAsync(Outfit? outfit, CancellationToken cancellationToken = default) => WearAndAskAsync<AnointChoices>(outfit, async engine =>
    {
        var answer = await engine.AskAsync<ExtrasAnswer>("anoints", new Dictionary<string, object?> { ["onlyNames"] = true });
        return new AnointChoices(answer.Current, null, answer.Anoints.Select(ToExtra).ToList());
    }, cancellationToken);

    /// <inheritdoc/>
    public Task<AnointChoices?> TryAnointsAsync(Outfit? outfit, IReadOnlyList<string> names, CancellationToken cancellationToken = default) => WearAndAskAsync<AnointChoices>(outfit, async engine =>
    {
        AnointChoices? result = null;
        foreach (var part in names.Chunk(ItemsPerQuestion))
        {
            cancellationToken.ThrowIfCancellationRequested();
            lastUse = DateTime.UtcNow;
            var answer = await engine.AskAsync<ExtrasAnswer>("anoints", new Dictionary<string, object?> { ["names"] = part });
            result = new AnointChoices(answer.Current, answer.Numbers, [.. result?.All ?? [], .. answer.Anoints.Select(ToExtra)]);
        }

        return result;
    }, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<UniqueTry>?> TryUniquesAsync(Outfit? outfit, IReadOnlyList<GearSlot> slots, IReadOnlyList<string> names, CancellationToken cancellationToken = default) => WearAndAskAsync<IReadOnlyList<UniqueTry>>(outfit, async engine =>
    {
        var result = new List<UniqueTry>();
        foreach (var part in names.Chunk(ItemsPerQuestion))
        {
            cancellationToken.ThrowIfCancellationRequested();
            lastUse = DateTime.UtcNow;
            var answer = await engine.AskAsync<ExtrasAnswer>("uniques", new Dictionary<string, object?> { ["names"] = part, ["slots"] = slots.Select(PlaceNames.Get).ToList() });
            result.AddRange(answer.Uniques.Where(x => PlaceNames.Find(x.Slot) != null && x.Numbers != null).Select(x => new UniqueTry(PlaceNames.Find(x.Slot)!.Value, x.Name, x.Base, x.Lines, x.Numbers!)));
        }

        return result;
    }, cancellationToken);

    private static ItemExtra ToExtra(ExtrasAnswer.Entry entry) => new(entry.Name, entry.Text, entry.Count, entry.Needs, entry.Numbers);

    /// <summary>
    /// Asks something about a planned character, or about the one that is played.
    /// </summary>
    private Task<T?> WearAndAskAsync<T>(Outfit? outfit, Func<EngineProcess, Task<T?>> action, CancellationToken cancellationToken)
        where T : class => outfit == null
        ? UseAsync((engine, _) => action(engine), cancellationToken)
        : AskAsync(async engine => await WearAsync(engine, outfit.Character, outfit.Gear, needsProfile: false) ? await action(engine) : null, cancellationToken);

    private static async Task<CraftOptions> AskCraftAsync(EngineProcess engine, string itemText, GearSlot? slot)
    {
        var answer = await engine.AskAsync<CraftAnswer>("craft", new Dictionary<string, object?> { ["text"] = itemText, ["slot"] = slot is { } place ? PlaceNames.Get(place) : null });
        var tiers = answer.Modifiers.GroupBy(x => (x.Type, x.Group)).ToDictionary(x => x.Key, x => x.OrderBy(y => y.Tier).ToList());
        return new CraftOptions
        {
            Slot = answer.Place == null ? null : PlaceNames.Find(answer.Place),
            AsItIs = answer is { Now: { } now, With: { } with } ? new NumbersChange(now, with) : null,
            Prefixes = answer.Prefixes,
            Suffixes = answer.Suffixes,
            Most = (int)answer.Most,
            IsGuess = answer.IsGuess,
            Modifiers = answer.Modifiers.Select(x => new CraftModifier(x.Type == "Prefix", x.Group, x.Tier, x.Level, x.Text, GetChange(answer.With, Estimate(tiers[(x.Type, x.Group)], x)))).ToList(),
        };
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CraftAddition>?> GetRunesAsync(string itemText, CancellationToken cancellationToken = default) => GetAdditionsAsync("runes", x => x.Runes, itemText, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CraftAddition>?> GetEssencesAsync(string itemText, CancellationToken cancellationToken = default) => GetAdditionsAsync("essences", x => x.Essences, itemText, cancellationToken);

    private Task<IReadOnlyList<CraftAddition>?> GetAdditionsAsync(string question, Func<CraftAnswer, IReadOnlyList<CraftAnswer.Entry>> select, string itemText, CancellationToken cancellationToken) => UseAsync<IReadOnlyList<CraftAddition>>(async (engine, _) =>
    {
        var answer = await engine.AskAsync<CraftAnswer>(question, new Dictionary<string, object?> { ["text"] = itemText });
        return select(answer)
            .Select(x => new CraftAddition(x.Name, x.Text, x.Count, GetChange(answer.With, x.Numbers)))
            .OrderByDescending(x => x.Change?.Worth ?? double.MinValue)
            .ToList();
    }, cancellationToken);

    private static NumbersChange? GetChange(CharacterNumbers? before, CharacterNumbers? after) => before == null || after == null ? null : new NumbersChange(before, after);

    /// <summary>
    /// Only some tiers of a modifier are tried. The others are between them.
    /// </summary>
    /// <param name="tiers">All tiers, the best first.</param>
    /// <param name="wanted">The tier to know about.</param>
    internal static CharacterNumbers? Estimate(IReadOnlyList<CraftAnswer.Entry> tiers, CraftAnswer.Entry wanted)
    {
        if (wanted.Numbers != null) return wanted.Numbers;

        var better = tiers.LastOrDefault(x => x.Tier < wanted.Tier && x.Numbers != null);
        var worse = tiers.FirstOrDefault(x => x.Tier > wanted.Tier && x.Numbers != null);
        if (better?.Numbers is not { } high || worse?.Numbers is not { } low) return better?.Numbers ?? worse?.Numbers;

        var share = (worse.Tier - wanted.Tier) / (double)(worse.Tier - better.Tier);
        return new CharacterNumbers
        {
            Damage = low.Damage + (share * (high.Damage - low.Damage)),
            HitPool = low.HitPool + (share * (high.HitPool - low.HitPool)),
            Life = low.Life + (share * (high.Life - low.Life)),
            EnergyShield = low.EnergyShield + (share * (high.EnergyShield - low.EnergyShield)),
        };
    }

    /// <inheritdoc/>
    public async Task ChooseSkillAsync(string name)
    {
        if (tracker.Current is not { } character) return;

        await tracker.UpdateAsync(character.Id, x => x with { MainSkill = name });
        await GetProfileAsync();
        Changed?.Invoke();
    }

    /// <inheritdoc/>
    public Task<DamageProfile?> PlanAsync(PlannedCharacter character, IReadOnlyDictionary<GearSlot, string> gear, CancellationToken cancellationToken = default) =>
        AskAsync(async engine => await WearAsync(engine, character, gear, needsProfile: true) ? planned?.Profile : null, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<CharacterNumbers?>?> TryInPlaceAsync(PlannedCharacter character, IReadOnlyDictionary<GearSlot, string> gear, GearSlot slot, IReadOnlyList<string> items, CancellationToken cancellationToken = default) => AskAsync<IReadOnlyList<CharacterNumbers?>>(async engine =>
    {
        if (!await WearAsync(engine, character, gear, needsProfile: false)) return null;

        var result = new List<CharacterNumbers?>(items.Count);
        foreach (var part in items.Chunk(ItemsPerQuestion))
        {
            cancellationToken.ThrowIfCancellationRequested();
            lastUse = DateTime.UtcNow;
            var answer = await engine.AskAsync<TryAnswer>("try", new Dictionary<string, object?> { ["slot"] = PlaceNames.Get(slot), ["items"] = part });
            result.AddRange(answer.Results.Select(x => x.Numbers));
        }

        return result;
    }, cancellationToken);

    /// <summary>
    /// Brings the planned character up to date.
    /// </summary>
    /// <returns>False when it can't be loaded.</returns>
    private async Task<bool> WearAsync(EngineProcess engine, PlannedCharacter character, IReadOnlyDictionary<GearSlot, string> gear, bool needsProfile)
    {
        if (planned?.Key != character.Key)
        {
            if (brokenPlan == character.Key || CreatePlan(character) is not var (question, content)) return false;

            // Whatever happens now, the played character isn't there any more.
            loaded = null;
            planned = null;
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var answer = await engine.AskAsync<LoadAnswer>(question, content);
                planned = new WornPlan(character.Key, answer.IsOutdated);
            }
            catch (EngineException)
            {
                brokenPlan = character.Key;
                throw;
            }

            logger.LogInformation("[Engine] Loaded a planned level {Level} {Class} in {Time} ms.", character.Level, character.IsPlayed ? "of the player" : character.ClassName, stopwatch.ElapsedMilliseconds);
        }

        if (planned.Has(gear, character) && (planned.Profile != null || !needsProfile)) return true;

        // Unknown until the answer is there, so an error in between can't leave the wrong gear behind.
        planned = new WornPlan(planned.Key, planned.IsOutdated);
        var worn = await engine.AskAsync<WearAnswer>("wear", new Dictionary<string, object?>
        {
            ["items"] = gear.Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToDictionary(x => PlaceNames.Get(x.Key), x => x.Value),
            ["skill"] = character.MainSkill,
            ["other"] = character.OtherSkill,
            ["all"] = needsProfile,
        });
        if (worn.Left.Count > 0) logger.LogWarning("[Engine] The planned character can't wear what is in {Slots}.", string.Join(", ", worn.Left));

        var skills = worn.Skills?.OrderByDescending(x => x.Damage).ToList();
        planned = planned with
        {
            // A copy, as the caller may go on with the same dictionary.
            Gear = gear.ToDictionary(x => x.Key, x => x.Value),
            MainSkill = character.MainSkill,
            OtherSkill = character.OtherSkill,
            Profile = skills == null ? null : new DamageProfile(worn.Numbers, skills, skills.FirstOrDefault(x => x.Index == worn.Skill), planned.IsOutdated, skills.FirstOrDefault(x => x.Index == worn.Other)),
        };
        return true;
    }

    /// <summary>
    /// Gets the question that loads a character without gear, or null when that isn't possible.
    /// </summary>
    private (string Question, Dictionary<string, object?> Content)? CreatePlan(PlannedCharacter character)
    {
        if (character.IsPlayed)
        {
            if (character.Played is not { Code: { } code } played || PobCode.Decode(code) is not { } root) return null;

            return ("replan", CreateQuestion(root, played with { Level = character.Level }, SkillSets.Get(character.Stage)));
        }

        return planner.Create(character) is not { } plan ? null : ("plan", new Dictionary<string, object?>
        {
            ["xml"] = plan.Root.ToString(SaveOptions.DisableFormatting),
            ["class"] = plan.ClassName,
            ["rewards"] = plan.Rewards,
            ["shared"] = plan.Shared,
            ["wornTexts"] = character.Played?.Equipment.Values.ToList(),
        });
    }

    /// <summary>
    /// Loads the played character when that is needed, and asks something about it.
    /// </summary>
    private async Task<T?> UseAsync<T>(Func<EngineProcess, DamageProfile?, Task<T?>> action, CancellationToken cancellationToken, bool needsCharacter = true)
        where T : class
    {
        if (needsCharacter && !HasCharacter) return null;

        return await AskAsync(async engine =>
        {
            var character = tracker.Current is { Code: not null } current ? current : null;
            if (character == null)
            {
                if (needsCharacter) return null;

                if (loaded != null || planned != null)
                {
                    loaded = null;
                    planned = null;
                    await engine.AskAsync<EngineAnswer>("forget", []);
                }
            }

            var profile = character == null ? null : await LoadAsync(engine, character);
            return profile == null && needsCharacter ? null : await action(engine, profile);
        }, cancellationToken);
    }

    /// <summary>
    /// Starts the engine when that is needed, and asks it something. Only one at a time.
    /// </summary>
    private async Task<T?> AskAsync<T>(Func<EngineProcess, Task<T?>> action, CancellationToken cancellationToken)
        where T : class
    {
        if (!IsAvailable) return null;

        await gate.WaitAsync(cancellationToken);
        try
        {
            // It can end by itself, like when the memory is full. Then a new one gets one more chance.
            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    if (process is not { IsRunning: true })
                    {
                        process?.Dispose();
                        process = null;
                        loaded = null;
                        planned = null;

                        // Not on the thread that draws the page.
                        process = await Task.Run(() => EngineProcess.StartAsync(files, logger), cancellationToken);
                    }

                    lastUse = DateTime.UtcNow;
                    idle ??= new Timer(_ => _ = EndWhenIdleAsync(), null, IdleTime, TimeSpan.FromMinutes(1));
                    return await action(process);
                }
                catch (EngineException e)
                {
                    logger.LogWarning("[Engine] {Message}", e.Message);
                    return null;
                }
                catch (Exception e) when (e is IOException or TimeoutException or Win32Exception or InvalidOperationException)
                {
                    logger.LogWarning(e, "[Engine] It stopped.");
                    process?.Dispose();
                    process = null;
                }
            }

            return null;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Brings the character up to date. Most changes, like another area, don't matter here.
    /// </summary>
    private async Task<DamageProfile?> LoadAsync(EngineProcess engine, CharacterState character)
    {
        var sets = SkillSets.Get(library.Find(character.GuideId) is { Stages.Count: > 0 } guide ? StagePicker.Pick(guide, character).Stage : null);
        if (loaded is { } last && IsSame(last.Character, character) && last.Sets.Count == sets.Count && last.Sets.All(x => sets.GetValueOrDefault(x.Key) == x.Value))
        {
            if (last.Character.MainSkill == character.MainSkill || last.Profile is not { } profile || profile.Skills.Where(x => x.Name == character.MainSkill).MaxBy(x => x.Damage) is not { } skill) return last.Profile;

            var chosen = await engine.AskAsync<LoadAnswer>("choose", new Dictionary<string, object?> { ["skill"] = skill.Index });
            var changed = profile with { Numbers = chosen.Numbers, Skill = skill, Other = profile.Skills.FirstOrDefault(x => x.Index == chosen.Other) };
            loaded = (character, sets, changed);
            return changed;
        }

        if (PobCode.Decode(character.Code!) is not { } root)
        {
            // Else a planned character would be taken for the played one.
            if (planned != null) await engine.AskAsync<EngineAnswer>("forget", []);
            planned = null;
            return null;
        }

        // Remembered before, so a character it can't read isn't tried again for every item.
        loaded = (character, sets, null);
        planned = null;
        var answer = await engine.AskAsync<LoadAnswer>("load", CreateQuestion(root, character, sets));
        var skills = (answer.Skills ?? []).OrderByDescending(x => x.Damage).ToList();
        var result = new DamageProfile(answer.Numbers, skills, skills.FirstOrDefault(x => x.Index == answer.Skill), answer.IsOutdated, skills.FirstOrDefault(x => x.Index == answer.Other));
        loaded = (character, sets, result);
        logger.LogInformation("[Engine] Loaded a level {Level} character with {Skills} skills. {Skill} does {Damage:0} damage.", character.Level, skills.Count, result.Skill?.Name ?? "Nothing", result.Numbers.Damage);
        return result;
    }

    private static bool IsSame(CharacterState one, CharacterState other) =>
        one.Id == other.Id && one.Code == other.Code && one.Level == other.Level && ReferenceEquals(one.Equipment, other.Equipment) && ReferenceEquals(one.Passives, other.Passives);

    /// <summary>
    /// The code, and what changed since it was made: items the player put on, new passives and the level.
    /// </summary>
    /// <param name="root">The code.</param>
    /// <param name="character">The character as it is now.</param>
    /// <param name="sets">The weapon set of each skill, as far as the guide says it.</param>
    internal Dictionary<string, object?> CreateQuestion(XElement root, CharacterState character, IReadOnlyDictionary<string, int> sets)
    {
        var imported = parser.ParseCharacter(root);
        return new Dictionary<string, object?>
        {
            ["xml"] = root.ToString(SaveOptions.DisableFormatting),
            ["level"] = character.Level,
            ["skill"] = character.MainSkill,
            ["sets"] = sets,
            ["items"] = character.Equipment
                .Where(x => imported.Equipment.GetValueOrDefault(x.Key) != x.Value)
                .ToDictionary(x => PlaceNames.Get(x.Key), x => x.Value),
            ["wornTexts"] = character.Equipment.Values.ToList(),
            ["unchanged"] = character.Equipment
                .Where(x => imported.Equipment.GetValueOrDefault(x.Key) == x.Value)
                .ToDictionary(x => PlaceNames.Get(x.Key), x => x.Value),
            ["passives"] = character.Passives
                .Where(x => !imported.Passives.ContainsKey(x.Key))
                .Select(x => new { id = x.Key, set = x.Value })
                .ToList(),
        };
    }

    private async Task EndWhenIdleAsync()
    {
        if (process == null || DateTime.UtcNow - lastUse < IdleTime || !await gate.WaitAsync(0)) return;

        try
        {
            logger.LogDebug("[Engine] Ended, nobody asked for a while.");
            process?.Dispose();
            process = null;
            loaded = null;
            planned = null;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        idle?.Dispose();
        process?.Dispose();
        gate.Dispose();
    }
}
