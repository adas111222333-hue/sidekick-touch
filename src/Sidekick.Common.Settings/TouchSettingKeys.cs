namespace Sidekick.Common.Settings;

/// <summary>
/// The settings of the touch button and the touch friendly pages. Apart from <see cref="SettingKeys"/>, so updates from the
/// original Sidekick don't conflict with them.
/// </summary>
public static class TouchSettingKeys
{
    /// <summary>
    /// Whether the floating price check button is shown.
    /// </summary>
    public const string ButtonEnabled = "Touch_ButtonEnabled";

    /// <summary>
    /// When the buttons are shown: "auto" for only with a touchscreen, "on" or "off".
    /// </summary>
    public const string Buttons = "Touch_Buttons";

    /// <summary>
    /// Whether a small button to minimize the game is shown.
    /// </summary>
    public const string MinimizeButton = "Touch_MinimizeButton";

    /// <summary>
    /// The width of the button, in device independent units.
    /// </summary>
    public const string ButtonSize = "Touch_ButtonSize";

    /// <summary>
    /// How opaque the button is while it isn't used, from 0 to 1.
    /// </summary>
    public const string ButtonOpacity = "Touch_ButtonOpacity";

    /// <summary>
    /// Where the button is, from 0 (left) to 1 (right) of the space it can move in, so it keeps its place when the
    /// resolution changes.
    /// </summary>
    public const string ButtonX = "Touch_ButtonX";

    /// <summary>
    /// Where the button is, from 0 (top) to 1 (bottom) of the space it can move in.
    /// </summary>
    public const string ButtonY = "Touch_ButtonY";

    /// <summary>
    /// Whether the pages use bigger controls that are easier to hit with a finger.
    /// </summary>
    public const string LargeControls = "Touch_LargeControls";

    /// <summary>
    /// Whether the keyboard opens by itself when a text field is tapped.
    /// </summary>
    public const string KeyboardAutomatic = "Touch_KeyboardAutomatic";

    /// <summary>
    /// Whether the keyboard button is also shown in the game, and not only next to the prices.
    /// </summary>
    public const string KeyboardInGame = "Touch_KeyboardInGame";

    /// <summary>
    /// Where the user dragged the keyboard to, from 0 (left) to 1 (right) of the space it can move in. Empty until then.
    /// </summary>
    public const string KeyboardX = "Touch_KeyboardX";

    /// <summary>
    /// Where the user dragged the keyboard to, from 0 (top) to 1 (bottom) of the space it can move in. Empty until then.
    /// </summary>
    public const string KeyboardY = "Touch_KeyboardY";

    /// <summary>
    /// Whether the next steps of the followed build are shown above the game.
    /// </summary>
    public const string BuildPanel = "Touch_BuildPanel";

    /// <summary>
    /// Whether only the top of that panel is shown.
    /// </summary>
    public const string BuildPanelFolded = "Touch_BuildPanelFolded";

    /// <summary>
    /// Where that panel is, from 0 (left) to 1 (right) of the space it can move in.
    /// </summary>
    public const string BuildPanelX = "Touch_BuildPanelX";

    /// <summary>
    /// Where the top of that panel is, from 0 (top) to 1 (bottom) of the screen.
    /// </summary>
    public const string BuildPanelY = "Touch_BuildPanelY";

    /// <summary>
    /// Whether a price check looks for the price at once, instead of waiting for the player to pick stats.
    /// </summary>
    public const string QuickPrice = "Touch_QuickPrice";

    /// <summary>
    /// The highest price for upgrades in Exalted Orbs, or "any".
    /// </summary>
    public const string UpgradeBudget = "Touch_UpgradeBudget";

    /// <summary>
    /// The name of the player's Path of Exile account like "Name#1234", to open the right page of poe.ninja. Empty when it isn't known.
    /// </summary>
    public const string NinjaAccount = "Touch_NinjaAccount";

    /// <summary>
    /// Whether the security check of the trade site didn't let the browser of the app through, so that signing in there isn't suggested any more.
    /// </summary>
    public const string SignInIsBlocked = "Touch_SignInIsBlocked";

    /// <summary>
    /// What the player chose for the upgrades of each gear slot, as JSON.
    /// </summary>
    public const string UpgradeOptions = "Touch_UpgradeOptions";

    /// <summary>
    /// Gets the default values.
    /// </summary>
    public static IReadOnlyDictionary<string, object> Defaults { get; } = new Dictionary<string, object>
    {
        [ButtonEnabled] = true,
        [Buttons] = "auto",
        [MinimizeButton] = true,
        [ButtonSize] = "64",
        [ButtonOpacity] = "0.8",
        [ButtonX] = "0.6",
        [ButtonY] = "0.03",
        [LargeControls] = true,
        [KeyboardAutomatic] = true,
        [KeyboardInGame] = true,
        [KeyboardX] = string.Empty,
        [KeyboardY] = string.Empty,
        [BuildPanel] = true,
        [BuildPanelFolded] = false,
        [BuildPanelX] = "0",
        [BuildPanelY] = "0.22",
        [QuickPrice] = true,
        [UpgradeBudget] = "10",
        [NinjaAccount] = string.Empty,
        [SignInIsBlocked] = false,
    };
}
