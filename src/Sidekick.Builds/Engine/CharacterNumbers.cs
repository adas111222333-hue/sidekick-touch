namespace Sidekick.Builds.Engine;

/// <summary>
/// What a character has all in all, as Path of Building works it out.
/// </summary>
public sealed record CharacterNumbers
{
    /// <summary>Damage per second of the skill that counts.</summary>
    public double Damage { get; init; }

    /// <summary>Maximum life.</summary>
    public double Life { get; init; }

    /// <summary>Maximum energy shield.</summary>
    public double EnergyShield { get; init; }

    /// <summary>Maximum mana.</summary>
    public double Mana { get; init; }

    /// <summary>Total spirit.</summary>
    public double Spirit { get; init; }

    /// <summary>Spirit that nothing reserves. Below zero when skills need more than there is.</summary>
    public double FreeSpirit { get; init; }

    /// <summary>Armour.</summary>
    public double Armour { get; init; }

    /// <summary>Evasion.</summary>
    public double Evasion { get; init; }

    /// <summary>How much damage it takes until the character dies, with armour, resistances and everything else.</summary>
    public double HitPool { get; init; }

    /// <summary>Movement speed, 1 is the usual one.</summary>
    public double Movement { get; init; }

    /// <summary>Fire resistance in percent.</summary>
    public double Fire { get; init; }

    /// <summary>Cold resistance in percent.</summary>
    public double Cold { get; init; }

    /// <summary>Lightning resistance in percent.</summary>
    public double Lightning { get; init; }

    /// <summary>Chaos resistance in percent.</summary>
    public double Chaos { get; init; }

    /// <summary>Fire resistance in percent before the limit, so what is above <see cref="MaximumFire"/> is too much.</summary>
    public double FireTotal { get; init; }

    /// <summary>Cold resistance in percent before the limit.</summary>
    public double ColdTotal { get; init; }

    /// <summary>Lightning resistance in percent before the limit.</summary>
    public double LightningTotal { get; init; }

    /// <summary>Chaos resistance in percent before the limit.</summary>
    public double ChaosTotal { get; init; }

    /// <summary>The highest fire resistance the character can have, 75 for most.</summary>
    public double MaximumFire { get; init; }

    /// <summary>The highest cold resistance the character can have.</summary>
    public double MaximumCold { get; init; }

    /// <summary>The highest lightning resistance the character can have.</summary>
    public double MaximumLightning { get; init; }

    /// <summary>Strength that is missing for the gear and the gems.</summary>
    public double Strength { get; init; }

    /// <summary>Dexterity that is missing for the gear and the gems.</summary>
    public double Dexterity { get; init; }

    /// <summary>Intelligence that is missing for the gear and the gems.</summary>
    public double Intelligence { get; init; }
}
