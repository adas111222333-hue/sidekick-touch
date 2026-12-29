namespace Sidekick.Common.Ui.Views;

/// <summary>
/// Knows whether the player writes into a field of a page, where a key is a letter and not a command.
/// </summary>
public sealed class TypingState
{
    private volatile object? owner;

    /// <summary>
    /// Gets a value indicating whether a field has the caret.
    /// </summary>
    public bool IsTyping => owner != null;

    /// <summary>
    /// Says that a field of a page was entered.
    /// </summary>
    /// <param name="page">The page.</param>
    public void Enter(object page) => owner = page;

    /// <summary>
    /// Says that the player is done, or that the page is gone.
    /// </summary>
    /// <param name="page">The page.</param>
    public void Leave(object page)
    {
        if (ReferenceEquals(owner, page)) owner = null;
    }
}
