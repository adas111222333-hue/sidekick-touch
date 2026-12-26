namespace Sidekick.Builds.Characters;

/// <summary>
/// What the tracker writes to disk.
/// </summary>
internal sealed record CharacterFile
{
    /// <summary>All characters.</summary>
    public IReadOnlyList<CharacterState> Characters { get; init; } = [];

    /// <summary>Id of the character that is played.</summary>
    public string? CurrentId { get; init; }

    /// <summary>The log the player chose, or null to find it.</summary>
    public string? ManualLogPath { get; init; }

    /// <summary>The log that was read last.</summary>
    public string? LogPath { get; init; }

    /// <summary>How far it was read, in bytes, so only new lines are read at the next start.</summary>
    public long LogPosition { get; init; }

    /// <summary>The last bytes before <see cref="LogPosition"/>. When they differ, the file is a new one.</summary>
    public string? LogAnchor { get; init; }
}
