using System.ComponentModel;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Import;

namespace Sidekick.Builds.Engine;

/// <summary>
/// Keeps the engine running while there are questions, with the character that is played now.
/// </summary>
/// <param name="files">Where the engine is.</param>
/// <param name="tracker">Knows the character.</param>
/// <param name="parser">Reads what the character had when its code was made.</param>
/// <param name="logger">The logger.</param>
internal sealed class DamageEngine(EngineFiles files, ICharacterTracker tracker, PobParser parser, ILogger<DamageEngine> logger) : IDamageEngine, IDisposable
{
    /// <summary>
    /// The engine needs as much memory as a web page. The game can have it back after this time without questions.
    /// </summary>
    private static readonly TimeSpan IdleTime = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim gate = new(1, 1);

    private EngineProcess? process;

    private Timer? idle;

    private DateTime lastUse;

    /// <summary>
    /// What the engine has loaded, and what came out of it. Null profile for a character it can't work with.
    /// </summary>
    private (CharacterState Character, DamageProfile? Profile)? loaded;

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
    public Task<CraftOptions?> GetCraftAsync(string itemText, CancellationToken cancellationToken = default) => UseAsync(async (engine, _) =>
    {
        var answer = await engine.AskAsync<CraftAnswer>("craft", new Dictionary<string, object?> { ["text"] = itemText });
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
    }, cancellationToken, needsCharacter: false)!;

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

    /// <summary>
    /// Starts the engine and loads the character when that is needed, and asks it something.
    /// </summary>
    private async Task<T?> UseAsync<T>(Func<EngineProcess, DamageProfile?, Task<T?>> action, CancellationToken cancellationToken, bool needsCharacter = true)
        where T : class
    {
        if (!IsAvailable || (needsCharacter && !HasCharacter)) return null;

        await gate.WaitAsync(cancellationToken);
        try
        {
            // It can end by itself, like when the memory is full. Then a new one gets one more chance.
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var character = tracker.Current is { Code: not null } current ? current : null;
                if (needsCharacter && character == null) return null;

                try
                {
                    if (process is not { IsRunning: true })
                    {
                        process?.Dispose();
                        process = null;
                        loaded = null;

                        // Not on the thread that draws the page.
                        process = await Task.Run(() => EngineProcess.StartAsync(files, logger), cancellationToken);
                    }

                    lastUse = DateTime.UtcNow;
                    idle ??= new Timer(_ => _ = EndWhenIdleAsync(), null, IdleTime, TimeSpan.FromMinutes(1));
                    if (character == null && loaded != null)
                    {
                        loaded = null;
                        await process.AskAsync<EngineAnswer>("forget", []);
                    }

                    var profile = character == null ? null : await LoadAsync(process, character);
                    return profile == null && needsCharacter ? null : await action(process, profile);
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
        if (loaded is { } last && IsSame(last.Character, character))
        {
            if (last.Character.MainSkill == character.MainSkill || last.Profile is not { } profile || profile.Skills.FirstOrDefault(x => x.Name == character.MainSkill) is not { } skill) return last.Profile;

            var chosen = await engine.AskAsync<LoadAnswer>("choose", new Dictionary<string, object?> { ["skill"] = skill.Index });
            var changed = profile with { Numbers = chosen.Numbers, Skill = skill };
            loaded = (character, changed);
            return changed;
        }

        if (PobCode.Decode(character.Code!) is not { } root) return null;

        // Remembered before, so a character it can't read isn't tried again for every item.
        loaded = (character, null);
        var answer = await engine.AskAsync<LoadAnswer>("load", CreateQuestion(root, character));
        var skills = (answer.Skills ?? []).OrderByDescending(x => x.Damage).ToList();
        var result = new DamageProfile(answer.Numbers, skills, skills.FirstOrDefault(x => x.Index == answer.Skill), answer.IsOutdated);
        loaded = (character, result);
        logger.LogInformation("[Engine] Loaded a level {Level} character with {Skills} skills. {Skill} does {Damage:0} damage.", character.Level, skills.Count, result.Skill?.Name ?? "Nothing", result.Numbers.Damage);
        return result;
    }

    private static bool IsSame(CharacterState one, CharacterState other) =>
        one.Id == other.Id && one.Code == other.Code && one.Level == other.Level && ReferenceEquals(one.Equipment, other.Equipment) && ReferenceEquals(one.Passives, other.Passives);

    /// <summary>
    /// The code, and what changed since it was made: items the player put on, new passives and the level.
    /// </summary>
    internal Dictionary<string, object?> CreateQuestion(XElement root, CharacterState character)
    {
        var imported = parser.ParseCharacter(root);
        return new Dictionary<string, object?>
        {
            ["xml"] = root.ToString(SaveOptions.DisableFormatting),
            ["level"] = character.Level,
            ["skill"] = character.MainSkill,
            ["items"] = character.Equipment
                .Where(x => imported.Equipment.GetValueOrDefault(x.Key) != x.Value)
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
