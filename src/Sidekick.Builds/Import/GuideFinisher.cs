using System.Text.RegularExpressions;
using Sidekick.Builds.Campaign;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// The last step of every import: puts the stages in order, gives each a level range, puts passives in an order in which they can be taken,
/// and fills in the class. All importers share it, so guides behave the same wherever they come from.
/// </summary>
internal sealed partial class GuideFinisher(BuildGameData gameData, ICampaignData campaign)
{
    /// <summary>Finishes a guide.</summary>
    /// <param name="guide">The guide as read. Stages have ids and names, but no levels.</param>
    public BuildGuide Finish(BuildGuide guide)
    {
        guide = WithClass(guide);
        var stages = WithLevels(guide.Stages);
        return guide with
        {
            FormatVersion = BuildGuide.CurrentFormatVersion,
            ImportedAt = DateTimeOffset.Now,
            Stages = stages.Select(stage => WithSkillLevels(WithWeaponSets(WithPassiveOrder(stage, guide.ClassName)))).ToList(),
        };
    }

    /// <summary>
    /// Marks the stages that are more than anyone needs. Only when another stage is there for the endgame: without one, even the expensive one is a step.
    /// </summary>
    /// <param name="stages">The stages.</param>
    internal static IReadOnlyList<BuildStage> MarkOptional(IReadOnlyList<BuildStage> stages)
    {
        var names = stages.Select(x => StageName.Parse(x.Name)).ToList();
        if (!names.Any(x => x.IsLuxury) || !names.Any(x => x is { IsLuxury: false, CoversEndgame: true })) return stages;

        return stages.Select((stage, index) => stage with
        {
            IsOptional = names[index].IsLuxury,
        }).ToList();
    }

    /// <summary>
    /// Gives stages their level ranges. The optional ones come last and take no levels away from the others.
    /// </summary>
    /// <param name="stages">The stages in the author's order.</param>
    internal IReadOnlyList<BuildStage> WithLevels(IReadOnlyList<BuildStage> stages)
    {
        stages = MarkOptional(stages);
        var steps = WithRanges(stages.Where(x => !x.IsOptional).ToList());
        return
        [
            .. steps,
            .. stages.Where(x => x.IsOptional).Select(x => x with
            {
                Kind = StageKind.Endgame,
                MinLevel = Math.Max(steps[^1].MinLevel, GetOwnStart(StageName.Parse(x.Name))),
                MaxLevel = 100,
                LevelsAreGuessed = true,
            }),
        ];

        static int GetOwnStart(StageName name) => name.MinLevel ?? name.Rank ?? 1;
    }

    /// <summary>
    /// Gives stages their level ranges. Names with levels or acts are exact. Other names get a usual level for their words, or the place in the list.
    /// </summary>
    /// <param name="stages">The stages in the author's order.</param>
    private IReadOnlyList<BuildStage> WithRanges(IReadOnlyList<BuildStage> stages)
    {
        if (stages.Count == 1)
        {
            var only = stages[0];
            var name = StageName.Parse(only.Name);
            return
            [
                only with
                {
                    Kind = name.Kind,
                    MinLevel = 1,
                    MaxLevel = 100,
                    MinAct = name.MinAct,
                    MaxAct = name.MaxAct,
                    LevelsAreGuessed = name.MinLevel == null && name.MinAct == null,
                },
            ];
        }

        var rows = stages.Select((stage, index) =>
        {
            var name = StageName.Parse(stage.Name);
            var min = name.MinLevel ?? (name.MinAct is { } act ? GetAct(act)?.MinLevel : null);
            var max = name.MaxLevel ?? (name.MaxAct is { } lastAct ? GetAct(lastAct)?.MaxLevel : null);
            return (Stage: stage, Index: index, Name: name, Min: min, Max: max, Key: min ?? name.Rank);
        }).ToList();

        // Names such as "Rage Stacker", "Earthquake Alt" and "Sunder Alt" are other ways to play, not steps. The first one is the author's main one.
        if (rows.All(x => x.Key == null) && !AreNumbered(stages))
        {
            return stages.Select(x => x with
            {
                MinLevel = 1,
                MaxLevel = 100,
                LevelsAreGuessed = true,
            }).ToList();
        }

        // A name that says nothing stays next to its neighbour in the author's list.
        var keys = new double[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            keys[i] = rows[i].Key ?? (i > 0 ? keys[i - 1] : rows.Select(x => x.Key).FirstOrDefault(x => x != null) - 0.5 ?? 1);
        }

        var result = new List<BuildStage>();
        (int Min, int? Max, int? Rank)? before = null;
        foreach (var row in rows.OrderBy(x => keys[x.Index]).ThenBy(x => x.Index))
        {
            var min = row.Min ?? GetGuessedStart(before, row.Name.Rank, row.Stage.Name);
            before = (min, row.Max, row.Name.Rank);
            result.Add(row.Stage with
            {
                Kind = row.Name.Kind == StageKind.Unknown && min >= 65 ? StageKind.Endgame : row.Name.Kind,
                MinLevel = min,
                MaxLevel = row.Max ?? 0,
                MinAct = row.Name.MinAct,
                MaxAct = row.Name.MaxAct,
                LevelsAreGuessed = row.Min == null,
            });
        }

        // No gaps: a stage lasts until the next one starts, whatever its name says. The first one starts at level 1, the author just didn't write the start.
        result[0] = result[0] with
        {
            MinLevel = 1,
        };
        for (var i = 0; i < result.Count; i++)
        {
            var next = result.Skip(i + 1).FirstOrDefault(x => x.MinLevel > result[i].MinLevel);
            result[i] = result[i] with
            {
                MaxLevel = next == null ? 100 : next.MinLevel - 1,
            };
        }

        return result;

        // Two stages with the same words, or one without any, are different ways to play from the same level on.
        static int GetGuessedStart((int Min, int? Max, int? Rank)? before, int? rank, string name)
        {
            if (before is not { } last) return 1;

            var isStep = NumberExpression().IsMatch(name);
            var next = last.Max is < 100 ? last.Max.Value + 1 : last.Min + (isStep ? 10 : 0);
            return Math.Min(98, rank == null || rank == last.Rank ? next : Math.Max(rank.Value, next));
        }
    }

