using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// One passive point can only be spent once, also when it could become a weapon set point.
/// </summary>
public class PassivePlanTests
{
    private const int BookPoints = 24;

    private static PassivesAdvice GetAdvice(int level, int main, int set1 = 0, int set2 = 0)
    {
        var sets = Sample.Guide.Stages[1].Passives;
        return Sample.GetAdvice(Sample.Character(level) with
        {
            ReachedEndgame = true,
            PassivesAreComplete = true,
            Passives = Sample.Nearest.Take(main).Select(x => (Id: x, Set: 0))
                .Concat(sets.Where(x => x.WeaponSet == 1).Take(set1).Select(x => (Id: x.NodeId, Set: 1)))
                .Concat(sets.Where(x => x.WeaponSet == 2).Take(set2).Select(x => (Id: x.NodeId, Set: 2)))
                .ToDictionary(x => x.Id, x => x.Set),
        }).Passives;
    }

    [Theory]
    [InlineData(40, 63)]
    [InlineData(40, 60)]
    [InlineData(60, 80)]
    [InlineData(78, 100)]
    [InlineData(90, 100)]
    public void NoPointIsPlannedTwice(int level, int main)
    {
        var advice = GetAdvice(level, main);

        Assert.Equal(level - 1 + BookPoints - main, advice.Open);
        Assert.True(advice.Now.Count(x => !x.IsFree) <= advice.Open);
        Assert.True(advice.Now.All(x => x.Reason == null));
        Assert.True(advice.Later.All(x => x.Reason != null));
    }

    [Fact]
    public void WithoutAPointNothingCanBeTaken()
    {
        // Everything went into the main tree, so there is nothing left for the weapon sets.
        var advice = GetAdvice(40, 63);

        Assert.Equal(0, advice.Open);
        Assert.Empty(advice.Now);
        Assert.Equal([0, 0], advice.FreeWeaponSet);
        Assert.Equal("Level 41", advice.Later[0].Reason);
        Assert.Equal("Level 42", advice.Later[1].Reason);
        Assert.Single(advice.Later.SelectMany(x => x.Passives).Where(x => x.State == AdviceState.Next).Select(x => x.Passive.WeaponSet).Distinct().Where(x => x is 0 or 1));
    }

    [Fact]
    public void OnePointPaysForBothSets()
    {
        // The main tree is full, and three points are left.
        var advice = GetAdvice(80, 100);

        Assert.Equal(3, advice.Open);
        Assert.Equal(3, advice.Now.Count);
        Assert.True(advice.Now.All(x => x is { IsForSets: true, IsFree: false, Passives.Count: 2 }));
        Assert.Equal([1, 2], advice.Now[0].Passives.Select(x => x.Passive.WeaponSet));
        Assert.Equal([3, 3], advice.FreeWeaponSet);
    }

    [Fact]
    public void TheOtherSetCostsNothing()
    {
        var advice = GetAdvice(83, 100, Sample.WeaponSetCount);

        Assert.Equal(0, advice.Open);
        Assert.Equal(Sample.WeaponSetCount, advice.Now.Count);
        Assert.True(advice.Now.All(x => x.IsFree && x.Passives.Single().Passive.WeaponSet == 2));
    }

    [Fact]
    public void PointsForTheMainTreeComeBeforeTheSets()
    {
        // 102 points, 90 of them spent and 6 for the sets.
        var advice = GetAdvice(79, 90);

        Assert.Equal(12, advice.Open);
        Assert.Equal(6, advice.Free);
        Assert.Equal(12, advice.Now.Count);
        Assert.True(advice.Now.Take(6).All(x => !x.IsForSets));
        Assert.True(advice.Now.Skip(6).All(x => x.IsForSets));
    }

    [Fact]
    public void MissingBooksAreNamed()
    {
        var sets = Sample.Guide.Stages[1].Passives.Where(x => x.WeaponSet == 0).Take(20).ToDictionary(x => x.NodeId, _ => 0);
        var advice = Sample.GetAdvice(Sample.Character(30, 1) with
        {
            PassivesAreComplete = true,
            Passives = sets,
        }).Passives;

        Assert.Equal(0, advice.WeaponSetPoints);
        Assert.DoesNotContain(advice.Now, x => x.IsForSets);
        Assert.Contains(advice.Later, x => x.IsForSets && x.Reason!.StartsWith("Weapon set points from ") && x.Reason.EndsWith("act 1"));
    }

    [Fact]
    public void PointsAreNeverLeftWhileTheTreeIsOpen()
    {
        // The passives of the sets hang on the last ones of the main tree, so all points go there first.
        for (var main = 40; main < 100; main += 7)
        {
            var advice = GetAdvice(60, main);

            Assert.Equal(advice.Open, advice.Now.Count(x => !x.IsFree));
        }
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(45, 4)]
    public void AGuessOnlyOffersOnePoint(int level, int act)
    {
        // Nobody knows what is taken, so at most the point of the last level is open.
        var advice = Sample.GetAdvice(Sample.Character(level, act)).Passives;

        Assert.False(advice.IsExact);
        Assert.Equal(1, advice.Open);
        Assert.Single(advice.Now);
    }

    [Fact]
    public void TheStepSaysBothSets()
    {
        var advice = Sample.GetAdvice(Sample.Character(80) with
        {
            ReachedEndgame = true,
            PassivesAreComplete = true,
            Passives = Sample.Nearest.Take(100).ToDictionary(x => x, _ => 0),
        });
        var step = advice.AllSteps.Single(x => x.Kind == StepKind.WeaponSetPassive);

        Assert.Equal("3 weapon set points", step.When);
        Assert.Equal(6, step.NodeIds.Count);
        Assert.Equal(3, step.NodeSets.Count(x => x == 1));
        Assert.Contains("Set I: ", step.Detail);
        Assert.Contains("Set II: ", step.Detail);
    }

    [Fact]
    public void GemsAreOneLine()
    {
        var steps = Sample.GetAdvice(Sample.Character(35, 3)).AllSteps;
        var groups = StepGroups.Create(steps);

        Assert.Equal(steps.Count(x => !x.IsDone), groups.Sum(x => x.Steps.Count));
        Assert.Contains(groups, x => x.Title.StartsWith("Cut ") && x.Steps.Count > 1);
        Assert.Equal(groups.Count, groups.Select(x => x.Id).Distinct().Count());
    }
}
