namespace Sidekick.Builds.Advice;

/// <summary>
/// Where a gem, a passive or another part of the build stands.
/// </summary>
public enum AdviceState
{
    /// <summary>The character has it.</summary>
    Done,

    /// <summary>It can be taken now and is the next one to take.</summary>
    Next,

    /// <summary>It belongs to this stage, but comes later (higher level, more points).</summary>
    Later,

    /// <summary>It is not in the current stage, only in a later one, or it is only shown to find the way.</summary>
    Outside,

    /// <summary>The character has it, but the stage doesn't use it (any more).</summary>
    Remove,
}
