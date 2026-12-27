namespace Sidekick.Modules.Items.Search;

/// <summary>
/// One thing to look for with the search box of the game.
/// </summary>
/// <param name="Id">The name it is saved under.</param>
/// <param name="Label">What the player reads.</param>
/// <param name="Text">The part of the expression after the number, or all of it for options without a number.</param>
public sealed record SearchOption(string Id, string Label, string Text)
{
    /// <summary>
    /// What stands right before the number, or null when that doesn't matter.
    /// </summary>
    public string? Before { get; init; }

    /// <summary>
    /// What to look for when any number is fine. By default, that is the text without its sign for percent.
    /// </summary>
    public string? AnyText { get; init; }

    /// <summary>
    /// The highest number there is, or 0 for options without a number.
    /// </summary>
    public int Most { get; init; }

    /// <summary>
    /// How much one tap changes the number.
    /// </summary>
    public int Step { get; init; } = 1;

    /// <summary>
    /// The number that is suggested when the option is turned on, or null for any number.
    /// </summary>
    public int? Suggested { get; init; }

    /// <summary>
    /// What is written behind the number.
    /// </summary>
    public string Unit { get; init; } = string.Empty;

    /// <summary>
    /// Whether the option is highlighted, like mods that often kill.
    /// </summary>
    public bool IsDangerous { get; init; }

    /// <summary>
    /// Gets a value indicating whether the player can set the lowest number.
    /// </summary>
    public bool HasNumber => Most > 0;

    /// <summary>
    /// Gets the parts of the expression.
    /// </summary>
    /// <param name="minimum">The lowest number, or null for any.</param>
    public SearchTerm GetTerm(int? minimum)
    {
        if (!HasNumber || minimum is not { } number)
        {
            return new SearchTerm(string.Empty, AnyText ?? (Before ?? string.Empty) + Text.TrimStart('%', ' '));
        }

        return new SearchTerm(Before + NumberPattern.AtLeast(number, Most, Before != null), Text);
    }
}
