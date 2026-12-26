using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class PassivesTests
{
    private static PassivesAdvice GetAdvice(CharacterState character) => Sample.GetAdvice(character).Passives;

    private static CharacterState WithPassives(CharacterState character, int count) => character with
    {
        Passives = Sample.Nearest.Take(count).ToDictionary(x => x, _ => 0),
        PassivesAreComplete = true,
    };

    [Theory]
    [InlineData(5)]
    [InlineData(18)]
    [InlineData(45)]
    [InlineData(80)]
    public void TheNextPassivesAreConnected(int level)
    {
        var advice = GetAdvice(Sample.Character(level));
        var taken = advice.All.Where(x => x.State == AdviceState.Done).Select(x => x.Node.Id).Append(Sample.GetStart("Duelist"));

        Assert.NotEmpty(advice.Next);
        Assert.True(Sample.IsConnected(advice.Next.Select(x => x.Node.Id), taken));
    }

    [Fact]
    public void WithoutAnImportTheLastLevelIsStillOpen()
    {
        var advice = GetAdvice(Sample.Character(10));

        Assert.False(advice.IsExact);
        Assert.Equal(1, advice.Free);
        Assert.Equal(8, advice.Taken);
        Assert.Equal(Sample.Nearest[8], advice.Next[0].Node.Id);
        Assert.Equal(AdviceState.Next, advice.Next[0].State);
        Assert.Equal(AdviceState.Later, advice.Next[1].State);
    }

    [Fact]
    public void ATickedPassiveMovesTheListOn()
    {
        var character = Sample.Character(10);
        var first = GetAdvice(character).Next[0].Node.Id;

        var advice = GetAdvice(character with
        {
            Passives = new Dictionary<int, int>
            {
                [first] = 0,
            },
        });

        Assert.Equal(0, advice.Free);
        Assert.Equal(9, advice.Taken);
        Assert.Equal(Sample.Nearest[9], advice.Next[0].Node.Id);

        // The point of the next level is for this one.
        Assert.Equal(AdviceState.Next, advice.Next[0].State);
    }

    [Fact]
    public void AnImportMakesItExact()
    {
        var advice = GetAdvice(WithPassives(Sample.Character(20, 1), 12));

        Assert.True(advice.IsExact);
        Assert.Equal(12, advice.Taken);
        Assert.Equal(7, advice.Free);
        Assert.Equal(Sample.Nearest.Skip(12).Take(8), advice.Next.Select(x => x.Node.Id));
    }

    [Fact]
    public void WeaponSetPointsAreKeptForTheSets()
    {
        // 24 points in the endgame, but the guide only puts 6 in each set. The others are normal points.
        var advice = GetAdvice(WithPassives(Sample.Character(80) with { ReachedEndgame = true }, 90));

        Assert.Equal(24, advice.WeaponSetPoints);
        Assert.Equal(79 + 24 - Sample.WeaponSetCount - 90, advice.Free);
        Assert.Equal([Sample.WeaponSetCount, Sample.WeaponSetCount], advice.FreeWeaponSet);
        Assert.Contains(advice.NextWeaponSet, x => x.Passive.WeaponSet == 1);
        Assert.Contains(advice.NextWeaponSet, x => x.Passive.WeaponSet == 2);
    }

    [Fact]
    public void APointInBothSetsCostsOnlyOne()
    {
        var sets = Sample.Guide.Stages[1].Passives.Where(x => x.WeaponSet > 0).ToList();
        var character = WithPassives(Sample.Character(80) with { ReachedEndgame = true }, 90);
        var advice = GetAdvice(character with
        {
            Passives = character.Passives.Concat(sets.ToDictionary(x => x.NodeId, x => x.WeaponSet)).ToDictionary(x => x.Key, x => x.Value),
        });

        Assert.Equal(79 + 24 - Sample.WeaponSetCount - 90, advice.Free);
        Assert.Equal([0, 0], advice.FreeWeaponSet);
        Assert.Empty(advice.NextWeaponSet);
        Assert.Empty(advice.ToRefund);
    }

    [Fact]
    public void WrongPassivesAreGivenBack()
    {
        var wrong = Sample.GameData.Passives.Values.First(x => x is { CostsPoint: true, IsAscendancy: false } && Sample.Guide.Stages.All(stage => stage.Passives.All(p => p.NodeId != x.Id)));
        var character = WithPassives(Sample.Character(40, 4), 30);
        var advice = GetAdvice(character with
        {
            Passives = new Dictionary<int, int>(character.Passives)
            {
                [wrong.Id] = 0,
            },
        });

        Assert.Equal(wrong.Id, Assert.Single(advice.ToRefund).Node.Id);
        Assert.Equal(AdviceState.Remove, advice.ToRefund[0].State);
    }

    [Fact]
    public void LeftOverPointsGoToTheNextStage()
    {
        // The first stage has only 30 passives.
        var advice = GetAdvice(WithPassives(Sample.Character(29, 3), 30));

        Assert.True(advice.Free > 0);
        Assert.Equal(Sample.Nearest[30], advice.Next[0].Node.Id);
        Assert.Empty(advice.ToRefund);
    }

    [Fact]
    public void AscendancyPointsComeFromTrials()
    {
        var before = GetAdvice(Sample.Character(40, 4));
        var after = GetAdvice(Sample.Character(40, 4) with
        {
            TrialsDone = 1,
        });

        Assert.Equal(0, before.FreeAscendancy);
        Assert.Equal(2, after.FreeAscendancy);
        Assert.Equal(2, after.NextAscendancy.Count);
        Assert.All(after.NextAscendancy, x => Assert.Equal(AdviceState.Next, x.State));
    }

    [Fact]
    public void TheTreeIsReadyToDraw()
    {
        var advice = GetAdvice(Sample.Character(40, 4));
        var graph = advice.Graph;
        var ids = graph.Nodes.Select(x => x.Node.Id).ToHashSet();

        Assert.Equal(ids.Count, graph.Nodes.Count);
        Assert.True(graph.Edges.All(x => ids.Contains(x.From) && ids.Contains(x.To)));
        Assert.Equal(1, graph.Nodes.Single(x => x.Node.Id == advice.Next[0].Node.Id).Order);
        Assert.Contains(graph.Nodes, x => x.State == AdviceState.Outside);
        Assert.Contains(graph.Nodes, x => x.State == AdviceState.Done);
        Assert.InRange(graph.FocusX, graph.MinX, graph.MaxX);
        Assert.InRange(graph.FocusY, graph.MinY, graph.MaxY);
        Assert.NotEmpty(advice.AscendancyGraph.Edges);
        Assert.True(advice.AscendancyGraph.Nodes.All(x => x.Node.Ascendancy == Sample.Guide.Ascendancy));
    }

    [Fact]
    public void TheWholeTreeOfAStageCanBeDrawn()
    {
        var stage = Sample.Guide.Stages[1];
        var graph = Sample.Advisor.GetFullGraph(Sample.Guide, stage, Sample.Character(10));

        Assert.True(stage.Passives.All(x => graph.Nodes.Any(node => node.Node.Id == x.NodeId)));
        Assert.Equal([1, 2], graph.Nodes.Select(x => x.WeaponSet).Where(x => x > 0).Distinct().Order());

        // Each passive hangs on another one, up to the class start.
        Assert.True(graph.Nodes.All(x => graph.Edges.Any(edge => edge.From == x.Node.Id || edge.To == x.Node.Id)));
    }

    [Fact]
    public void PassivesThatAreGoneDontBreakAGuide()
    {
        var stage = Sample.Guide.Stages[0] with
        {
            Passives = [new StagePassive { NodeId = 1 }, .. Sample.Guide.Stages[0].Passives],
        };
        var advice = Sample.GetAdvice(Sample.Character(5), Sample.Guide with
        {
            Stages = [stage],
        });

        Assert.DoesNotContain(advice.Passives.All, x => x.Node.Id == 1);
        Assert.NotEmpty(advice.NextSteps);
    }

    [Fact]
    public void TheAuthorsPickIsShown()
    {
        var attribute = Sample.Nearest.Select(x => Sample.GameData.FindPassive(x)!).First(x => x.Stats.Any(stat => stat.EndsWith("any Attribute")));
        var stage = Sample.Guide.Stages[0] with
        {
            Passives = Sample.Guide.Stages[0].Passives.Select(x => x.NodeId != attribute.Id ? x : x with
            {
                Attribute = GameAttribute.Dexterity,
            }).ToList(),
        };
        var place = Sample.Nearest.ToList().IndexOf(attribute.Id);
        var advice = Sample.GetAdvice(WithPassives(Sample.Character(place + 2), place), Sample.Guide with
        {
            Stages = [stage],
        });

        Assert.Equal("Take Attribute (Dexterity)", advice.NextSteps.Single(x => x.Kind == StepKind.Passive).Title);
    }
}
