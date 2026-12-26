namespace Sidekick.Builds.Advice;

/// <summary>
/// Settings for the advice.
/// </summary>
public sealed record AdviceOptions
{
    /// <summary>The default settings.</summary>
    public static AdviceOptions Default { get; } = new();

    /// <summary>How many levels ahead things are announced.</summary>
    public int LookAheadLevels { get; init; } = 3;

    /// <summary>How many steps the short list has at most.</summary>
    public int MaxSteps { get; init; } = 8;

    /// <summary>How many of the next passives are listed.</summary>
    public int MaxPassives { get; init; } = 8;

    /// <summary>False to leave the campaign rewards out, e.g. for a player who knows them.</summary>
    public bool ShowCampaign { get; init; } = true;

    /// <summary>How far around the next passives the small tree reaches, in units of the tree.</summary>
    public float TreeRadius { get; init; } = 2600;
}
