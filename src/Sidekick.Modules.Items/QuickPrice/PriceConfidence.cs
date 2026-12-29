namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// How much an estimated price can be trusted.
/// </summary>
public enum PriceConfidence
{
    /// <summary>
    /// There is nothing to go by.
    /// </summary>
    None = 0,

    /// <summary>
    /// Better than nothing, but it can be far off.
    /// </summary>
    Guess = 1,

    /// <summary>
    /// The right size, not the exact price.
    /// </summary>
    Fair = 2,

    /// <summary>
    /// Many items like it are on sale, and their prices are close.
    /// </summary>
    Sure = 3,
}
