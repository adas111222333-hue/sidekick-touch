using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// What is known or can be assumed about a character, worked out once and used by all parts of the advice.
/// </summary>
internal sealed partial class CharacterFacts
{
    /// <summary>Works out the facts.</summary>
    /// <param name="gameData">The game data.</param>
    /// <param name="campaign">The campaign data.</param>
    /// <param name="items">Reads the texts of the worn items.</param>
    /// <param name="guide">The guide.</param>
    /// <param name="stage">The stage.</param>
    /// <param name="character">The character.</param>
    public CharacterFacts(IBuildGameData gameData, ICampaignData campaign, IItemAdvisor items, BuildGuide guide, BuildStage stage, CharacterState character)
    {
        Guide = guide;
        Stage = stage;
        Character = character;
        ClassName = character.ClassName ?? guide.ClassName;
        Act = character.ReachedEndgame ? 0 : character.HighestAct > 0 ? character.HighestAct : campaign.Acts.LastOrDefault(x => x.MinLevel <= character.Level && character.Level <= campaign.Acts[^1].MaxLevel)?.Number ?? 0;
        Items = character.Equipment.Select(x => (x.Key, Item: items.Parse(x.Value))).Where(x => x.Item != null).ToDictionary(x => x.Key, x => x.Item!);
        Rewards = GetRewards(campaign);
        foreach (var (_, values, _) in Rewards) WeaponSetPoints += values.WeaponSetPoints;

        var had = Rewards.Select(x => x.Reward.Id).ToHashSet();
        OpenSetPoints = campaign.Rewards.Where(x => x.Values.WeaponSetPoints > 0 && !had.Contains(x.Id)).ToList();

        foreach (var node in character.Passives.Keys.Select(gameData.FindPassive).OfType<PassiveNode>())
        {
            KnownPassives.Add(node.Id);
            if (node is { IsAscendancy: true, CostsPoint: true }) AscendancyPointsUsed++;
            foreach (var stat in node.Stats)
            {
                if (PointsExpression().Match(stat) is { Success: true } points) ExtraPoints += ToInt(points);
                if (SetPointsExpression().Match(stat) is { Success: true } setPoints) WeaponSetPointsFromPassives += ToInt(setPoints);
            }
        }
    }

    /// <summary>The guide.</summary>
    public BuildGuide Guide { get; }

    /// <summary>The stage.</summary>
    public BuildStage Stage { get; }

    /// <summary>The character.</summary>
    public CharacterState Character { get; }

    /// <summary>The character's level.</summary>
    public int Level => Character.Level;

    /// <summary>The class, from the guide when the character's isn't known.</summary>
    public string? ClassName { get; }

    /// <summary>The act, 0 in the endgame. Guessed by level when the log didn't say it yet.</summary>
    public int Act { get; }

    /// <summary>How many acts are finished.</summary>
    public int ActsDone => Act == 0 ? 6 : Act - 1;

    /// <summary>The worn items.</summary>
    public IReadOnlyDictionary<GearSlot, CopiedItem> Items { get; }

    /// <summary>
    /// The campaign rewards the character has. Those of acts behind it are assumed until the player says that one is missing, because the
    /// log doesn't show all of them and most players start to use the app in the middle of the campaign.
    /// </summary>
    public IReadOnlyList<(CampaignReward Reward, RewardValues Values, bool IsAssumed)> Rewards { get; }

    /// <summary>Weapon set points from rewards.</summary>
    public int WeaponSetPoints { get; }

    /// <summary>The rewards with weapon set points that the character doesn't have yet, in the order they are met.</summary>
    public IReadOnlyList<CampaignReward> OpenSetPoints { get; }

    /// <summary>Normal points that become weapon set points through passives (Master at Arms, Witchhunter). They don't add to the total.</summary>
    public int WeaponSetPointsFromPassives { get; }

    /// <summary>Points that passives give.</summary>
    public int ExtraPoints { get; }

    /// <summary>Passives the character is known to have.</summary>
    public HashSet<int> KnownPassives { get; } = [];

    /// <summary>Ascendancy passives the character is known to have.</summary>
    public int AscendancyPointsUsed { get; }

    /// <summary>How many trials are finished: what the player says, or at least as many as the ascendancy and its passives need.</summary>
    public int TrialsDone
    {
        get
        {
            if (Character.TrialsDone is { } given) return given;

            var ticked = Enumerable.Range(1, 4).Where(x => Character.DoneSteps.Contains(StepIds.Trial(x))).DefaultIfEmpty(0).Max();
            return Math.Max(Math.Max(ticked, Character.Ascendancy == null ? 0 : 1), Math.Min(4, (AscendancyPointsUsed + 1) / 2));
        }
    }

    /// <summary>A number from an expression with one group.</summary>
    /// <param name="match">The match.</param>
    public static int ToInt(Match match) => int.TryParse(match.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private List<(CampaignReward Reward, RewardValues Values, bool IsAssumed)> GetRewards(ICampaignData campaign)
    {
        var result = new List<(CampaignReward Reward, RewardValues Values, bool IsAssumed)>();
        foreach (var reward in campaign.Rewards)
        {
            var choice = Guide.RewardChoices.FirstOrDefault(x => x.RewardId == reward.Id)?.OptionIndex;
            if (Character.Rewards.TryGetValue(reward.Id, out var progress))
            {
                result.Add((reward, reward.GetValues(progress.OptionIndex ?? choice), false));
            }
            else if (reward is { Act: > 0, IsOptional: false } && reward.Act <= ActsDone && !Character.DoneSteps.Contains(StepIds.Skipped(reward.Id)))
            {
                result.Add((reward, reward.IsUncertain && reward.Values.WeaponSetPoints == 0 ? new RewardValues() : reward.GetValues(choice), true));
            }
        }

        return result;
    }

    [GeneratedRegex(@"^Grants (\d+) Passive Skill Points?$")]
    private static partial Regex PointsExpression();

    [GeneratedRegex(@"^(\d+) Passive Skill Points become Weapon Set Skill Points$")]
    private static partial Regex SetPointsExpression();
}
