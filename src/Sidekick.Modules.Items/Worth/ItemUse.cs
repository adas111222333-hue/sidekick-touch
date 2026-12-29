namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// One kind of character that buys an item, with what it needs together on one item. A stat for another kind of character is worth nothing next to these.
/// </summary>
/// <param name="Buyers">Who buys it, like "casters".</param>
/// <param name="Classes">The classes of items it is about.</param>
/// <param name="Wishes">What they look for.</param>
internal sealed record ItemUse(string Buyers, IReadOnlyList<string> Classes, IReadOnlyList<BuyerWish> Wishes)
{
    /// <summary>
    /// Gets the name of the wish nobody does without, or null.
    /// </summary>
    public string? Must { get; init; }

    /// <summary>
    /// Gets how many of the wishes make an item perfect.
    /// </summary>
    public int Dream { get; init; } = 5;

    /// <summary>
    /// Gets a value indicating whether the buyers are one in grammar: "everybody pays", but "casters pay".
    /// </summary>
    public bool IsOne => Buyers.StartsWith("everybody", StringComparison.Ordinal);

    /// <summary>
    /// Gets what is left of the worth without it.
    /// </summary>
    public double WithoutMust { get; init; } = 0.4;
}
