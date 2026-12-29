namespace Sidekick.Common.Settings;

/// <summary>
/// The hotkeys this app has on top of those of the original Sidekick. Apart from <see cref="SettingKeys"/>, so updates from there don't conflict with them.
/// </summary>
public static class DesktopSettingKeys
{
    /// <summary>
    /// Opens Sidekick where the player left it, and closes it again.
    /// </summary>
    public const string OpenSidekick = "Key_OpenSidekick";

    /// <summary>
    /// Puts the item under the mouse on the pile of things to sell.
    /// </summary>
    public const string AddToSellPile = "Key_AddToSellPile";

    /// <summary>
    /// Opens the page with what to do next.
    /// </summary>
    public const string OpenNow = "Key_OpenNow";

    /// <summary>
    /// Opens the build.
    /// </summary>
    public const string OpenBuild = "Key_OpenBuild";

    /// <summary>
    /// Opens the gear.
    /// </summary>
    public const string OpenGear = "Key_OpenGear";

    /// <summary>
    /// Opens the page about money.
    /// </summary>
    public const string OpenMoney = "Key_OpenMoney";

    /// <summary>
    /// Gets the default values. Only two keys are taken from the start, the pages are one more key away inside of Sidekick. Neither is close to the keys
    /// for walking and skills, which are pressed all the time while Alt is held to see the loot, and the game has nothing on them.
    /// </summary>
    public static IReadOnlyDictionary<string, object> Defaults { get; } = new Dictionary<string, object>
    {
        [OpenSidekick] = "Alt+G",
        [AddToSellPile] = "Alt+X",
        [OpenNow] = string.Empty,
        [OpenBuild] = string.Empty,
        [OpenGear] = string.Empty,
        [OpenMoney] = string.Empty,
    };
}
