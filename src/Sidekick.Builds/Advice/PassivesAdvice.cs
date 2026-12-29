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

    /// <summary>
    /// All points that can be spent now, the number the game shows. Weapon set points aren't extra ones: each of them needs a point of these as well.
    /// </summary>
    public int Open { get; init; }

    /// <summary>What to do with the open points, in order. Everything in it can be taken now, one after the other.</summary>
    public IReadOnlyList<PassiveSpend> Now { get; init; } = [];

    /// <summary>What comes after that, each with the reason why it has to wait.</summary>
    public IReadOnlyList<PassiveSpend> Later { get; init; } = [];

    /// <summary>Points of the open ones that go into the main tree. An estimate when the app doesn't know all passives.</summary>
    public int Free { get; init; }

    /// <summary>How many passives can be taken in each weapon set now, index 0 is weapon set 1.</summary>
    public IReadOnlyList<int> FreeWeaponSet { get; init; } = [];

    /// <summary>Ascendancy points that should be free.</summary>
    public int FreeAscendancy { get; init; }

    /// <summary>True when the free points and the next passives are certain, because the whole tree of the character is known.</summary>
    public bool IsExact { get; init; }

    /// <summary>The next passives of the main tree, in order, whether there are points for them or not. Each one is connected to the ones before it.</summary>
    public IReadOnlyList<PassiveAdvice> Next { get; init; } = [];

    /// <summary>The same for weapon set points.</summary>
    public IReadOnlyList<PassiveAdvice> NextWeaponSet { get; init; } = [];

    /// <summary>The same for ascendancy points.</summary>
    public IReadOnlyList<PassiveAdvice> NextAscendancy { get; init; } = [];

    /// <summary>All passives of the stage in order, with their state.</summary>
    public IReadOnlyList<PassiveAdvice> All { get; init; } = [];

    /// <summary>Passives the character has that the stage doesn't use.</summary>
    public IReadOnlyList<PassiveAdvice> ToRefund { get; init; } = [];
}
