namespace Sidekick.Common.Settings;

/// <summary>
/// The settings of the short messages above the game.
/// </summary>
public static class NoticeSettingKeys
{
    /// <summary>
    /// Whether to say what is next for the build.
    /// </summary>
    public const string Build = "Notice_Build";

    /// <summary>
    /// Whether to say what is worth it in an area.
    /// </summary>
    public const string Area = "Notice_Area";

    /// <summary>
    /// Whether to say when there is a deal or a buyer.
    /// </summary>
    public const string Money = "Notice_Money";

    /// <summary>
    /// Whether to say when something the player waits for is done.
    /// </summary>
    public const string Done = "Notice_Done";

    /// <summary>
    /// Where they are: "top", "left" or "right".
    /// </summary>
    public const string Place = "Notice_Place";

    /// <summary>
    /// Gets the default values.
    /// </summary>
    public static IReadOnlyDictionary<string, object> Defaults { get; } = new Dictionary<string, object>
    {
        [Build] = true,
        [Area] = true,
        [Money] = true,
        [Done] = true,
        [Place] = "top",

        // A deal is gone in a minute, so it is worth a sound. The others can be seen when there is time.
        [SettingKeys.NoticeSoundBuild] = false,
        [SettingKeys.NoticeSoundArea] = false,
        [SettingKeys.NoticeSoundMoney] = true,
        [SettingKeys.NoticeSoundDone] = true,
        [SettingKeys.NoticeVolume] = 60,
    };
}