    /// <summary>True for names such as "Step 1" and "Step 2".</summary>
    private static bool AreNumbered(IReadOnlyList<BuildStage> stages)
    {
        var numbers = stages.Select(x => NumberExpression().Match(x.Name)).Where(x => x.Success).Select(x => int.Parse(x.Value[^Math.Min(4, x.Length)..])).ToList();
        return numbers.Count == stages.Count && numbers.Zip(numbers.Skip(1)).All(x => x.First < x.Second);
    }

    private CampaignAct? GetAct(int number) => campaign.Acts.FirstOrDefault(x => x.Number == number);

    private BuildGuide WithClass(BuildGuide guide)
    {
        var ascendancy = gameData.FindAscendancy(guide.Ascendancy) ?? FindAscendancyByPassives(guide) ?? FindAscendancyInName(guide.Name);
        var className = ascendancy?.ClassName ?? gameData.FindClass(guide.ClassName)?.Name ?? gameData.Classes.FirstOrDefault(x => HasWord(guide.Name, x.Name))?.Name;
        return guide with
        {
            Ascendancy = ascendancy?.Name,
            ClassName = className,
        };
    }

    private AscendancyInfo? FindAscendancyByPassives(BuildGuide guide)
    {
        var name = guide.Stages.SelectMany(x => x.AscendancyPassives)
            .Select(x => gameData.FindPassive(x.NodeId)?.Ascendancy)
            .OfType<string>()
            .GroupBy(x => x)
            .MaxBy(x => x.Count())?.Key;
        return gameData.FindAscendancy(name);
    }

    private AscendancyInfo? FindAscendancyInName(string name) => gameData.Classes.SelectMany(x => x.Ascendancies).FirstOrDefault(x => HasWord(name, x.Name));

    private static bool HasWord(string text, string word) => $" {string.Join(' ', text.Split(' ', '-', '(', ')', '[', ']', ',', '/', '|', ':'))} ".Contains($" {word} ", StringComparison.OrdinalIgnoreCase);

    private BuildStage WithPassiveOrder(BuildStage stage, string? className)
    {
        var start = gameData.FindClass(className)?.StartNodeId ?? 0;
        var (passives, isGuessed) = Order(stage.Passives, start);
        return stage with
        {
            Passives = passives,
            PassiveOrderIsGuessed = isGuessed,
            AscendancyPassives = OrderAscendancy(stage.AscendancyPassives),
            OtherTrees = stage.OtherTrees.Select(tree => tree with
            {
                Passives = Order(tree.Passives, start).Passives,
                AscendancyPassives = OrderAscendancy(tree.AscendancyPassives),
            }).ToList(),
        };
    }

