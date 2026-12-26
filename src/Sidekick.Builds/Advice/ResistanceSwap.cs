using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The resistances of the character with another item in a slot.
/// </summary>
/// <param name="Before">The resistances now.</param>
/// <param name="Without">The resistances with the slot empty, which is what every item for it starts from.</param>
/// <param name="Limit">More than this is wasted.</param>
public sealed record ResistanceSwap(ResistanceValues Before, ResistanceValues Without, int Limit)
{
    /// <summary>Works out the start for a slot, or returns null when too little is known about the character.</summary>
    /// <param name="advice">The character.</param>
    /// <param name="slot">The slot.</param>
    public static ResistanceSwap? Create(BuildAdvice advice, GearSlot slot)
    {
        if (!advice.Resistances.IsKnown || slot.IsFlaskOrCharm() || slot.GetWeaponSet() == WeaponSets.Set3) return null;

        var before = slot.GetWeaponSet() == WeaponSets.Set2 ? advice.Resistances.WithSet2 : advice.Resistances.WithSet1;
        var worn = advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped;
        return new ResistanceSwap(before, before - ResistanceValues.Of(worn), advice.Resistances.Limit);
    }

    /// <summary>The resistances with an item in the slot.</summary>
    /// <param name="item">The item.</param>
    public ResistanceValues With(CopiedItem? item) => Without + ResistanceValues.Of(item);

    /// <summary>How much of the resistances of an item really helps: only up to the limit.</summary>
    /// <param name="item">The item.</param>
    public ResistanceValues GetUseful(CopiedItem? item)
    {
        var after = With(item);
        return new ResistanceValues(Get(Without.Fire, after.Fire), Get(Without.Cold, after.Cold), Get(Without.Lightning, after.Lightning), Get(Without.Chaos, after.Chaos));

        int Get(int start, int end) => Math.Min(end, Limit) - Math.Min(start, Limit);
    }

    /// <summary>How much of the resistances the character needs gets lost with an item.</summary>
    /// <param name="item">The item.</param>
    public ResistanceValues GetLoss(CopiedItem? item)
    {
        var after = With(item);
        return new ResistanceValues(Get(Before.Fire, after.Fire), Get(Before.Cold, after.Cold), Get(Before.Lightning, after.Lightning), Get(Before.Chaos, after.Chaos));

        int Get(int start, int end) => Math.Max(0, Math.Min(start, Limit) - Math.Min(end, Limit));
    }

    /// <summary>How much is missing up to the limit with the slot empty.</summary>
    public ResistanceValues Missing => new(Math.Max(0, Limit - Without.Fire), Math.Max(0, Limit - Without.Cold), Math.Max(0, Limit - Without.Lightning), Math.Max(0, Limit - Without.Chaos));

    /// <summary>Whether an item takes fire, cold or lightning resistance below the limit, or further below it.</summary>
    /// <param name="item">The item.</param>
    public bool IsLosing(CopiedItem? item)
    {
        var after = With(item);
        return IsWorse(Before.Fire, after.Fire) || IsWorse(Before.Cold, after.Cold) || IsWorse(Before.Lightning, after.Lightning);

        bool IsWorse(int start, int end) => end < Limit && end < start;
    }
}
