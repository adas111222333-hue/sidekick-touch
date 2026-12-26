using Sidekick.Builds.Models;

namespace Sidekick.Builds.Characters;

/// <summary>
/// Follows the character by reading the game's own log file (Client.txt), and keeps what the player ticks. Nothing is read from the game itself.
/// All members are safe to use from any thread. Events come from a background thread, so a UI has to switch to its own thread first
/// (e.g. <c>InvokeAsync(StateHasChanged)</c> in Blazor).
/// </summary>
public interface ICharacterTracker
{
    /// <summary>Raised after a character changed. Reading the end of the log at the start raises it only once.</summary>
    event EventHandler<CharacterChangedEventArgs>? Changed;

    /// <summary>Raised when <see cref="Status"/> changed.</summary>
    event EventHandler? StatusChanged;

    /// <summary>How following the log is going.</summary>
    TrackerStatus Status { get; }

    /// <summary>All known characters, the last played first.</summary>
    IReadOnlyList<CharacterState> Characters { get; }

    /// <summary>The character that is played now, or null when none is known yet.</summary>
    CharacterState? Current { get; }

    /// <summary>
    /// Loads the saved characters and starts to follow the log. Call it once at the start, more calls do nothing. When no log is found it keeps looking,
    /// so it also works when the game is installed or started later.
    /// </summary>
    /// <param name="cancellationToken">Cancels the start, not the following.</param>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>Stops to follow the log.</summary>
    Task StopAsync();

    /// <summary>All log files of the game found on this computer (Steam, Flatpak Steam, SD cards, the standalone client), the last written first.</summary>
    IReadOnlyList<string> FindLogFiles();

    /// <summary>Uses this log file from now on.</summary>
    /// <param name="path">The file, the "logs" folder or the game's folder. Null to find it automatically again.</param>
    /// <returns>False when there is no log at that path.</returns>
    Task<bool> SetLogPathAsync(string? path);

    /// <summary>Shows another character. Following the log switches back when the game shows that another one is played.</summary>
    /// <param name="characterId">The character id.</param>
    Task SelectAsync(string characterId);

    /// <summary>Adds a character by hand, e.g. when there is no log, and selects it.</summary>
    /// <param name="name">The name.</param>
    /// <param name="className">The class or ascendancy, or null.</param>
    /// <param name="level">The level.</param>
    Task<CharacterState> AddAsync(string name, string? className, int level);

    /// <summary>Forgets a character and everything that was ticked for it.</summary>
    /// <param name="characterId">The character id.</param>
    Task RemoveAsync(string characterId);

    /// <summary>Changes anything of a character. The other methods below are shortcuts for it.</summary>
    /// <param name="characterId">The character id.</param>
    /// <param name="update">Gets the current state and returns the new one, with <c>with { ... }</c>.</param>
    /// <returns>The new state, or null when there is no such character.</returns>
    Task<CharacterState?> UpdateAsync(string characterId, Func<CharacterState, CharacterState> update);

    /// <summary>Sets the level by hand.</summary>
    /// <param name="characterId">The character id.</param>
    /// <param name="level">The level, 1 to 100.</param>
    Task SetLevelAsync(string characterId, int level);

    /// <summary>Ticks or unticks a campaign reward.</summary>
    /// <param name="characterId">The character id.</param>
    /// <param name="rewardId">The reward id.</param>
    /// <param name="isDone">True when the character has it.</param>
    /// <param name="optionIndex">The picked option, when there is a choice.</param>
    Task SetRewardAsync(string characterId, string rewardId, bool isDone, int? optionIndex = null);

    /// <summary>Marks a passive as taken or not taken.</summary>
    /// <param name="characterId">The character id.</param>
    /// <param name="nodeId">The passive.</param>
    /// <param name="isTaken">True when the character has it.</param>
    /// <param name="weaponSet">0 for both sets, or the weapon set.</param>
    Task SetPassiveAsync(string characterId, int nodeId, bool isTaken, int weaponSet = 0);

    /// <summary>Remembers the item the character wears in a slot.</summary>
    /// <param name="characterId">The character id.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="itemText">The text copied in the game, or null to clear the slot.</param>
    Task SetEquipmentAsync(string characterId, GearSlot slot, string? itemText);

    /// <summary>Takes over an imported character: level, gear, passives, gems. Ticked rewards and steps stay.</summary>
    /// <param name="characterId">The character to change, or null to use the snapshot's name or the current character.</param>
    /// <param name="snapshot">The imported character.</param>
    Task<CharacterState> ApplySnapshotAsync(string? characterId, CharacterSnapshot snapshot);
}
