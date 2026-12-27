using System.Xml.Linq;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Import;
using Xunit;

namespace Sidekick.Builds.Tests;

public class EngineTests
{
    private static readonly CharacterNumbers Now = new() { Damage = 1000, HitPool = 4000, Life = 1500, Fire = 75 };

    private static CraftModifier Modifier(bool isPrefix, string group, int level, double damage) =>
        new(isPrefix, group, 1, level, group, new NumbersChange(Now, Now with { Damage = 1000 + damage }));

    private static readonly CraftOptions Options = new()
    {
        Prefixes = 1,
        Suffixes = 2,
        Modifiers = [Modifier(true, "a", 10, 200), Modifier(true, "b", 60, 0), Modifier(false, "c", 60, 100), Modifier(false, "d", 60, 0), Modifier(false, "e", 20, 0)],
    };

    [Fact]
    public void ChangeSaysWhatIsBetter()
    {
        var change = new NumbersChange(Now, Now with { Damage = 1100, HitPool = 3800 });

        Assert.Equal(10, change.Damage!.Value, 3);
        Assert.Equal(-5, change.Toughness, 3);
        Assert.True(change.IsBetter);
        Assert.Equal("+10% damage, -5% toughness", change.ShortSummary);
    }

    [Fact]
    public void ShortSummaryLeavesOutWhatStaysTheSame()
    {
        Assert.Equal("+10% damage", new NumbersChange(Now, Now with { Damage = 1100 }).ShortSummary);
        Assert.Equal("", new NumbersChange(Now, Now).ShortSummary);
    }

    [Fact]
    public void ChangeWithoutDamageOnlyKnowsToughness()
    {
        var nothing = Now with { Damage = 0 };

        Assert.Null(new NumbersChange(nothing, nothing with { HitPool = 4400 }).Damage);
    }

    [Fact]
    public void CraftWaysCountTheGoodModifiers()
    {
        var ways = CraftOdds.GetWays(Options, x => x.Change!.Worth > 0);

        var plain = Assert.Single(ways, x => x is { Orb: "Exalted Orb", Omen: null });
        Assert.Equal(2 / 5d, plain.Chance, 5);
        Assert.Equal(3, plain.Tries);

        // Modifiers below level 50 can't come from it.
        Assert.Equal(1 / 3d, Assert.Single(ways, x => x is { Orb: "Perfect Exalted Orb", Omen: null }).Chance, 5);

        // The only good prefix has a low level, so there is no such way for the best orb.
        Assert.DoesNotContain(ways, x => x is { Orb: "Perfect Exalted Orb", Omen: "Omen of Sinistral Exaltation" });
    }

    [Fact]
    public void FullItemsHaveNoWays() => Assert.Empty(CraftOdds.GetWays(Options with { Prefixes = 3, Suffixes = 3 }, _ => true));

    [Fact]
    public void CheapestWayCountsTheMisses()
    {
        var ways = CraftOdds.GetWays(Options, x => x.Change!.Worth > 0);
        var prices = new Dictionary<string, decimal> { ["Exalted Orb"] = 1, ["Perfect Exalted Orb"] = 10, ["Omen of Sinistral Exaltation"] = 9 };

        var best = CraftOdds.GetCheapest(ways, prices)!.Value;

        Assert.Equal("Exalted Orb", best.Way.Orb);
        Assert.Null(best.Way.Omen);
        Assert.Equal(1, best.Try);
        Assert.Equal(2.5m, best.Hit);
        Assert.Null(CraftOdds.GetCheapest(ways, new Dictionary<string, decimal>()));
    }

    [Fact]
    public void CodeSurvivesBothWays()
    {
        var root = XElement.Parse("<PathOfBuilding2><Build level=\"90\" className=\"Ranger\">Ä 💀</Build></PathOfBuilding2>");

        var code = PobCode.Encode(root);

        Assert.True(XNode.DeepEquals(root, PobCode.Decode(code)));
    }
}
