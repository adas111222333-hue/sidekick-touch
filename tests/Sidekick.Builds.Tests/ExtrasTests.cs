using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

/// <summary>
/// Runes, anoints, uniques and orbs on a planned character. They do nothing without the engine, see <see cref="EngineFixture"/>.
/// </summary>
public class ExtrasTests
{
    private const string Amulet = """
        Item Class: Amulets
        Rarity: Rare
        Doom Locket
        Stellar Amulet
        --------
        Item Level: 80
        --------
        +120 to maximum Life
        +30% to Fire Resistance
        """;

    private const string Helmet = """
        Item Class: Helmets
        Rarity: Rare
        Doom Crown
        Felt Cap
        --------
        Sockets: S S
        --------
        Item Level: 80
        --------
        +100 to maximum Life
        """;

    private static readonly PlannedCharacter Shadow = new() { Key = "shadow", ClassName = "Shadow", Ascendancy = "Infiltrator", Level = 80, Stage = PlannedGuides.Daggers, MainSkill = "Viper Strike" };

    private static Outfit Dressed => new(Shadow, new Dictionary<GearSlot, string>(PlannedGear.Daggers) { [GearSlot.Amulet] = Amulet, [GearSlot.Helmet] = Helmet });

    [Fact]
    public async Task RunesGoIntoEmptySockets()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var places = await fixture.Engine.GetSocketsAsync(Dressed, ["Lesser Desert Rune", "Lesser Iron Rune"]);

        var place = Assert.Single(places!, x => x.Slot == GearSlot.Helmet);
        Assert.Equal(2, place.Empty);
        var desert = Assert.Single(place.Runes, x => x.Name == "Lesser Desert Rune");
        Assert.True(desert.Numbers!.FireTotal > place.Numbers.FireTotal);
        Assert.Contains("Fire Resistance", desert.Text);
    }

    [Fact]
    public async Task AnointsAreTriedOneByOne()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var all = (await fixture.Engine.ListAnointsAsync(Dressed))!;
        Assert.Null(all.Current);
        Assert.True(all.All.Count > 300);
        Assert.All(all.All, x => Assert.Equal(3, x.Needs.Count));

        var names = all.All.Where(x => x.Text.Contains("increased Physical Damage")).Take(5).Select(x => x.Name).ToList();
        var tried = (await fixture.Engine.TryAnointsAsync(Dressed, names))!;
        Assert.All(names, name => Assert.Contains(tried.All, x => x.Name == name && x.Numbers != null));
        Assert.Contains(tried.All, x => x.Numbers!.Damage > tried.Without!.Damage);
    }

    [Fact]
    public async Task UniquesAreWorn()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var tried = (await fixture.Engine.TryUniquesAsync(Dressed, [GearSlot.Belt], ["Headhunter", "Mageblood"]))!;

        Assert.Equal(["Headhunter", "Mageblood"], tried.Select(x => x.Name).Order());
        Assert.All(tried, x => Assert.Equal(GearSlot.Belt, x.Slot));
        Assert.All(tried, x => Assert.True(x.Lines.Count > 1 && x.Numbers.HitPool > 0));
    }

    [Fact]
    public async Task AnItemWithRoomCanGetMore()
    {
        using var fixture = EngineFixture.Create();
        if (fixture == null) return;

        var options = (await fixture.Engine.GetCraftAsync(Dressed, GearSlot.Amulet))!;

        Assert.Equal((2, 2), (options.OpenPrefixes, options.OpenSuffixes));
        Assert.True(options.Modifiers.Any(x => x.Text.Contains("maximum Life") && x.Change is { Worth: > 0 }) || options.Modifiers.Any(x => x.Text.Contains("Lightning Resistance") && x.Change is { Worth: > 0 }));
    }
}
