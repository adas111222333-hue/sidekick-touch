using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Data;

namespace Sidekick.Builds.Characters;

/// <summary>
/// The known characters, and how a line of the log changes them. It only holds state and does no file work, so it is easy to test.
/// Not safe for threads, the tracker locks around it.
/// </summary>
/// <remarks>
/// The log says which character it is only at a level up. Between two logins it is always the same one, so what happens after a login is first added to
/// the last known character, and moved when the next level up shows another name.
/// </remarks>
internal sealed partial class CharacterBook(IBuildGameData gameData, ICampaignData campaign)
{
    /// <summary>
    /// Name of the character that stands in as long as the log didn't show the real one. Names in the game have no spaces, so it can't be a real one.
    /// </summary>
    public const string PlaceholderName = "My character";

    /// <summary>Old characters are dropped above this number, a log can hold years.</summary>
    private const int MaxCharacters = 30;

    private readonly Dictionary<string, CharacterState> characters = new(StringComparer.Ordinal);

    private readonly HashSet<string> otherPlayers = new(StringComparer.Ordinal);

    /// <summary>What happened since the last login, to move it when it belongs to another character.</summary>
    private readonly List<LogEvent> sessionEvents = [];

    private CharacterState? stateAtLogin;

    private bool isConfirmed;

    private (string Name, int Count) stranger;

    /// <summary>Id of the character that is played.</summary>
    public string? CurrentId { get; private set; }

    /// <summary>The character that is played.</summary>
    public CharacterState? Current => CurrentId == null ? null : characters.GetValueOrDefault(CurrentId);

    /// <summary>All characters, the last seen first.</summary>
    public IReadOnlyList<CharacterState> All => characters.Values.OrderByDescending(x => x.Id == CurrentId).ThenByDescending(x => x.LastSeen).ToList();

    /// <summary>Fills the book with saved characters.</summary>
    /// <param name="saved">The characters.</param>
    /// <param name="currentId">The one that was played last.</param>
    public void Load(IEnumerable<CharacterState?> saved, string? currentId)
    {
        characters.Clear();
        foreach (var character in saved.Where(x => x is { Id.Length: > 0 })) characters[character!.Id] = character;
        CurrentId = currentId != null && characters.ContainsKey(currentId) ? currentId : null;
        stateAtLogin = Current;
        isConfirmed = CurrentId != null;
    }

    /// <summary>Finds a character.</summary>
    /// <param name="id">The id.</param>
    public CharacterState? Find(string id) => characters.GetValueOrDefault(id);

    /// <summary>Adds or replaces a character.</summary>
    /// <param name="character">The character.</param>
    public void Set(CharacterState character) => characters[character.Id] = character;

    /// <summary>Removes a character.</summary>
    /// <param name="id">The id.</param>
    public bool Remove(string id)
    {
        if (CurrentId == id) CurrentId = null;
        return characters.Remove(id);
    }

    /// <summary>Makes a character the played one because the player said so.</summary>
    /// <param name="id">The id.</param>
    public bool Select(string id)
    {
        if (!characters.ContainsKey(id)) return false;

        CurrentId = id;
        stateAtLogin = Current;
        sessionEvents.Clear();
        isConfirmed = true;
        stranger = default;
        return true;
    }

    /// <summary>The id for a character name.</summary>
    /// <param name="name">The name.</param>
    public static string GetId(string name) => name.Trim().ToLowerInvariant();

    /// <summary>Changes the characters as a line of the log says.</summary>
    /// <param name="line">The line.</param>
    /// <returns>What changed for the character that is played now.</returns>
    public CharacterChange Apply(LogEvent line)
    {
        switch (line.Kind)
        {
            case LogEventKind.Login:
                stateAtLogin = Current;
                sessionEvents.Clear();
                isConfirmed = false;
                stranger = default;
                return CharacterChange.None;

            case LogEventKind.OtherPlayer:
                otherPlayers.Add(line.Text);
                return CharacterChange.None;

            case LogEventKind.LevelUp:
                return ApplyLevelUp(line);

            case LogEventKind.Death:
                if (Current is not { } dead || !string.Equals(dead.Name, line.Text, StringComparison.OrdinalIgnoreCase) || line.Time < dead.LastSeen) return CharacterChange.None;

                Set(dead with
                {
                    Deaths = dead.Deaths + 1,
                    LastSeen = line.Time,
                });
                return CharacterChange.Death;

            default:
                sessionEvents.Add(line);
                if (sessionEvents.Count > 5000) sessionEvents.RemoveRange(0, 1000);
                if (Current is not { } current) return CharacterChange.None;

                var (changed, change) = Apply(current, line);
                Set(changed);
                return change;
        }
    }

