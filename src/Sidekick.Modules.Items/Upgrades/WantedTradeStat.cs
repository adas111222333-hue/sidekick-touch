namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// A stat to look for, in the words of the trade site.
/// </summary>
/// <param name="Text">The stat as the guide or the game writes it.</param>
/// <param name="Name">The stat, short enough to read.</param>
/// <param name="TradeIds">Its ids. Some stats have one for the item alone and one for the whole character.</param>
/// <param name="Usual">What a good item has of it. Makes different stats comparable, since 100 life is as good as 35% resistance.</param>
/// <param name="Weight">How important it is, 1 for the first stat of a guide.</param>
/// <param name="Wish">How much the player wants it.</param>
/// <param name="Minimum">The least an item must have when it is a must.</param>
/// <param name="IsFromGuide">Whether the guide wants it, and not only the player.</param>
public sealed record WantedTradeStat(string Text, string Name, IReadOnlyList<string> TradeIds, double Usual, double Weight, UpgradeWish Wish, double Minimum, bool IsFromGuide)
{
    /// <summary>
    /// Gets the stat as it is on this kind of item, which can differ from what the guide writes.
    /// </summary>
    public string ItemText { get; init; } = Text;

    /// <summary>
    /// Gets the ids together with those for the same stat when it was fractured or desecrated.
    /// </summary>
    public IReadOnlyList<string> AllIds { get; init; } = TradeIds;
}
