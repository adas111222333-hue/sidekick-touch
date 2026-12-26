using Sidekick.Builds.Campaign;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Works out which campaign rewards and trials are open.
/// </summary>
internal sealed class CampaignAdvisor(ICampaignData campaign)
{
    /// <summary>Works out the checklist.</summary>
    /// <param name="facts">The character.</param>
    public CampaignAdvice GetAdvice(CharacterFacts facts)
    {
        var character = facts.Character;
        var assumed = facts.Rewards.Where(x => x.IsAssumed).Select(x => x.Reward.Id).ToHashSet();
        var rewards = campaign.Rewards.Select(reward =>
        {
            var isDone = character.Rewards.TryGetValue(reward.Id, out var progress);
            var isHere = character.AreaId != null && reward.AreaIds.Contains(character.AreaId, StringComparer.OrdinalIgnoreCase);
            return new CampaignRewardAdvice(
                reward,
                isDone,
                progress?.OptionIndex,
                facts.Guide.RewardChoices.FirstOrDefault(x => x.RewardId == reward.Id)?.OptionIndex,
                isHere,
                !isHere && reward.Act > 0 && reward.Act <= facts.ActsDone,
                assumed.Contains(reward.Id));
        }).ToList();

        return new CampaignAdvice
        {
            Act = facts.Act,
            Rewards = rewards,
            Trials = campaign.Trials.Select(x => new TrialAdvice(x, x.Step <= facts.TrialsDone, x.Step == facts.TrialsDone + 1 && facts.Level >= x.Level - 2)).ToList(),
            Done = rewards.Count(x => x.IsDone || x.IsAssumed),
            Missed = rewards.Count(x => x is { IsDone: false, IsPassed: true, IsAssumed: false, Reward.IsOptional: false }),
        };
    }
}
