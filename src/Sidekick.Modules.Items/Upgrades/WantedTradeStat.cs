namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// A stat of a build in the words of the trade site.
/// </summary>
/// <param name="Name">The stat, short enough to read.</param>
/// <param name="TradeIds">Its ids. Some stats have one for the item alone and one for the whole character.</param>
/// <param name="Usual">What a good item has of it. Makes different stats comparable, since 100 life is as good as 35% resistance.</param>
/// <param name="Weight">How important it is, 1 for the first stat of a guide.</param>
public sealed record WantedTradeStat(string Name, IReadOnlyList<string> TradeIds, double Usual, double Weight);
