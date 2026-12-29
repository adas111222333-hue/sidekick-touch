namespace Sidekick.Common.Notices;

/// <summary>
/// A short line for the player while the game is in front.
/// </summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Title">The few words that have to be enough.</param>
/// <param name="Text">A second line, or null.</param>
/// <param name="Page">The page with more about it, or null.</param>
public sealed record Notice(NoticeKind Kind, string Title, string? Text = null, string? Page = null);
