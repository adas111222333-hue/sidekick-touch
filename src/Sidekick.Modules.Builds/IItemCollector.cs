namespace Sidekick.Modules.Builds;

/// <summary>
/// Takes many items one after the other, without a price check in between.
/// </summary>
public interface IItemCollector
{
    /// <summary>
    /// Gets what the player should do, like "each item you wear".
    /// </summary>
    string Items { get; }

    /// <summary>
    /// Gets the page to open when the player is done.
    /// </summary>
    string Page { get; }

    /// <summary>
    /// Takes an item.
    /// </summary>
    /// <param name="text">The text the game copied.</param>
    /// <returns>A short answer for the player, without a period at the end.</returns>
    Task<string> AddAsync(string text);
}
