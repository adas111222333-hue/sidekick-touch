namespace Sidekick.Builds.Characters;

/// <summary>
/// A campaign reward the character has.
/// </summary>
/// <param name="OptionIndex">The picked option, or null when there was no choice or it isn't known.</param>
/// <param name="FromLog">True when the app saw it in the game's log, false when the player ticked it.</param>
public sealed record RewardProgress(int? OptionIndex = null, bool FromLog = false);
