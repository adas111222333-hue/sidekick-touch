namespace Sidekick.Builds.Engine;

/// <summary>
/// Something that can be put into or onto a worn item for sure: a rune, a soul core or an anoint.
/// </summary>
/// <param name="Name">The name of the rune, or of the passive for an anoint.</param>
/// <param name="Text">What it does, one line for each stat.</param>
/// <param name="Most">How many of it an item can have.</param>
/// <param name="Needs">What it is made of: the emotions for an anoint. Empty for a rune, which is itself.</param>
/// <param name="Numbers">The numbers of the character with one of it.</param>
public sealed record ItemExtra(string Name, string Text, int Most, IReadOnlyList<string> Needs, CharacterNumbers? Numbers);
