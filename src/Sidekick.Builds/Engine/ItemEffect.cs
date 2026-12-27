using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// What an item does in one place of the character.
/// </summary>
/// <param name="Place">The place in the words of Path of Building, like "Ring 1" or "Jewel 2491".</param>
/// <param name="Slot">The slot, or null for a jewel in the passive tree.</param>
/// <param name="Worn">The name of what is there now, or null when it is empty.</param>
/// <param name="Change">What changes.</param>
public sealed record ItemEffect(string Place, GearSlot? Slot, string? Worn, NumbersChange Change);
