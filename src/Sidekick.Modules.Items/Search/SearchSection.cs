namespace Sidekick.Modules.Items.Search;

/// <summary>
/// Options that are shown together.
/// </summary>
/// <param name="Title">The title.</param>
/// <param name="Mode">How the options belong together.</param>
/// <param name="Options">The options.</param>
public sealed record SearchSection(string Title, SearchMode Mode, IReadOnlyList<SearchOption> Options)
{
    /// <summary>
    /// A short explanation, or null.
    /// </summary>
    public string? Hint { get; init; }

    /// <summary>
    /// Whether the section is folded until the player opens it, since it is long and rarely needed.
    /// </summary>
    public bool IsFolded { get; init; }
}
