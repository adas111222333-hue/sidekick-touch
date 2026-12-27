namespace Sidekick.Builds.Guides;

/// <summary>
/// A link in a guide.
/// </summary>
/// <param name="Label">What the author calls it.</param>
/// <param name="Url">Where it leads.</param>
public sealed record GuideLink(string Label, string Url);
