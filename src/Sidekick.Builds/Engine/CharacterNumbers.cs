using System.Text.Json.Serialization;

namespace Sidekick.Builds.Engine;

/// <summary>
/// What a character has all in all, as Path of Building works it out.
/// </summary>
public sealed record CharacterNumbers
{
    /// <summary>
    /// How much the main skill counts when both weapon sets are used. The rest is for the other set. Half, since a build that switches between two sets is
    /// only as good as both of them.
    /// </summary>
    public const double MainShare = 0.5;

    /// <summary>Damage per second of the skill that counts.</summary>
    public double Damage { get; init; }

    /// <summary>Damage per second of the strongest skill of the other weapon set. Null when only one set does damage.</summary>
    public double? OtherDamage { get; init; }

    /// <summary>
    /// One number for the damage of both weapon sets, to compare characters. It isn't a sum: a percent more for a skill is worth the same whether the
    /// skill is a strong one or a weak one.
    /// </summary>
    [JsonIgnore]
    public double CombinedDamage => OtherDamage is not { } other || Damage <= 0 ? Damage : Math.Pow(Damage, MainShare) * Math.Pow(Math.Max(1, other), 1 - MainShare);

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

    /// <summary>
    /// How much damage it takes to kill the character, with everything that protects it. With two weapon sets, that of the weaker one.
    /// </summary>
    public double HitPool { get; init; }

    /// <summary>The same with the weapon set of the skill that counts. Null when only one set is used.</summary>
    public double? MainHitPool { get; init; }

    /// <summary>The same with the other weapon set. Null when only one set is used.</summary>
    public double? OtherHitPool { get; init; }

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
