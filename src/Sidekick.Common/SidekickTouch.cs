namespace Sidekick.Common;

/// <summary>
/// What sets Sidekick Touch apart from the original Sidekick, so both can be installed next to each other and each updates
/// from its own releases.
/// </summary>
public static class SidekickTouch
{
    /// <summary>
    /// The GitHub repository that Sidekick Touch gets its updates from.
    /// </summary>
    public const string Repository = "adas111222333-hue/sidekick-touch";

    /// <summary>
    /// The address of <see cref="Repository"/>.
    /// </summary>
    public const string RepositoryUrl = $"https://github.com/{Repository}";

    /// <summary>
    /// The folder with the settings, inside the user's application data.
    /// </summary>
    public const string DataFolder = "sidekick-touch";

    private const string OriginalDataFolder = "sidekick";

    private const string DatabaseFile = "sidekick.db";

    /// <summary>
    /// On the first start, takes over the settings of the original Sidekick, like the league, so they don't have to be
    /// chosen again. The original keeps its own copy.
    /// </summary>
    /// <param name="applicationData">The user's application data folder.</param>
    internal static void ImportOriginalSettings(string applicationData)
    {
        var target = Path.Combine(applicationData, DataFolder);
        try
        {
            // The files next to the database hold changes that were not written to it yet.
            foreach (var suffix in new[] { string.Empty, "-wal" })
            {
                var original = Path.Combine(applicationData, OriginalDataFolder, DatabaseFile + suffix);
                if (File.Exists(original))
                {
                    File.Copy(original, Path.Combine(target, DatabaseFile + suffix), overwrite: false);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without them, the setup page asks for the settings like for any new user.
        }
    }
}
