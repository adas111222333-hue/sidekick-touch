namespace Sidekick.Builds.Advice;

/// <summary>
/// Resistances added up from the known gear, passives and rewards.
/// </summary>
public sealed record ResistancesAdvice
{
    /// <summary>False when too little gear is known to say anything.</summary>
    public bool IsKnown { get; init; }

    /// <summary>Fire resistance in percent, can be over the limit or below zero.</summary>
    public int Fire { get; init; }

    /// <summary>Cold resistance.</summary>
    public int Cold { get; init; }

    /// <summary>Lightning resistance.</summary>
    public int Lightning { get; init; }

    /// <summary>Chaos resistance.</summary>
    public int Chaos { get; init; }

    /// <summary>The normal limit of a resistance.</summary>
    public int Limit { get; init; } = 75;

    /// <summary>The campaign penalty that is already counted in, 0 or less.</summary>
    public int Penalty { get; init; }

    /// <summary>One short sentence for the player.</summary>
    public string Summary { get; init; } = "";
}
