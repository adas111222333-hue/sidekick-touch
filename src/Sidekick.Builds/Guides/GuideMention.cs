namespace Sidekick.Builds.Guides;

/// <summary>
/// What a text of a guide says about one thing.
/// </summary>
/// <param name="Title">The title of the text.</param>
/// <param name="Blocks">The lines about it, with the words that introduce a list.</param>
public sealed record GuideMention(string Title, IReadOnlyList<GuideBlock> Blocks);
