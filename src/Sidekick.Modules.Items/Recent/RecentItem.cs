namespace Sidekick.Modules.Items.Recent;

/// <summary>
/// An item that was checked before.
/// </summary>
public sealed record RecentItem
{
    /// <summary>
    /// The text of the item as the game copies it, to open it again.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// The name, or the type for items without one.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The base type, or null when it is the name already.
    /// </summary>
    public string? Type { get; init; }

    /// <summary>
    /// The rarity in English, e.g. "Rare".
    /// </summary>
    public string Rarity { get; init; } = "";

    /// <summary>
    /// When it was checked last.
    /// </summary>
    public DateTimeOffset At { get; init; }

    /// <summary>
    /// The lowest price that was found, or null.
    /// </summary>
    public decimal? Amount { get; init; }

    /// <summary>
    /// The currency of the price.
    /// </summary>
    public string? Currency { get; init; }
}
