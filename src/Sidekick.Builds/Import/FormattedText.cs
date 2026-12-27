using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Import;

/// <summary>
/// A plain text with the places of its links, headings and bold words.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Marks">The places, in the order of the text.</param>
internal sealed record FormattedText(string Text, IReadOnlyList<TextMark> Marks)
{
    /// <summary>Makes a note of a guide.</summary>
    /// <param name="title">The heading above it.</param>
    /// <param name="topic">What it is about.</param>
    public GuideNote ToNote(string title, GuideTopic topic = GuideTopic.General) => new(title, Text)
    {
        Topic = topic,
        Marks = Marks,
    };
}
