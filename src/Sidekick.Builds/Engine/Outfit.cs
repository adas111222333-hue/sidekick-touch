using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A planned character with what it wears.
/// </summary>
/// <param name="Character">The character.</param>
/// <param name="Gear">Its gear as the game copies it.</param>
public sealed record Outfit(PlannedCharacter Character, IReadOnlyDictionary<GearSlot, string> Gear);