    private CharacterChange ApplyLevelUp(LogEvent line)
    {
        var name = line.Text;
        var id = GetId(name);
        if (Current is { } current && current.Id == id)
        {
            isConfirmed = true;
            stranger = default;
            Set(WithLevel(current, line));
            return CharacterChange.Level;
        }

        if (!IsOwnCharacter(name, id)) return CharacterChange.None;

        // Another character is played since the last login. Give the one before back what the log said about it at the login, and move the rest here.
        if (Current is { } previous && stateAtLogin is { } old && old.Id == previous.Id)
        {
            Set(previous with
            {
                AreaId = old.AreaId,
                AreaName = old.AreaName,
                AreaLevel = old.AreaLevel,
                HighestAct = old.HighestAct,
                ReachedEndgame = old.ReachedEndgame,
                Passives = old.Passives,
                PassivesAreComplete = old.PassivesAreComplete,
                Rewards = old.Rewards.Concat(previous.Rewards.Where(x => !x.Value.FromLog && !old.Rewards.ContainsKey(x.Key))).ToDictionary(x => x.Key, x => x.Value),
                LastSeen = old.LastSeen,
            });
        }

        var next = Find(id) ?? new CharacterState
        {
            Id = id,
            Name = name,
            // A new character starts at level 1 without passives, so from level 2 on the log has all of them.
            PassivesAreComplete = line.Level == 2,
        };
        foreach (var earlier in sessionEvents) (next, _) = Apply(next, earlier);

        next = WithLevel(next, line);
        next = TakePlaceholder(next);
        Set(next);
        CurrentId = id;
        stateAtLogin = next;
        isConfirmed = true;
        stranger = default;
        DropOldCharacters();
        return CharacterChange.Selected | CharacterChange.Level;
    }

    /// <summary>Gives a new character the guide and everything else the player set before the app knew any character.</summary>
    /// <param name="character">The real character.</param>
    public CharacterState TakePlaceholder(CharacterState character)
    {
        if (character.Id == GetId(PlaceholderName) || character.GuideId != null || characters.GetValueOrDefault(GetId(PlaceholderName)) is not { } placeholder) return character;

        characters.Remove(placeholder.Id);
        return TakeOver(character, placeholder);
    }

