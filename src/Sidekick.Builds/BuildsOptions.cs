namespace Sidekick.Builds;

/// <summary>
/// Settings of the library that the app decides at the start.
/// </summary>
public sealed class BuildsOptions
{
    /// <summary>The folder for guides and characters. Made when it isn't there.</summary>
    public required string DataFolder { get; init; }

    /// <summary>The home folder to look for games in. Only tests change it.</summary>
    public string HomeFolder { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>How often the game's log is checked for new lines.</summary>
    public TimeSpan LogInterval { get; init; } = TimeSpan.FromSeconds(1);
}
