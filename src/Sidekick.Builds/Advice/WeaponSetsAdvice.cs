namespace Sidekick.Builds.Advice;

/// <summary>
/// Whether passives, weapons and skills are in the weapon sets where the build has them.
/// </summary>
public sealed record WeaponSetsAdvice
{
    /// <summary>Whether the build does something else with each weapon set. Without that there is nothing to check.</summary>
    public bool IsUsed { get; init; }

    /// <summary>Whether the character uses set 1 for what the guide has in set 2 and the other way around. That works as well, so the whole advice is turned around then.</summary>
    public bool IsSwapped { get; init; }

    /// <summary>Whether the tree of the character is known. Without it, <see cref="WrongPassives"/> is empty and says nothing.</summary>
    public bool PassivesAreKnown { get; init; }

    /// <summary>Passives that are in the wrong set.</summary>
    public IReadOnlyList<PassiveInWrongSet> WrongPassives { get; init; } = [];

    /// <summary>Whether all weapon set passives are in the other set, while the weapons are where the guide has them.</summary>
    public bool PassivesAreSwapped { get; init; }

    /// <summary>The weapons of each set.</summary>
    public IReadOnlyList<WeaponCheck> Weapons { get; init; } = [];

    /// <summary>The skills that belong to only one set.</summary>
    public IReadOnlyList<SkillSet> Skills { get; init; } = [];

    /// <summary>How many things are wrong for sure.</summary>
    public int Mistakes => WrongPassives.Count + Weapons.Count(x => x.IsRight == false);
}
