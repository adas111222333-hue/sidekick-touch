namespace Sidekick.Common.Settings;

/// <summary>
/// The settings of the tools of this app. Apart from <see cref="SettingKeys"/>, so updates from the original Sidekick don't conflict with them.
/// </summary>
public static class ToolSettingKeys
{
    /// <summary>
    /// The tool that was open last.
    /// </summary>
    public const string LastTool = "Tools_Last";

    /// <summary>
    /// What was picked in the search helper, as JSON.
    /// </summary>
    public const string SearchChoices = "Tools_SearchChoices";

    /// <summary>
    /// The searches the player saved, as JSON.
    /// </summary>
    public const string SavedSearches = "Tools_SavedSearches";

    /// <summary>
    /// What the player thinks of the mods of waystones, as JSON.
    /// </summary>
    public const string WaystoneRatings = "Tools_WaystoneRatings";

    /// <summary>
    /// The notes of the player.
    /// </summary>
    public const string Notes = "Tools_Notes";

    /// <summary>
    /// Whether the card with the tiers of an item is folded.
    /// </summary>
    public const string ItemInfoFolded = "Tools_ItemInfoFolded";

    /// <summary>
    /// Whether there is a small button for the tools in the game.
    /// </summary>
    public const string ToolsButton = "Tools_Button";

    /// <summary>
    /// Whether the touch button copies items with their tiers.
    /// </summary>
    public const string DetailedCopy = "Tools_DetailedCopy";
}
