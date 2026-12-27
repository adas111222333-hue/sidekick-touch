namespace Sidekick.Builds.Guides;

/// <summary>
/// A part of a plain text that is a link, a heading or bold. The text itself stays plain, so everything that searches in it doesn't have to know about this.
/// </summary>
/// <param name="Start">Index of the first character.</param>
/// <param name="Length">Number of characters.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Url">Where a link leads, always with http or https. Null for anything else.</param>
public sealed record TextMark(int Start, int Length, TextMarkKind Kind, string? Url = null);
