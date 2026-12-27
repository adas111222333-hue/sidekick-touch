namespace Sidekick.Modules.Items.Search;

/// <summary>
/// What the player picked for one kind of items.
/// </summary>
public sealed class SearchChoices
{
    /// <summary>
    /// The options that are on, with their lowest number. Null means that any number is fine.
    /// </summary>
    public Dictionary<string, int?> Options { get; set; } = [];

    /// <summary>
    /// Whether an item needs all of the stats, instead of any of them.
    /// </summary>
    public bool NeedsAll { get; set; }

    /// <summary>
    /// Makes a copy, so that changes don't end up in something that was saved.
    /// </summary>
    public SearchChoices Copy() => new() { Options = new(Options), NeedsAll = NeedsAll };
}
