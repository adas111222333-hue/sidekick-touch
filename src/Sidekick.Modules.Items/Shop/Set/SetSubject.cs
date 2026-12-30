namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What the items on sale were looked for.
/// </summary>
/// <param name="GuideId">The guide.</param>
/// <param name="StageId">The stage of the guide.</param>
/// <param name="Level">The level of the character.</param>
/// <param name="Budget">The money in Exalted Orbs, or 0 as long as nobody knows what it is worth.</param>
/// <param name="Money">The money as the player typed it in.</param>
public sealed record SetSubject(string GuideId, string StageId, int Level, double Budget, string Money)
{
    /// <summary>
    /// A few levels more or less change little about what is worth to buy.
    /// </summary>
    private const int CloseLevels = 3;

    /// <summary>
    /// With much less money most of the items are too expensive, and with much more there are better ones.
    /// </summary>
    private const double LeastMoney = 0.4;

    private const double MostMoney = 1.5;

    /// <summary>
    /// Says whether what was found for this is good for something else as well, so nothing has to be searched again.
    /// </summary>
    /// <param name="other">What it is needed for.</param>
    public bool Covers(SetSubject other) => GuideId == other.GuideId && StageId == other.StageId && Math.Abs(Level - other.Level) <= CloseLevels
        && (Money == other.Money || Budget <= 0 || other.Budget <= 0 || (other.Budget >= LeastMoney * Budget && other.Budget <= MostMoney * Budget));
}
