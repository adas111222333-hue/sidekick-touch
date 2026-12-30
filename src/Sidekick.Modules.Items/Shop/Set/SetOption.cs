using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// One choice for a slot, with what the character would have.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Item">The item, or null to leave the slot empty.</param>
/// <param name="Numbers">The numbers of the character with it and the rest of the set.</param>
public sealed record SetOption(GearSlot Slot, SetItem? Item, CharacterNumbers Numbers)
{
    /// <summary>
    /// How much of what the guide wants it has, and for a weapon that the main skill isn't used with also how strong it is.
    /// </summary>
    public double Points { get; init; } = Item?.Score ?? 0;

    /// <summary>
    /// Gets what speaks against it, see <see cref="SetCosts"/>.
    /// </summary>
    public double Cost { get; init; }
}
