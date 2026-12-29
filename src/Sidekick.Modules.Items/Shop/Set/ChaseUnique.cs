using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// A unique whose worth is in none of the numbers, so the player has to decide.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Name">The name.</param>
/// <param name="BaseType">Its base.</param>
/// <param name="Lines">What it says.</param>
/// <param name="Price">What it usually costs in Exalted Orbs.</param>
public sealed record ChaseUnique(GearSlot Slot, string Name, string BaseType, IReadOnlyList<string> Lines, double Price);
