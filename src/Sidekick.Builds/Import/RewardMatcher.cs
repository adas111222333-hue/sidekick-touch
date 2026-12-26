using System.Text.RegularExpressions;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Data;

namespace Sidekick.Builds.Import;

/// <summary>
/// Finds the campaign reward and the picked option for the words of a guide.
/// </summary>
internal sealed partial class RewardMatcher(ICampaignData campaign)
{
    /// <summary>Finds a reward.</summary>
    /// <param name="areaName">The area the guide names.</param>
    /// <param name="act">The act the guide names, e.g. "Act 3".</param>
    /// <param name="text">What the guide says the reward is.</param>
    public (string? RewardId, int? OptionIndex) Find(string? areaName, string? act, string text)
    {
        var words = GetWords(text);
        var area = campaign.FindAreaByName(areaName);
        var actNumber = act != null && NumberExpression().Match(act) is { Success: true } match ? int.Parse(match.Value) : area?.Act;

        // The area alone is not enough, Halls of the Dead has several rewards. The words alone neither, many areas give the same.
        var best = campaign.Rewards
            .Where(x => area == null ? x.Act == actNumber : IsIn(x, area) || x.AreaIds.Contains(area.Id))
            .SelectMany(reward => reward.Options.Count == 0
                ? [(Reward: reward, Option: (int?)null, Score: GetScore(words, reward.Reward))]
                : reward.Options.Select((option, index) => (Reward: reward, Option: (int?)index, Score: GetScore(words, option.Text))))
            .OrderByDescending(x => x.Score).ThenByDescending(x => area != null && IsIn(x.Reward, area))
            .FirstOrDefault();

        return best.Reward != null && best.Score >= 0.5 ? (best.Reward.Id, best.Option) : (null, null);
    }

    private static bool IsIn(CampaignReward reward, CampaignArea area) => NameKey.Of(reward.AreaName) == NameKey.Of(area.Name);

    private static double GetScore(HashSet<string> words, string text)
    {
        var own = GetWords(text);
        return own.Count == 0 ? 0 : own.Count(words.Contains) / (double)own.Count;
    }

    private static HashSet<string> GetWords(string text) => WordExpression().Matches(text.ToLowerInvariant()).Select(x => x.Value).Where(x => x is not ("to" or "the" or "of" or "a" or "and" or "for" or "maximum" or "increased" or "all" or "skill" or "passive" or "from")).ToHashSet();

    [GeneratedRegex(@"\d+|[a-z]+")]
    private static partial Regex WordExpression();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberExpression();
}
