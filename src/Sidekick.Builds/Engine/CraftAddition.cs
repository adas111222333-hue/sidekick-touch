namespace Sidekick.Builds.Engine;

/// <summary>
/// Something that adds the same to an item every time, like a rune or an essence.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Text">What it adds.</param>
/// <param name="Count">How many are needed, like one for each empty socket.</param>
/// <param name="Change">What it adds for the character, or null when that isn't known.</param>
public sealed record CraftAddition(string Name, string Text, int Count, NumbersChange? Change);
