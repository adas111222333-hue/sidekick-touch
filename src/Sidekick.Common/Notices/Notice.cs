namespace Sidekick.Common.Notices;

/// <summary>
/// A short line for the player while the game is in front.
/// </summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Title">The few words that have to be enough.</param>
/// <param name="Text">A second line, or null.</param>
/// <param name="Page">The page with more about it, or null.</param>
public sealed record Notice(NoticeKind Kind, string Title, string? Text = null, string? Page = null)
{
    /// <summary>
    /// Gets a value indicating whether it answers something the player did a moment ago, like a hotkey. It is shown at once, whatever the settings say.
    /// </summary>
    public bool IsAnswer { get; init; }

    /// <summary>
    /// Gets what the second button does, "Go to it", or null when there is nowhere to go.
    /// </summary>
    public Func<Task>? Go { get; init; }
}
