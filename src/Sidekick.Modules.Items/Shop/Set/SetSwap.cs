using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// A slot where the set has something else than the player.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Without">What the character would have with the rest of the set, and here with what it has now.</param>
/// <param name="Gain">How much better the set is with it, to put the most important one first.</param>
/// <param name="IsNew">True when the player has nothing for this slot.</param>
public sealed record SetSwap(GearSlot Slot, CharacterNumbers Without, double Gain, bool IsNew);
