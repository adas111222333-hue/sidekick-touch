namespace Sidekick.Modules.Builds;

/// <summary>
/// Lets the player choose items in the game one after the other: a tap for each, or the price check key for each. Only the desktop app can do this.
/// </summary>
public interface IItemPicker
{
    /// <summary>
    /// Gets a value indicating whether the next copied item belongs to a collector, and isn't a price check.
    /// </summary>
    bool IsCollecting { get; }

    /// <summary>
    /// Closes the prices and starts to collect.
    /// </summary>
    /// <param name="collector">Who takes the items.</param>
    void Start(IItemCollector collector);

    /// <summary>
    /// Takes what the player copied with the price check key.
    /// </summary>
    /// <param name="text">The text of the item, or null when there was none. That is how the player says to be done.</param>
    Task TakeAsync(string? text);
}
