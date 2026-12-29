using Microsoft.Extensions.Logging;
using Sidekick.Builds;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Common.Initialization;
using Sidekick.Common.Notices;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Tells the player what matters right after a new level or in a new area, so that nobody has to open the app to know what comes next.
/// </summary>
/// <param name="session">Knows the build and the character.</param>
/// <param name="notices">Shows the hints.</param>
/// <param name="logger">The logger.</param>
public sealed class BuildHints(IBuildSession session, NoticeBoard notices, ILogger<BuildHints> logger) : IInitializableService
{
    /// <summary>
    /// The game writes its log at once. A line that is older was only read late, for example after a start, and then it is no news.
    /// </summary>
    private static readonly TimeSpan News = TimeSpan.FromSeconds(30);

    private readonly Lock gate = new();

    /// <summary>
    /// The rewards the player was told about. Areas are entered again and again, and once is enough.
    /// </summary>
    private readonly HashSet<string> told = [];

    private CharacterState? last;

    /// <inheritdoc/>
    public Task Initialize()
    {
        session.Changed += OnChanged;

        // It reads files and the log of the game, and the start of the app doesn't have to wait for that.
        _ = Task.Run(async () =>
        {
            try
            {
                await session.StartAsync();
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "[Builds] The build could not be loaded for the hints.");
            }
        });
        return Task.CompletedTask;
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        try
        {
            if (session.Advice is not { } advice) return;

            List<Notice> hints;
            lock (gate)
            {
                var before = last;
                last = advice.Character;

                // Another character, or the first look at this one.
                if (before == null || before.Id != last.Id || DateTimeOffset.Now - last.LastSeen > News) return;

                hints = [.. new[] { GetLevelHint(before, advice), GetAreaHint(before, advice) }.OfType<Notice>()];
            }

            foreach (var hint in hints)
            {
                logger.LogInformation("[Builds] Hint: {Title}", hint.Title);
                notices.Add(hint);
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "[Builds] A hint could not be made.");
        }
    }

    private Notice? GetLevelHint(CharacterState before, BuildAdvice advice)
    {
        var level = advice.Character.Level;

        // More than one level at once is a correction by the player or an import.
        if (level != before.Level + 1 || !told.Add($"{advice.Character.Id}|level|{level}")) return null;

        var gem = advice.AllSteps.FirstOrDefault(x => x is { IsDone: false, Kind: StepKind.SkillGem or StepKind.SpiritGem or StepKind.SupportGem } && x.Level == level);
        if (advice.Passives.Now.Count > 0)
        {
            var spend = advice.Passives.Now[0];
            var names = string.Join(" and ", spend.Passives.Select(x => spend.IsForSets ? $"{x.Node.Name} in set {new string('I', x.Passive.WeaponSet)}" : x.Node.Name));
            var goal = spend.Passives[0].Goal;
            return new Notice(NoticeKind.Build, $"Level {level}: take {names} next", gem != null ? $"New at this level: {gem.Title}" : goal != null ? $"On the way to {goal.Name}" : null, $"/build/tree/{spend.Passives[0].Node.Id}");
        }

        return gem == null ? null : new Notice(NoticeKind.Build, $"Level {level}: {char.ToLowerInvariant(gem.Title[0])}{gem.Title[1..]}", gem.Detail, BuildStyles.GetPage(gem));
    }

    private Notice? GetAreaHint(CharacterState before, BuildAdvice advice)
    {
        if (advice.Character.AreaId is not { } area || area == before.AreaId) return null;

        var trial = advice.Campaign.Trials.FirstOrDefault(x => !x.IsDone && x.Trial.AreaIds.Contains(area));
        if (trial != null && told.Add($"{advice.Character.Id}|{trial.Trial.Id}")) return new Notice(NoticeKind.Area, $"Here: {trial.Trial.Points} ascendancy points", trial.Trial.Task, "/build/campaign");

        var reward = advice.Campaign.Rewards.FirstOrDefault(x => x is { IsHere: true, IsDone: false, IsAssumed: false } && !told.Contains($"{advice.Character.Id}|{x.Reward.Id}"));
        if (reward == null) return null;

        told.Add($"{advice.Character.Id}|{reward.Reward.Id}");
        var pick = reward.GuideOption is { } option && option < reward.Reward.Options.Count ? $" Pick {reward.Reward.Options[option].Text}." : "";
        return new Notice(NoticeKind.Area, $"Here: {reward.Reward.Reward}", $"{reward.Reward.Task}{pick}", "/build/campaign");
    }
}
