using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;
using Sidekick.Modules.Items.Extras;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// A full set with what the character has when it wears it.
/// </summary>
/// <param name="Items">What goes into each slot. Null for a slot that stays empty.</param>
/// <param name="Profile">The numbers of the character and its skills.</param>
/// <param name="Rating">How good it is, to compare it with other sets for the same goal.</param>
/// <param name="Options">The other choices of each slot with this set, the best first.</param>
public sealed record GearSet(IReadOnlyDictionary<GearSlot, SetItem?> Items, DamageProfile Profile, double Rating, IReadOnlyDictionary<GearSlot, IReadOnlyList<SetOption>> Options)
{
    /// <summary>
    /// Gets the runes and the anoint for the set. The numbers of the character are with them.
    /// </summary>
    public ExtraPlan? Extras { get; init; }

    /// <summary>
    /// Gets the numbers without runes and anoint, to compare other items with. Null for sets of older versions.
    /// </summary>
    public CharacterNumbers? Bare { get; init; }

    /// <summary>
    /// Gets what the set costs in Exalted Orbs, with its runes and the anoint.
    /// </summary>
    public double Price => Items.Values.Sum(x => x?.Price ?? 0) + (Extras?.Price ?? 0);

    /// <summary>
    /// Gets how much item rarity the gear has, in percent.
    /// </summary>
    public double Rarity => Items.Values.Sum(x => x?.Rarity ?? 0);
}
