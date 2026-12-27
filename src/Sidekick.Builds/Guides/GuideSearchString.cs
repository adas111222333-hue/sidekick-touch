namespace Sidekick.Builds.Guides;

/// <summary>
/// A text of a guide for the search box of vendors and the stash in the game.
/// </summary>
/// <param name="Label">What it finds, as far as the guide says it.</param>
/// <param name="Text">The text to paste, with the quotes the game needs.</param>
public sealed record GuideSearchString(string Label, string Text);
