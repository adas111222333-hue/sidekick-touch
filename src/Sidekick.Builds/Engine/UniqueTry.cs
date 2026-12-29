using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A unique that was tried on a character with usual rolls.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Name">The name.</param>
/// <param name="BaseType">Its base.</param>
/// <param name="Lines">What it says, with the ranges of its numbers.</param>
/// <param name="Numbers">The numbers of the character with it.</param>
public sealed record UniqueTry(GearSlot Slot, string Name, string BaseType, IReadOnlyList<string> Lines, CharacterNumbers Numbers);