    /// <summary>What the player set before the log showed the real character belongs to that one.</summary>
    private static CharacterState TakeOver(CharacterState character, CharacterState placeholder)
    {
        // The placeholder got the same passives from the log, but the player can have ticked more.
        var passives = placeholder.Passives.Concat(character.Passives).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value);
        return character with
        {
            GuideId = placeholder.GuideId,
            PinnedStageId = placeholder.PinnedStageId,
            DoneSteps = placeholder.DoneSteps.Concat(character.DoneSteps).ToHashSet(),
            Rewards = placeholder.Rewards.Concat(character.Rewards).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value),
            Equipment = placeholder.Equipment.Concat(character.Equipment).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value),
            Gems = placeholder.Gems.Concat(character.Gems).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.First().Value),
            Passives = passives,
            Attributes = character.Attributes ?? placeholder.Attributes,
            Spirit = character.Spirit ?? placeholder.Spirit,
            TrialsDone = character.TrialsDone ?? placeholder.TrialsDone,
        };
    }

    /// <summary>
    /// The log also has the level ups of other players in the party. Between two logins only one character can be the player's own.
    /// </summary>
    private bool IsOwnCharacter(string name, string id)
    {
        if (Current == null || (!isConfirmed || Current.Name == PlaceholderName) && !otherPlayers.Contains(name)) return true;

        // In case a login was missed: the player's own character levels up alone, a friend does so along with it.
        stranger = stranger.Name == name ? (name, stranger.Count + 1) : (name, 1);
        return stranger.Count >= (characters.ContainsKey(id) ? 1 : 3) && !otherPlayers.Contains(name);
    }

    private CharacterState WithLevel(CharacterState character, LogEvent line)
    {
        // An old part of the log that is read again must not take levels away.
        if (line.Time < character.LastSeen && line.Level < character.Level) return character;

        var ascendancy = gameData.FindAscendancy(line.ClassName);
        var className = ascendancy?.ClassName ?? gameData.FindClass(line.ClassName)?.Name ?? character.ClassName ?? line.ClassName;
        return character with
        {
            Level = line.Level,
            ClassName = className,
            Ascendancy = ascendancy?.Name ?? character.Ascendancy,
            LastSeen = line.Time,
        };
    }

    private (CharacterState Character, CharacterChange Change) Apply(CharacterState character, LogEvent line)
    {
        character = character with
        {
            LastSeen = line.Time > character.LastSeen ? line.Time : character.LastSeen,
        };

        switch (line.Kind)
        {
            case LogEventKind.Area:
                var area = campaign.FindArea(line.Id);
                var isEndgame = IsEndgame(line.Id!);
                return (character with
                {
                    AreaId = line.Id,
                    AreaName = area?.Name,
                    AreaLevel = line.Level,
                    HighestAct = area is { IsTown: false } || line.Id!.EndsWith("_town", StringComparison.OrdinalIgnoreCase) ? Math.Max(character.HighestAct, area?.Act ?? 0) : character.HighestAct,
                    ReachedEndgame = character.ReachedEndgame || isEndgame,
                }, CharacterChange.Area);

            case LogEventKind.AreaName:
                // The name in the player's language, for the area made just before. Towns that are entered again are only seen here.
                if (character.AreaName == line.Text) return (character, CharacterChange.None);

                var known = campaign.FindAreaByName(line.Text);
                return (character with
                {
                    AreaName = line.Text,
                    AreaId = known is { IsTown: true } ? known.Id : character.AreaId,
                    AreaLevel = known is { IsTown: true } ? known.Level : character.AreaLevel,
                }, CharacterChange.Area);

            case LogEventKind.PassiveTaken:
                return ApplyPassive(character, line.Id!, true);

            case LogEventKind.PassiveRefunded:
                return ApplyPassive(character, line.Id!, false);

            case LogEventKind.Message:
                return FindReward(character, line.Text) is { } reward ? (WithReward(character, reward), CharacterChange.Rewards) : (character, CharacterChange.None);

            default:
                return (character, CharacterChange.None);
        }
    }

    private (CharacterState Character, CharacterChange Change) ApplyPassive(CharacterState character, string id, bool isTaken)
    {
        if (gameData.FindPassive(id) is not { } node)
        {
            return isTaken && campaign.Rewards.FirstOrDefault(x => x.PassiveId == id) is { } reward ? (WithReward(character, reward), CharacterChange.Rewards) : (character, CharacterChange.None);
        }

        var passives = new Dictionary<int, int>(character.Passives);
        var isComplete = character.PassivesAreComplete;
        if (isTaken)
        {
            passives.TryAdd(node.Id, 0);
        }
        else if (!passives.Remove(node.Id))
        {
            // It gave back something the app never saw, so more is missing.
            isComplete = false;
        }

        return (character with
        {
            Passives = passives,
            PassivesAreComplete = isComplete,
        }, CharacterChange.Passives);
    }

    /// <summary>
    /// Finds the campaign reward for a message such as "You have received 2 Weapon Set Passive Skill Points", in the area where the character is.
    /// The exact words of the game are not known for every reward, so number and kind have to fit.
    /// </summary>
    private CampaignReward? FindReward(CharacterState character, string message)
    {
        if (character.AreaId == null) return null;

        var number = NumberExpression().Match(message);
        if (!number.Success || !int.TryParse(number.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount)) return null;

        return campaign.Rewards.FirstOrDefault(x => x.Options.Count == 0 && !character.Rewards.ContainsKey(x.Id) && x.AreaIds.Contains(character.AreaId, StringComparer.OrdinalIgnoreCase) && Fits(x.Values));

        bool Fits(RewardValues values) =>
            values.WeaponSetPoints == amount && Has("Passive Skill Point")
            || values.Spirit == amount && Has("Spirit")
            || values.Life == amount && Has("maximum Life")
            || values.ColdResistance == amount && Has("Cold Resistance")
            || values.FireResistance == amount && Has("Fire Resistance")
            || values.LightningResistance == amount && Has("Lightning Resistance");

        bool Has(string text) => message.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private static CharacterState WithReward(CharacterState character, CampaignReward reward)
    {
        if (character.Rewards.ContainsKey(reward.Id)) return character;

        return character with
        {
            Rewards = new Dictionary<string, RewardProgress>(character.Rewards)
            {
                [reward.Id] = new(FromLog: true),
            },
        };
    }

    private static bool IsEndgame(string areaId) => areaId.StartsWith("Map", StringComparison.OrdinalIgnoreCase) && !areaId.StartsWith("MapHideout", StringComparison.OrdinalIgnoreCase)
                                                    || areaId.Equals("G_Endgame_Town", StringComparison.OrdinalIgnoreCase)
                                                    || areaId.Contains("LogBook", StringComparison.OrdinalIgnoreCase);

    private void DropOldCharacters()
    {
        foreach (var old in characters.Values.Where(x => string.IsNullOrEmpty(x.GuideId) && x.Id != CurrentId).OrderByDescending(x => x.LastSeen).Skip(MaxCharacters).ToList()) characters.Remove(old.Id);
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberExpression();
}
