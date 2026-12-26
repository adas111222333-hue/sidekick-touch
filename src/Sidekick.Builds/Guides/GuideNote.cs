namespace Sidekick.Builds.Guides;

/// <summary>
/// A piece of the author's text.
/// </summary>
/// <param name="Title">The heading above it, or a general name such as "Skill notes".</param>
/// <param name="Text">Plain text, with line breaks.</param>
public sealed record GuideNote(string Title, string Text);
