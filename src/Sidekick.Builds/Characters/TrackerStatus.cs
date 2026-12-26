namespace Sidekick.Builds.Characters;

/// <summary>
/// How following the game's log is going, to show in the settings.
/// </summary>
/// <param name="IsRunning">True while the log is read.</param>
/// <param name="LogPath">The log that is read, or null.</param>
/// <param name="IsManualPath">True when the player chose the path.</param>
/// <param name="Message">What is wrong in simple words, or null when all is fine.</param>
public sealed record TrackerStatus(bool IsRunning, string? LogPath, bool IsManualPath, string? Message);
