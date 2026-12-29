namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// A stat of an item with what it does for the price.
/// </summary>
/// <param name="Text">The stat as it is on the item.</param>
/// <param name="Roll">How close it is to the best this kind of item can have, from 0 to 1.</param>
/// <param name="Worth">How much buyers want it on this kind of item, from 0 to 1.</param>
/// <param name="IsKey">Whether it makes the price together with the other key stats.</param>
public sealed record JudgedStat(string Text, double Roll, double Worth, bool IsKey);
