using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Craft;

/// <summary>
/// What an orb could still add to an item.
/// </summary>
/// <param name="Slot">The slot of the item.</param>
/// <param name="Room">How many modifiers it has room for.</param>
/// <param name="Way">The cheapest way to something good, or null when nothing good can come.</param>
/// <param name="Price">What one try costs in Exalted Orbs, or null when that isn't known.</param>
/// <param name="Hopes">The best it could add.</param>
public sealed record RoomHint(GearSlot Slot, int Room, CraftWay? Way, decimal? Price, IReadOnlyList<(string Text, NumbersChange Change)> Hopes);
