namespace Sidekick.Builds.Advice;

/// <summary>
/// Resistances added up from the known gear, passives and rewards.
/// </summary>
public sealed record ResistancesAdvice
{
    /// <summary>False when too little gear is known to say anything.</summary>
    public bool IsKnown { get; init; }

    /// <summary>All resistances with the first weapon set. They can be over the limit or below zero.</summary>
    public ResistanceValues WithSet1 { get; init; }

    /// <summary>All resistances with the second weapon set.</summary>
    public ResistanceValues WithSet2 { get; init; }

    /// <summary>Fire resistance with the first weapon set.</summary>
    public int Fire => WithSet1.Fire;

    /// <summary>Cold resistance.</summary>
    public int Cold => WithSet1.Cold;

    /// <summary>Lightning resistance.</summary>
    public int Lightning => WithSet1.Lightning;

    /// <summary>Chaos resistance.</summary>
    public int Chaos => WithSet1.Chaos;

    /// <summary>The normal limit of a resistance.</summary>
    public int Limit { get; init; } = 75;

    /// <summary>The campaign penalty that is already counted in, 0 or less.</summary>
    public int Penalty { get; init; }

    /// <summary>One short sentence for the player.</summary>
    public string Summary { get; init; } = "";
}
