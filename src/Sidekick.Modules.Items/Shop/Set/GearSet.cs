using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;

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
    /// Gets what the set costs in Exalted Orbs.
    /// </summary>
    public double Price => Items.Values.Sum(x => x?.Price ?? 0);
}
