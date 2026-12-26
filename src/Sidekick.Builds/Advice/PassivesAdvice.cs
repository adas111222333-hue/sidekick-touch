namespace Sidekick.Builds.Advice;

/// <summary>
/// The passives of the stage and what to take next.
/// </summary>
public sealed record PassivesAdvice
{
    /// <summary>Points the character should have from levels.</summary>
    public int PointsFromLevels { get; init; }

    /// <summary>Points from passives that give more points. They count for all weapon sets.</summary>
    public int PointsFromRewards { get; init; }

    /// <summary>Weapon set points from campaign rewards and passives.</summary>
    public int WeaponSetPoints { get; init; }

    /// <summary>Passives the character is known to have, starts and ascendancy not counted.</summary>
    public int Taken { get; init; }

    /// <summary>Points that should be free to spend now. An estimate when the app doesn't know all passives.</summary>
    public int Free { get; init; }

    /// <summary>Weapon set points that should be free per set, index 0 is weapon set 1.</summary>
    public IReadOnlyList<int> FreeWeaponSet { get; init; } = [];

    /// <summary>Ascendancy points that should be free.</summary>
    public int FreeAscendancy { get; init; }

    /// <summary>True when the free points and the next passives are certain, because the whole tree of the character is known.</summary>
    public bool IsExact { get; init; }

    /// <summary>The passives to take next, in order. Each one is connected to the ones before it.</summary>
    public IReadOnlyList<PassiveAdvice> Next { get; init; } = [];

    /// <summary>The same for weapon set points.</summary>
    public IReadOnlyList<PassiveAdvice> NextWeaponSet { get; init; } = [];

    /// <summary>The same for ascendancy points.</summary>
    public IReadOnlyList<PassiveAdvice> NextAscendancy { get; init; } = [];

    /// <summary>All passives of the stage in order, with their state.</summary>
    public IReadOnlyList<PassiveAdvice> All { get; init; } = [];

    /// <summary>Passives the character has that the stage doesn't use.</summary>
    public IReadOnlyList<PassiveAdvice> ToRefund { get; init; } = [];

    /// <summary>The part of the tree around the next passives, to draw.</summary>
    public PassiveGraph Graph { get; init; } = new();

    /// <summary>The ascendancy tree, to draw. Empty when the stage has no ascendancy passives.</summary>
    public PassiveGraph AscendancyGraph { get; init; } = new();
}
