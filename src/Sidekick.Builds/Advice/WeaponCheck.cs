using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Whether the right kind of weapon is worn in a weapon set.
/// </summary>
/// <param name="WeaponSet">The number of the weapon set.</param>
/// <param name="Slot">The slot in it, main hand or off hand.</param>
/// <param name="Wanted">The kind of item the build wants, e.g. "Bows".</param>
/// <param name="Worn">The kind of item the character wears, or null when the app doesn't know it.</param>
public sealed record WeaponCheck(int WeaponSet, GearSlot Slot, string Wanted, string? Worn)
{
    /// <summary>Whether it is right, or null when the app doesn't know what is worn.</summary>
    public bool? IsRight => Worn == null ? null : Worn == Wanted;
}
