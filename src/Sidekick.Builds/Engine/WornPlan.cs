using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// The planned character the engine has loaded, with what it wears now.
/// </summary>
/// <param name="Key">The key of the character.</param>
/// <param name="IsOutdated">True when its passive tree is from another version of the game.</param>
internal sealed record WornPlan(string Key, bool IsOutdated)
{
    /// <summary>What it wears, or null before the first time.</summary>
    public IReadOnlyDictionary<GearSlot, string>? Gear { get; init; }

    /// <summary>The skill that was asked for with this gear.</summary>
    public string? MainSkill { get; init; }

    /// <summary>The skill of the other weapon set that was asked for.</summary>
    public string? OtherSkill { get; init; }

    /// <summary>What came out of it. Null when only the gear was put on, which is faster.</summary>
    public DamageProfile? Profile { get; init; }

    /// <summary>Whether it wears exactly this and uses this skill already.</summary>
    /// <param name="gear">The gear.</param>
    /// <param name="character">The character with its skills.</param>
    public bool Has(IReadOnlyDictionary<GearSlot, string> gear, PlannedCharacter character) =>
        Gear != null && MainSkill == character.MainSkill && OtherSkill == character.OtherSkill && Gear.Count == gear.Count && gear.All(x => Gear.TryGetValue(x.Key, out var text) && text == x.Value);
}
