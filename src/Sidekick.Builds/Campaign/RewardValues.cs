namespace Sidekick.Builds.Campaign;

/// <summary>
/// What a campaign reward adds, as numbers the advice can add up. Anything else is only in the text.
/// </summary>
public sealed record RewardValues
{
    /// <summary>Spirit.</summary>
    public int Spirit { get; init; }

    /// <summary>Passive skill points that count for every weapon set.</summary>
    public int PassivePoints { get; init; }

    /// <summary>Weapon set passive skill points.</summary>
    public int WeaponSetPoints { get; init; }

    /// <summary>Flat maximum life.</summary>
    public int Life { get; init; }

    /// <summary>Increased maximum life in percent.</summary>
    public int LifePercent { get; init; }

    /// <summary>Increased maximum mana in percent.</summary>
    public int ManaPercent { get; init; }

    /// <summary>Fire resistance in percent.</summary>
    public int FireResistance { get; init; }

    /// <summary>Cold resistance in percent.</summary>
    public int ColdResistance { get; init; }

    /// <summary>Lightning resistance in percent.</summary>
    public int LightningResistance { get; init; }

    /// <summary>Chaos resistance in percent.</summary>
    public int ChaosResistance { get; init; }

    /// <summary>Strength.</summary>
    public int Strength { get; init; }

    /// <summary>Dexterity.</summary>
    public int Dexterity { get; init; }

    /// <summary>Intelligence.</summary>
    public int Intelligence { get; init; }

    /// <summary>Charm slots.</summary>
    public int CharmSlots { get; init; }
}
