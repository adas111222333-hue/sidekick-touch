namespace Sidekick.Modules.Items.ItemInfo;

/// <summary>
/// A number of a mod and what it could have been.
/// </summary>
/// <param name="Value">The number.</param>
/// <param name="Lowest">The lowest it can be.</param>
/// <param name="Highest">The highest it can be.</param>
public readonly record struct AffixRoll(double Value, double Lowest, double Highest)
{
    /// <summary>
    /// Gets how good the roll is, from 0 to 1. Null when there is nothing to roll, and when the game writes the range the other way around: then a
    /// lower number can be the better one, and the text doesn't say which.
    /// </summary>
    public double? Quality => Highest > Lowest ? Math.Clamp((Value - Lowest) / (Highest - Lowest), 0, 1) : null;
}
