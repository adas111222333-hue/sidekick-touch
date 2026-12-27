namespace Sidekick.Builds.Advice;

/// <summary>
/// How much of something the character has.
/// </summary>
/// <param name="Done">How many it has.</param>
/// <param name="Total">How many there are.</param>
public readonly record struct Progress(int Done, int Total)
{
    /// <summary>True when nothing is missing. Also when there is nothing to have.</summary>
    public bool IsComplete => Done >= Total;

    /// <summary>"12/40", for a label.</summary>
    public override string ToString() => $"{Done}/{Total}";
}
