namespace Sidekick.Builds.Advice;

/// <summary>
/// What a piece of armour protects with.
/// </summary>
[Flags]
public enum Defences
{
    /// <summary>It doesn't matter, or it isn't known.</summary>
    None = 0,

    /// <summary>Armour, on strength bases.</summary>
    Armour = 1,

    /// <summary>Evasion rating, on dexterity bases.</summary>
    Evasion = 2,

    /// <summary>Energy shield, on intelligence bases.</summary>
    EnergyShield = 4,
}
