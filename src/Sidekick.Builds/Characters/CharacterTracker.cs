using Microsoft.Extensions.Logging;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Data;
using Sidekick.Builds.Games;
using Sidekick.Builds.Models;
using Sidekick.Builds.Storage;

namespace Sidekick.Builds.Characters;

/// <summary>
/// Follows the log in the background and keeps the characters on disk.
/// </summary>
internal sealed class CharacterTracker(
    BuildsOptions options,
    GameFolders folders,
    IBuildGameData gameData,
    ICampaignData campaign,
    ILogger<CharacterTracker> logger) : ICharacterTracker, IDisposable
{
    /// <summary>How long to wait before looking for a log again when there is none. Looking goes through many folders.</summary>
    private static readonly TimeSpan SearchInterval = TimeSpan.FromSeconds(20);

    /// <summary>How long a log has to be quiet before another one is looked for, e.g. after the player changed from Steam to the standalone client.</summary>
    private static readonly TimeSpan QuietTime = TimeSpan.FromMinutes(3);

    private readonly Lock sync = new();

    private readonly SemaphoreSlim saveGate = new(1, 1);

    private readonly CharacterBook book = new(gameData, campaign);

    private CharacterFile file = new();

    private LogReader? reader;

    private CancellationTokenSource? cancellation;

    private Task? loop;

    private bool isLoaded;

    private TrackerStatus status = new(false, null, false, null);

    /// <inheritdoc/>
    public event EventHandler<CharacterChangedEventArgs>? Changed;

    /// <inheritdoc/>
    public event EventHandler? StatusChanged;

    /// <inheritdoc/>
    public TrackerStatus Status
    {
        get
        {
            lock (sync) return status;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<CharacterState> Characters
    {
        get
        {
            lock (sync) return book.All;
        }
    }

    /// <inheritdoc/>
    public CharacterState? Current
    {
        get
        {
            lock (sync) return book.Current;
        }
    }

    private string FilePath => Path.Combine(options.DataFolder, "characters.json");

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await LoadAsync();
        lock (sync)
        {
            if (loop != null) return;

            cancellation = new CancellationTokenSource();
            var token = cancellation.Token;
            loop = Task.Factory.StartNew(() => FollowAsync(token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();
        }
    }

    /// <inheritdoc/>
    public async Task StopAsync()
    {
        Task? running;
        lock (sync)
        {
            running = loop;
            loop = null;
            cancellation?.Cancel();
        }

        if (running != null)
        {
            try
            {
                await running;
            }
            catch (OperationCanceledException)
            {
                // That is how it stops.
            }
        }

        SetStatus(Status with
        {
            IsRunning = false,
        });
        await SaveAsync();
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> FindLogFiles() => folders.FindLogFiles();

    /// <inheritdoc/>
    public async Task<bool> SetLogPathAsync(string? path)
    {
        await LoadAsync();
        string? log = null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            log = GameFolders.FindLogIn(path);
            if (log == null) return false;
        }

        lock (sync)
        {
            file = file with
            {
                ManualLogPath = log,
            };
            reader = null;
        }

        await SaveAsync();
        return true;
    }

    /// <inheritdoc/>
    public async Task SelectAsync(string characterId)
    {
        await LoadAsync();
        CharacterState? character;
        lock (sync)
        {
            if (book.CurrentId == characterId || !book.Select(characterId)) return;

            character = book.Current;
        }

        await SaveAndRaiseAsync(character, CharacterChange.Selected);
    }

    /// <inheritdoc/>
    public async Task<CharacterState> AddAsync(string name, string? className, int level)
    {
        await LoadAsync();
        name = string.IsNullOrWhiteSpace(name) ? "My character" : name.Trim();
        CharacterState character;
        lock (sync)
        {
            var id = CharacterBook.GetId(name);
            var ascendancy = gameData.FindAscendancy(className);
            character = (book.Find(id) ?? new CharacterState
            {
                Id = id,
                Name = name,
            }) with
            {
                ClassName = ascendancy?.ClassName ?? gameData.FindClass(className)?.Name,
                Ascendancy = ascendancy?.Name,
                Level = Math.Clamp(level, 1, 100),
                LastSeen = DateTimeOffset.Now,
            };
            book.Set(character);
            book.Select(id);
        }

        await SaveAndRaiseAsync(character, CharacterChange.Selected | CharacterChange.Level);
        return character;
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(string characterId)
    {
        await LoadAsync();
        CharacterState? removed;
        lock (sync)
        {
            removed = book.Find(characterId);
            if (!book.Remove(characterId)) return;
        }

        await SaveAndRaiseAsync(removed, CharacterChange.Selected);
    }

    /// <inheritdoc/>
    public Task<CharacterState?> UpdateAsync(string characterId, Func<CharacterState, CharacterState> update) => UpdateAsync(characterId, CharacterChange.Other, update);

    /// <inheritdoc/>
    public Task SetLevelAsync(string characterId, int level) => UpdateAsync(characterId, CharacterChange.Level, x => x with
    {
        Level = Math.Clamp(level, 1, 100),
    });

    /// <inheritdoc/>
    public Task SetRewardAsync(string characterId, string rewardId, bool isDone, int? optionIndex = null) => UpdateAsync(characterId, CharacterChange.Rewards, character =>
    {
        var rewards = new Dictionary<string, RewardProgress>(character.Rewards);
        rewards.TryGetValue(rewardId, out var before);
        if (isDone)
        {
            rewards[rewardId] = new RewardProgress(optionIndex ?? before?.OptionIndex);
        }
        else
        {
            rewards.Remove(rewardId);
        }

        // A total the player typed in or imported has to follow, or it would be wrong after the next reward.
        var reward = campaign.FindReward(rewardId);
        var gained = reward?.GetValues(optionIndex ?? before?.OptionIndex) ?? new RewardValues();
        var sign = (isDone ? 1 : 0) - (before != null ? 1 : 0);
        var steps = new HashSet<string>(character.DoneSteps);
        if (isDone) steps.Remove(StepIds.Skipped(rewardId));
        else steps.Add(StepIds.Skipped(rewardId));
        return character with
        {
            DoneSteps = steps,
            Rewards = rewards,
            Spirit = character.Spirit + sign * gained.Spirit,
            Attributes = character.Attributes?.Add(new AttributeValues(sign * gained.Strength, sign * gained.Dexterity, sign * gained.Intelligence)),
        };
    });

    /// <inheritdoc/>
    public Task SetPassiveAsync(string characterId, int nodeId, bool isTaken, int weaponSet = 0) => UpdateAsync(characterId, CharacterChange.Passives, character =>
    {
        var passives = new Dictionary<int, int>(character.Passives);
        if (isTaken)
        {
            passives[nodeId] = weaponSet;
        }
        else
        {
            passives.Remove(nodeId);
        }

        return character with
        {
            Passives = passives,
        };
    });

    /// <inheritdoc/>
    public Task SetEquipmentAsync(string characterId, GearSlot slot, string? itemText) => UpdateAsync(characterId, CharacterChange.Other, character =>
    {
        var equipment = new Dictionary<GearSlot, string>(character.Equipment);
        if (string.IsNullOrWhiteSpace(itemText))
        {
            equipment.Remove(slot);
        }
        else
        {
            equipment[slot] = itemText.Trim();
        }

        return character with
        {
            Equipment = equipment,
        };
    });

    /// <inheritdoc/>
    public async Task<CharacterState> ApplySnapshotAsync(string? characterId, CharacterSnapshot snapshot)
    {
        await LoadAsync();
        CharacterState character;
        lock (sync)
        {
            var target = characterId != null ? book.Find(characterId) : null;
            if (target == null && snapshot.Name != null) target = book.Find(CharacterBook.GetId(snapshot.Name));

            // Path of Building codes have no name. The character that is played is meant, unless it is another class.
            if (target == null && snapshot.Name == null && book.Current is { } current && (current.ClassName == null || snapshot.ClassName == null || current.ClassName == snapshot.ClassName)) target = current;

            var name = snapshot.Name ?? $"My {snapshot.Ascendancy ?? snapshot.ClassName ?? "character"}";
            target ??= book.TakePlaceholder(new CharacterState
            {
                Id = CharacterBook.GetId(name),
                Name = name,
            });

            // A site shows how the character was some levels ago. The log has every passive since then, and also the ones that were given back.
            var isBehind = snapshot.Name != null && snapshot.Level < target.Level && target is { PassivesAreComplete: true, Passives.Count: > 0 };

            character = target with
            {
                ClassName = snapshot.ClassName ?? target.ClassName,
                Ascendancy = snapshot.Ascendancy ?? target.Ascendancy,

                // A site can be behind the game, and characters never lose a level. Codes have no name, so they can be another character.
                Level = Math.Clamp(snapshot.Name != null ? Math.Max(target.Level, snapshot.Level) : snapshot.Level, 1, 100),
                ProfileUrl = snapshot.Url ?? target.ProfileUrl,
                Equipment = snapshot.Equipment.Count > 0 ? snapshot.Equipment : target.Equipment,
                Passives = snapshot.Passives.Count > 0 && !isBehind ? snapshot.Passives : target.Passives,
                PassivesAreComplete = snapshot.Passives.Count > 0 || target.PassivesAreComplete,

                // Not every site knows the levels. Then what was known before is better than nothing.
                Gems = snapshot.Gems.Count > 0 ? snapshot.Gems.Where(x => x.GemId != null).GroupBy(x => x.GemId!).ToDictionary(x => x.Key, x => x.Max(gem => gem.Level) is > 0 and var level ? level : target.Gems.GetValueOrDefault(x.Key)) : target.Gems,
                Attributes = snapshot.Attributes ?? target.Attributes,
                Spirit = snapshot.Spirit ?? target.Spirit,
                Rewards = target.Rewards.Where(x => !snapshot.Rewards.ContainsKey(x.Key)).Concat(snapshot.Rewards.Select(x => KeyValuePair.Create(x.Key, new RewardProgress(x.Value)))).ToDictionary(x => x.Key, x => x.Value),
                HighestAct = GetHighestAct(target, snapshot),
                Code = snapshot.Code ?? (snapshot.ClassName == null || snapshot.ClassName == target.ClassName ? target.Code : null),
                ImportedAt = DateTimeOffset.Now,
                LastSeen = DateTimeOffset.Now,
            };
            book.Set(character);
            book.Select(character.Id);
        }

        await SaveAndRaiseAsync(character, CharacterChange.Selected | CharacterChange.Level | CharacterChange.Passives | CharacterChange.Other);
        return character;
    }

    /// <summary>
    /// A reward shows that the character was in its act. As long as the log didn't say which act it is, the level is the better guess when it is further.
    /// </summary>
    private int GetHighestAct(CharacterState target, CharacterSnapshot snapshot)
    {
        var seen = snapshot.Rewards.Keys.Select(x => campaign.FindReward(x)?.Act ?? 0).Append(0).Max();
        var guessed = campaign.Acts.LastOrDefault(x => x.MinLevel <= snapshot.Level)?.Number ?? 0;
        return target.HighestAct > 0 || seen > guessed ? Math.Max(target.HighestAct, seen) : 0;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        cancellation?.Cancel();
        cancellation?.Dispose();
        saveGate.Dispose();
    }

    private async Task<CharacterState?> UpdateAsync(string characterId, CharacterChange change, Func<CharacterState, CharacterState> update)
    {
        await LoadAsync();
        CharacterState updated;
        lock (sync)
        {
            if (book.Find(characterId) is not { } character) return null;

            updated = update(character) with
            {
                Id = character.Id,
            };
            book.Set(updated);
        }

        await SaveAndRaiseAsync(updated, change);
        return updated;
    }

    private async Task LoadAsync()
    {
        if (isLoaded) return;

        await saveGate.WaitAsync();
        try
        {
            if (isLoaded) return;

            var saved = await JsonFile.ReadAsync<CharacterFile>(FilePath) ?? new CharacterFile();
            lock (sync)
            {
                file = saved;
                book.Load(saved.Characters ?? [], saved.CurrentId);
                status = new TrackerStatus(false, saved.ManualLogPath ?? saved.LogPath, saved.ManualLogPath != null, null);
                isLoaded = true;
            }
        }
        finally
        {
            saveGate.Release();
        }
    }

    private async Task SaveAsync()
    {
        await saveGate.WaitAsync();
        try
        {
            CharacterFile content;
            lock (sync)
            {
                content = file = file with
                {
                    Characters = book.All,
                    CurrentId = book.CurrentId,
                    LogPath = reader?.Path ?? file.LogPath,
                    LogPosition = reader?.Position ?? file.LogPosition,
                    LogAnchor = reader?.Anchor ?? file.LogAnchor,
                };
            }

            await JsonFile.WriteAsync(FilePath, content);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next change saves again. What was ticked stays in memory.
            logger.LogWarning(e, "[Builds] The characters could not be saved.");
        }
        finally
        {
            saveGate.Release();
        }
    }

    private async Task SaveAndRaiseAsync(CharacterState? character, CharacterChange change)
    {
        await SaveAsync();
        if (character != null) Changed?.Invoke(this, new CharacterChangedEventArgs(character, change));
    }

    private async Task FollowAsync(CancellationToken cancellationToken)
    {
        var lastNews = DateTime.UtcNow;
        while (!cancellationToken.IsCancellationRequested)
        {
            var wait = options.LogInterval;
            try
            {
                if (GetReader() is not { } current)
                {
                    wait = options.LogInterval > SearchInterval ? options.LogInterval : SearchInterval;
                    if (FindLog() is { } path)
                    {
                        OpenLog(path);
                        lastNews = DateTime.UtcNow;
                        wait = TimeSpan.Zero;
                    }
                    else
                    {
                        SetStatus(new TrackerStatus(false, null, false, "The game's log was not found. Start Path of Exile 2 once, or choose its folder."));
                    }
                }
                else if (await ReadAsync(current, cancellationToken))
                {
                    lastNews = DateTime.UtcNow;
                }
                else if (DateTime.UtcNow - lastNews > QuietTime)
                {
                    lastNews = DateTime.UtcNow;
                    if (FindLog() is { } newer && newer != current.Path) OpenLog(newer);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(e, "[Builds] The game's log could not be read.");
                SetStatus(Status with
                {
                    IsRunning = false,
                    Message = "The game's log can't be read right now.",
                });
                lock (sync) reader = null;
                wait = SearchInterval;
            }

            if (wait > TimeSpan.Zero) await Task.Delay(wait, cancellationToken);
        }
    }

    private LogReader? GetReader()
    {
        lock (sync) return reader;
    }

    private string? FindLog()
    {
        string? manual;
        lock (sync) manual = file.ManualLogPath;

        return manual != null ? GameFolders.FindLogIn(manual) : folders.FindLogFiles().FirstOrDefault();
    }

    private void OpenLog(string path)
    {
        var next = new LogReader(path);
        string? lastPath;
        long position;
        string? anchor;
        lock (sync) (lastPath, position, anchor) = (file.LogPath, file.LogPosition, file.LogAnchor);

        // Pages wait for the lock, so it isn't held while a slow disk is read.
        if (lastPath == path) next.TryResume(position, anchor);
        lock (sync) reader = next;

        SetStatus(new TrackerStatus(true, path, file.ManualLogPath != null, null));
        logger.LogInformation("[Builds] Following {Path} from {Position}.", path, next.Position);
    }

    private async Task<bool> ReadAsync(LogReader current, CancellationToken cancellationToken)
    {
        // Lines are gathered first, so the lock is never held while the disk is slow.
        var change = CharacterChange.None;
        var before = Current?.Id;
        var batch = new List<LogEvent>();
        var hasNews = current.Read(line =>
        {
            if (LogLineParser.Parse(line) is not { } parsed) return;

            batch.Add(parsed);
            if (batch.Count >= 1000) Flush();
        }, cancellationToken);
        Flush();
        if (!hasNews) return false;

        if (change == CharacterChange.None)
        {
            // Nothing to show, but the position is worth keeping now and then. It is saved with the next change or at the end.
            return true;
        }

        var character = Current;
        if (character?.Id != before) change |= CharacterChange.Selected;
        await SaveAndRaiseAsync(character, change);
        return true;

        void Flush()
        {
            lock (sync)
            {
                foreach (var item in batch) change |= book.Apply(item);
            }

            batch.Clear();
        }
    }

    private void SetStatus(TrackerStatus value)
    {
        lock (sync)
        {
            if (status == value) return;

            status = value;
        }

        StatusChanged?.Invoke(this, EventArgs.Empty);
    }
}
