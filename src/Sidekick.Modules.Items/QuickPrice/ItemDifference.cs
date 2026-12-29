namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// What an item on sale has more or less than the item of the player.
/// </summary>
/// <param name="Text">A few words, like "+12 Life" or "no Movement Speed".</param>
/// <param name="IsMore">Whether the item on sale has more of it.</param>
/// <param name="IsKey">Whether it is about a stat that makes the price.</param>
public sealed record ItemDifference(string Text, bool IsMore, bool IsKey);
