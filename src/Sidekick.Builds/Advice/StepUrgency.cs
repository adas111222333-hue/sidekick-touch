namespace Sidekick.Builds.Advice;

/// <summary>
/// How soon a step should be done.
/// </summary>
public enum StepUrgency
{
    /// <summary>Right now.</summary>
    Now,

    /// <summary>In the next levels, or when there is a chance.</summary>
    Soon,

    /// <summary>Good to know for later.</summary>
    Later,
}
