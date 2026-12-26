namespace Sidekick.Builds.Characters;

/// <summary>
/// A line of the game's log that matters.
/// </summary>
/// <param name="Kind">What it says.</param>
/// <param name="Time">When, in the computer's time zone.</param>
/// <param name="Text">The name of the character, area or passive, or the message.</param>
/// <param name="Id">The id of the area or passive.</param>
/// <param name="ClassName">The class at a level up, in the language of the game.</param>
/// <param name="Level">The level of the character or area.</param>
internal sealed record LogEvent(LogEventKind Kind, DateTimeOffset Time, string Text, string? Id = null, string? ClassName = null, int Level = 0);
