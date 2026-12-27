namespace Sidekick.Modules.Items.Toolbox;

/// <summary>
/// A private message somebody sent to the player.
/// </summary>
/// <param name="Name">The character it is from.</param>
/// <param name="Message">What it says.</param>
/// <param name="At">When it came.</param>
public sealed record Whisper(string Name, string Message, DateTimeOffset At);
