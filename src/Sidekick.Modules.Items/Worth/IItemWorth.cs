namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// Knows which items buyers want, without asking the trade site. It compares each stat with the best that the kind of item can have, so +2 to skills on a
/// staff for level 82 is nothing, and it only counts stats that belong together.
/// </summary>
public interface IItemWorth
{
    /// <summary>
    /// Judges an item.
    /// </summary>
    /// <param name="text">The item as the game copies it.</param>
    /// <returns>What it is worth to buyers, or null when that can't be said, for example for a unique or something unidentified.</returns>
    ItemJudgement? Judge(string text);
}
