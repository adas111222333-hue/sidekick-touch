using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// The numbers of an item that matter for nearly every build.
/// </summary>
public sealed record ItemNumbers
{
    /// <summary>Flat maximum life.</summary>
    public int Life { get; init; }

    /// <summary>Flat maximum mana.</summary>
    public int Mana { get; init; }

    /// <summary>Spirit, from the base and from stats.</summary>
    public int Spirit { get; init; }

    /// <summary>Fire resistance, "all elemental" included.</summary>
    public int FireResistance { get; init; }

    /// <summary>Cold resistance, "all elemental" included.</summary>
    public int ColdResistance { get; init; }

    /// <summary>Lightning resistance, "all elemental" included.</summary>
    public int LightningResistance { get; init; }

    /// <summary>Chaos resistance.</summary>
    public int ChaosResistance { get; init; }

    /// <summary>Strength, dexterity and intelligence, "all attributes" included.</summary>
    public AttributeValues Attributes { get; init; }

    /// <summary>Movement speed in percent.</summary>
    public int MovementSpeed { get; init; }

    /// <summary>Armour.</summary>
    public int Armour { get; init; }

    /// <summary>Evasion rating.</summary>
    public int Evasion { get; init; }

    /// <summary>Energy shield.</summary>
    public int EnergyShield { get; init; }

    /// <summary>Damage per second of a weapon, all damage types together. 0 for other items.</summary>
    public double DamagePerSecond { get; init; }
}
