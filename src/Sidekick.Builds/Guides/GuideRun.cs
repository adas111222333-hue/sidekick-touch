namespace Sidekick.Builds.Guides;

/// <summary>
/// Words of a line that look the same.
/// </summary>
/// <param name="Text">The words.</param>
/// <param name="IsBold">Whether the author made them bold.</param>
/// <param name="Url">Where they lead, or null when they are no link.</param>
public sealed record GuideRun(string Text, bool IsBold, string? Url);
