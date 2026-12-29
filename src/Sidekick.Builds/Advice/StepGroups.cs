using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Puts steps together that belong together. A new stage of a guide brings a dozen of them, and nobody reads a dozen lines while playing.
/// </summary>
public static class StepGroups
{
    /// <summary>
    /// Makes the groups, in the order of their first step.
    /// </summary>
    /// <param name="steps">The steps, the most important first. Done ones are left out.</param>
    public static IReadOnlyList<StepGroup> Create(IEnumerable<NextStep> steps) => steps
        .Where(x => !x.IsDone)
        .GroupBy(x => (x.Urgency, Key: GetKey(x)))
        .Select(x => Create(x.Key.Key, x.ToList()))
        .ToList();

    private static string GetKey(NextStep step) => step.Kind switch
    {
        StepKind.SkillGem or StepKind.SpiritGem => "cut",
        StepKind.GemUpgrade => "raise",

        // "support:skill:gem", so all of one skill have the same start.
        StepKind.SupportGem => step.Id[..step.Id.LastIndexOf(':')],
        StepKind.Passive or StepKind.WeaponSetPassive when step.Id != StepIds.Refund => "points",
        StepKind.Gear => "gear",
        StepKind.Runes => "runes",
        _ => step.Id,
    };

    private static StepGroup Create(string key, List<NextStep> steps)
    {
        if (steps.Count == 1) return new StepGroup(steps[0].Id, steps[0].Title, steps[0].Detail, steps);

        var isLater = steps[0].Urgency != StepUrgency.Now;
        var title = steps[0].Kind switch
        {
            StepKind.SkillGem or StepKind.SpiritGem => isLater ? $"{steps.Count} gems to cut soon" : $"Cut {steps.Count} gems",
            StepKind.GemUpgrade => $"{steps.Count} gems can have a higher level",
            StepKind.SupportGem => $"{steps.Count} supports for {GetSkill(steps[0])}",
            StepKind.Passive or StepKind.WeaponSetPassive => "Spend your passive points",
            StepKind.Gear => $"{steps.Count} slots need better gear",
            StepKind.Runes => $"Put runes into {steps.Count} items",
            _ => steps[0].Title,
        };
        return new StepGroup($"{key}:{steps[0].Urgency}", title, string.Join(steps[0].Kind is StepKind.Passive or StepKind.WeaponSetPassive ? ". " : ", ", steps.Select(GetName)), steps);
    }

    /// <summary>
    /// What is left of a title inside a group, where the verb is said already.
    /// </summary>
    private static string GetName(NextStep step) => step.Kind switch
    {
        StepKind.SkillGem or StepKind.SpiritGem or StepKind.SupportGem => step.Title[(step.Title.IndexOf(' ') + 1)..],
        StepKind.GemUpgrade => step.Title.Replace(" to level ", " "),
        StepKind.Gear when step.Slot is { } slot => slot.GetName(),
        _ => step.Title,
    };

    /// <summary>
    /// The detail of a support starts with "To Viper Strike, ".
    /// </summary>
    private static string GetSkill(NextStep step) => step.Detail is { } detail && detail.StartsWith("To ", StringComparison.Ordinal) ? detail[3..].Split(',')[0] : "a skill";
}
