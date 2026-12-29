namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// How well an item does what a buyer wishes for.
/// </summary>
/// <param name="Wish">The wish.</param>
/// <param name="Value">What the item has of it, as the trade site counts it. For defences the share of the best base.</param>
/// <param name="Top">The best it could have.</param>
/// <param name="Quality">How much of the price for the best one somebody would pay, from 0 to 1. Low rolls are worth nothing, since every other item has them.</param>
internal sealed record WorthPart(BuyerWish Wish, double Value, double Top, double Quality)
{
    /// <summary>
    /// Gets how close it is to the best, from 0 to 1.
    /// </summary>
    public double Roll => Top <= 0 ? 0 : Math.Clamp(Value / Top, 0, 1);

    /// <summary>
    /// Gets what it adds to the worth.
    /// </summary>
    public double Points => Wish.Weight * Quality;

    /// <summary>
    /// Gets the lines of the item it was read from. None for damage and defences.
    /// </summary>
    public IReadOnlyList<WorthLine> Lines { get; init; } = [];

    /// <summary>
    /// Gets the numbers of the stat on the trade site.
    /// </summary>
    public IReadOnlyList<long> Ids { get; init; } = [];
}
