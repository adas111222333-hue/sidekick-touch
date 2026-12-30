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
    /// Gets what the same character has with the gear it wears now, or null when that isn't known.
    /// </summary>
    public CharacterNumbers? Before { get; init; }

    /// <summary>
    /// Gets a value indicating whether the numbers are those of the played character, and not of one with the passives and gems of the guide.
    /// </summary>
    public bool IsPlayed { get; init; }

    /// <summary>
    /// Gets the slots where the set has something else than the player, the most important first. Null when the gear of the player isn't used, or for sets of
    /// older versions.
    /// </summary>
    public IReadOnlyList<SetSwap>? Swaps { get; init; }

    /// <summary>
    /// Gets a text that says what it was picked for, to notice when something changed. Null for sets of older versions.
    /// </summary>
    public string? MadeFor { get; init; }

    /// <summary>
    /// Gets what is still to buy in Exalted Orbs, with its runes and the anoint.
    /// </summary>
    public double PriceLeft => Items.Values.Sum(x => x is { IsMine: false } ? x.Price : 0) + (Extras?.Price ?? 0);

    /// <summary>
    /// Gets what the set costs in Exalted Orbs, with its runes and the anoint.
    /// </summary>
    public double Price => Items.Values.Sum(x => x?.Price ?? 0) + (Extras?.Price ?? 0);

    /// <summary>
    /// Gets how much item rarity the gear has, in percent.
    /// </summary>
    public double Rarity => Items.Values.Sum(x => x?.Rarity ?? 0);
}
