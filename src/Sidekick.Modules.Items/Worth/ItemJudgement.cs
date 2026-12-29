namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// What an item is worth to buyers.
/// </summary>
/// <param name="Score">0 for nothing, 100 for an item with the best of everything that somebody wants on it.</param>
/// <param name="Grade">The score in a word.</param>
/// <param name="Reason">Why, in a few words the player understands: "Top levels and cast speed for a caster", or "Only +2 levels, the best have +7".</param>
/// <param name="Stats">The stats of the item, those that make the price first.</param>
public sealed record ItemJudgement(double Score, ItemGrade Grade, string Reason, IReadOnlyList<JudgedStat> Stats)
{
    /// <summary>
    /// Gets the level the item is good for when it is only good for that one, or null. Its price is that of others for this level.
    /// </summary>
    public int? WearLevel { get; init; }
}
