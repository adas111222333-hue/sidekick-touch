namespace Sidekick.Builds.Advice;

/// <summary>
/// The spirit budget: what there is, and which persistent skills fit in.
/// </summary>
public sealed record SpiritAdvice
{
    /// <summary>The spirit the character has.</summary>
    public int Available { get; init; }

    /// <summary>
    /// The spirit per weapon set, index 0 is weapon set 1. They differ when a set has a sceptre or another weapon with spirit. <see cref="Available"/> is that of set 1.
    /// </summary>
    public IReadOnlyList<int> AvailablePerSet { get; init; } = [];

    /// <summary>The spirit the skills that fit in use, per weapon set like <see cref="AvailablePerSet"/>.</summary>
    public IReadOnlyList<int> UsedPerSet { get; init; } = [];

    /// <summary>True when <see cref="Available"/> is added up from what the app knows, false when the player typed it in or it was imported.</summary>
    public bool IsEstimate { get; init; }

    /// <summary>Where it comes from.</summary>
    public IReadOnlyList<SpiritSource> Sources { get; init; } = [];

    /// <summary>Spirit needed for all persistent skills the character can use now.</summary>
    public int NeededNow { get; init; }

    /// <summary>Spirit needed for all persistent skills of the stage at the end of it.</summary>
    public int NeededForStage { get; init; }

    /// <summary>The persistent skills, in the guide's order.</summary>
    public IReadOnlyList<SpiritUse> Uses { get; init; } = [];

    /// <summary>What is left after the skills that fit, never below zero.</summary>
    public int Free { get; init; }

    /// <summary>What is missing to run everything that can be used now, 0 when it all fits.</summary>
    public int Missing { get; init; }

    /// <summary>One short sentence for the player.</summary>
    public string Summary { get; init; } = "";
}
