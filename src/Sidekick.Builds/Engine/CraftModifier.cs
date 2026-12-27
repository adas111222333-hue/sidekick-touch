namespace Sidekick.Builds.Engine;

/// <summary>
/// A modifier that can still be added to an item.
/// </summary>
/// <param name="IsPrefix">Whether it takes the place of a prefix, else that of a suffix.</param>
/// <param name="Group">Modifiers of the same group can't be on an item together.</param>
/// <param name="Tier">1 is the best one this item can get.</param>
/// <param name="Level">The level of the modifier. The better orbs leave out low ones.</param>
/// <param name="Text">What it says, with the range of its numbers.</param>
/// <param name="Change">What it adds for the character with a usual roll, or null when that isn't known.</param>
public sealed record CraftModifier(bool IsPrefix, string Group, int Tier, int Level, string Text, NumbersChange? Change);
