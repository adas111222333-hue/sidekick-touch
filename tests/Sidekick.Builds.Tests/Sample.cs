using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Tests;

/// <summary>
/// A made-up guide for a Duelist with real gems and passives. It uses both weapon sets, three persistent skills and an ascendancy.
/// </summary>
internal static class Sample
{
    public const int WeaponSetCount = 6;

    public static BuildGameData GameData => Fakes.GameData;

    public static BuildAdvisor Advisor { get; } = new(Fakes.GameData, Fakes.Campaign, new ItemAdvisor(Fakes.GameData));

    /// <summary>Passives around the class start in the order they can be taken, the closest first.</summary>
    public static IReadOnlyList<int> Nearest { get; } = GetNearest("Duelist", 140);

    public static BuildGuide Guide { get; } = CreateGuide();

    public static CharacterState Character(int level, int act = 0) => new()
    {
        Id = "testduelist",
        Name = "TestDuelist",
        ClassName = "Duelist",
        Level = level,
        HighestAct = act,
        GuideId = Guide.Id,
    };

    public static BuildAdvice GetAdvice(CharacterState character, BuildGuide? guide = null) => Advisor.GetAdvice(guide ?? Guide, character);

    public static StageSkill Skill(string name, WeaponSets sets, params string[] supports)
    {
        var gem = GameData.FindGem(name) ?? throw new InvalidOperationException(name);
        return new StageSkill
        {
            GemId = gem.Id,
            Name = gem.Name,
            Kind = gem.Kind,
            WeaponSets = sets,
            Supports = supports.Select(x => new StageSupport
            {
                GemId = GameData.FindGem(x)?.Id ?? throw new InvalidOperationException(x),
                Name = x,
            }).ToList(),
        };
    }

    public static bool IsConnected(IEnumerable<int> order, IEnumerable<int> taken)
    {
        var reached = taken.ToHashSet();
        foreach (var id in order)
        {
            if (!GameData.FindPassive(id)!.Connections.Any(reached.Contains)) return false;

            reached.Add(id);
        }

        return true;
    }

    public static int GetStart(string className) => GameData.FindClass(className)!.StartNodeId;

    private static List<int> GetNearest(string className, int count)
    {
        var start = GetStart(className);
        var result = new List<int>();
        var seen = new HashSet<int> { start };
        var queue = new Queue<int>([start]);
        while (queue.Count > 0 && result.Count < count)
        {
            foreach (var next in GameData.FindPassive(queue.Dequeue())!.Connections.Select(x => GameData.FindPassive(x)!).Where(x => x is { IsAscendancy: false, CostsPoint: true }))
            {
                if (!seen.Add(next.Id)) continue;

                result.Add(next.Id);
                queue.Enqueue(next.Id);
            }
        }

        return result.Take(count).ToList();
    }

    private static BuildGuide CreateGuide()
    {
        var main = Nearest.Take(100).ToList();
        var others = Nearest.Skip(100).Where(x => GameData.FindPassive(x)!.Connections.Any(main.Contains)).Take(2 * WeaponSetCount).ToList();
        var passives = main.Select(x => new StagePassive { NodeId = x })
            .Concat(others.Select((x, i) => new StagePassive { NodeId = x, WeaponSet = i % 2 + 1 }))
            .ToList();
        var ascendancy = GameData.FindAscendancy("Knight")!;
        var ascendancyPassives = GameData.Passives.Values.Where(x => x.Ascendancy == ascendancy.Name && x.CostsPoint && x.Connections.Contains(ascendancy.StartNodeId)).Take(2).ToList();
        return new BuildGuide
        {
            Id = "sample",
            Name = "Sample",
            ClassName = "Duelist",
            Ascendancy = ascendancy.Name,
            Stages =
            [
                new BuildStage
                {
                    Id = "early",
                    Name = "Leveling",
                    MinLevel = 1,
                    MaxLevel = 29,
                    Passives = passives.Where(x => x.WeaponSet == 0).Take(30).ToList(),
                    Skills =
                    [
                        Skill("Earthquake", WeaponSets.None, "Heft"),
                        Skill("War Banner", WeaponSets.None),
                    ],
                },
                new BuildStage
                {
                    Id = "main",
                    Name = "Endgame",
                    MinLevel = 30,
                    MaxLevel = 100,
                    Passives = passives,
                    AscendancyPassives = ascendancyPassives.Select(x => new StagePassive { NodeId = x.Id }).ToList(),
                    Skills =
                    [
                        Skill("Sunder", WeaponSets.Set1, "Heavy Swing", "Heft", "Aftershock II"),
                        Skill("Infernal Cry", WeaponSets.Set2, "Raging Cry"),
                        Skill("War Banner", WeaponSets.None),
                        Skill("Berserk", WeaponSets.Set1),
                        Skill("Eternal Rage", WeaponSets.None),
                    ],
                },
            ],
        };
    }
}
