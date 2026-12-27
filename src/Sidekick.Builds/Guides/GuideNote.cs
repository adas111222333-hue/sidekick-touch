namespace Sidekick.Builds.Guides;

/// <summary>
/// A piece of the author's text.
/// </summary>
/// <param name="Title">The heading above it, or a general name such as "Skill notes".</param>
/// <param name="Text">Plain text, with line breaks. Lines of a list start with "- ", those of a list inside another one with "◦ ".</param>
public sealed record GuideNote(string Title, string Text)
{
    /// <summary>What it is about.</summary>
    public GuideTopic Topic { get; init; }

    /// <summary>The links, headings and bold words in the text, in their order.</summary>
    public IReadOnlyList<TextMark> Marks { get; init; } = [];
}