    /// <summary>Keeps the author's order when it can be followed, else makes one.</summary>
    private (IReadOnlyList<StagePassive> Passives, bool IsGuessed) Order(IReadOnlyList<StagePassive> passives, int start)
    {
        passives = passives.Where(x => gameData.FindPassive(x.NodeId)?.CostsPoint != false).DistinctBy(x => (x.NodeId, x.WeaponSet)).ToList();
        var shared = passives.Where(x => x.WeaponSet == 0).ToList();
        if (start == 0) start = FindStart(shared);

        var ids = shared.Select(x => x.NodeId).ToList();
        var isInOrder = PassiveRoute.IsInOrder(gameData, ids, start);
        var result = new List<StagePassive>();
        if (isInOrder)
        {
            result.AddRange(shared);
        }
        else
        {
            var goals = shared.Where(x => x.IsPriority).Select(x => x.NodeId);
            result.AddRange(PassiveRoute.Order(gameData, ids, [start], goals).Select(id => shared.First(x => x.NodeId == id)));
        }

        foreach (var set in passives.Where(x => x.WeaponSet > 0).GroupBy(x => x.WeaponSet).OrderBy(x => x.Key))
        {
            var own = set.ToList();
            var goals = own.Where(x => x.IsPriority).Select(x => x.NodeId);
            result.AddRange(PassiveRoute.Order(gameData, own.Select(x => x.NodeId), ids.Append(start), goals).Select(id => own.First(x => x.NodeId == id)));
        }

        return (result, !isInOrder && shared.Count > 0);
    }

    private IReadOnlyList<StagePassive> OrderAscendancy(IReadOnlyList<StagePassive> passives)
    {
        passives = passives.DistinctBy(x => x.NodeId).ToList();
        var starts = passives.Select(x => gameData.FindPassive(x.NodeId)?.Ascendancy).OfType<string>().Distinct().Select(x => gameData.FindAscendancy(x)?.StartNodeId ?? 0).Where(x => x > 0).ToList();
        var ids = passives.Where(x => !starts.Contains(x.NodeId)).Select(x => x.NodeId).ToList();
        if (starts.Count == 0 || PassiveRoute.IsInOrder(gameData, ids, starts[0])) return passives.Where(x => ids.Contains(x.NodeId)).ToList();

        return PassiveRoute.Order(gameData, ids, starts, passives.Where(x => x.IsPriority).Select(x => x.NodeId)).Select(id => passives.First(x => x.NodeId == id)).ToList();
    }

    /// <summary>The class start next to the passives, for guides that don't say the class.</summary>
    private int FindStart(IReadOnlyList<StagePassive> passives)
    {
        var ids = passives.Select(x => x.NodeId).ToHashSet();
        return gameData.Classes.Select(x => x.StartNodeId).Distinct().MaxBy(x => gameData.FindPassive(x)?.Connections.Count(ids.Contains) ?? 0);
    }

    /// <summary>
    /// Works out the weapon set of skills when the guide doesn't say it: a skill that only works with the weapons of one set is used with that one,
    /// and the game changes to it on its own.
    /// </summary>
    private BuildStage WithWeaponSets(BuildStage stage)
    {
        if (stage.Skills.Any(x => x.WeaponSets != WeaponSets.None)) return stage;

        var sets = new[] { (Set: WeaponSets.Set1, Main: GearSlot.Weapon1, Off: GearSlot.Offhand1), (Set: WeaponSets.Set2, Main: GearSlot.Weapon2, Off: GearSlot.Offhand2), (Set: WeaponSets.Set3, Main: GearSlot.Weapon3, Off: GearSlot.Offhand3) }
            .Select(x => (x.Set, Main: GetItemClass(stage, x.Main), Off: GetItemClass(stage, x.Off)))
            .Where(x => x.Main != null || x.Off != null)
            .ToList();
        if (sets.Count < 2) return stage;

        return stage with
        {
            Skills = stage.Skills.Select(skill =>
            {
                if (gameData.FindGem(skill.GemId) is not { Weapons.Count: > 0 } gem) return skill;

                var fits = sets.Select(x => (x.Set, Fits: WeaponFit.Fits(gem, x.Main, x.Off))).ToList();
                return fits.Count(x => x.Fits == true) == 1 && fits.All(x => x.Fits != null)
                    ? skill with
                    {
                        WeaponSets = fits.First(x => x.Fits == true).Set,
                    }
                    : skill;
            }).ToList(),
        };
    }

    private static string? GetItemClass(BuildStage stage, GearSlot slot) => stage.GetGear(slot).Select(x => x.ItemClass).FirstOrDefault(x => !string.IsNullOrEmpty(x));

    /// <summary>Skills are used from the start of the stage, or from the level the gem needs.</summary>
    private BuildStage WithSkillLevels(BuildStage stage) => stage with
    {
        Skills = stage.Skills.Select(skill => skill with
        {
            FromLevel = GetFrom(skill.GemId, skill.FromLevel, stage),
            Supports = skill.Supports.Select(support => support with
            {
                FromLevel = GetFrom(support.GemId, support.FromLevel, stage),
            }).ToList(),
        }).ToList(),
    };

    private int GetFrom(string? gemId, int? given, BuildStage stage)
    {
        var first = gemId != null && gameData.FindGem(gemId) is { } gem && gem.Kind != GemKind.Granted ? gameData.GetFirstLevel(gem) : 1;
        return Math.Max(given ?? stage.MinLevel, first);
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberExpression();
}
