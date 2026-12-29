namespace Sidekick.Builds.Advice;

/// <summary>
/// Steps that are done in one go, like all gems to cut. One line for the player, with the single steps inside.
/// </summary>
/// <param name="Id">Stays the same while the group is the same, so that lists don't jump.</param>
/// <param name="Title">What to do, in a few words.</param>
/// <param name="Detail">One line more, or null.</param>
/// <param name="Steps">The steps, at least one.</param>
public sealed record StepGroup(string Id, string Title, string? Detail, IReadOnlyList<NextStep> Steps)
{
    /// <summary>
    /// How soon.
    /// </summary>
    public StepUrgency Urgency => Steps[0].Urgency;

    /// <summary>
    /// When or why, for a badge.
    /// </summary>
    public string? When => Steps.Count == 1 ? Steps[0].When : null;
}
