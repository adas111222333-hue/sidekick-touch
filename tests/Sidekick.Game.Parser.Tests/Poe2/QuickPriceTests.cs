using Sidekick.Game.Parser.Filters.Types;
using Sidekick.Game.Parser.Items;
using Sidekick.Game.Parser.Properties.Definitions;
using Sidekick.Game.Parser.QuickPrice;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
using Xunit;

namespace Sidekick.Game.Parser.Tests.Poe2;

[Collection(Collections.Poe2EnglishFixture)]
public class QuickPriceTests(Poe2EnglishFixture fixture)
{
    private const string Boots = """
        Item Class: Boots
        Rarity: Rare
        Doom Slippers
        Secured Leggings
        --------
        Evasion Rating: 215 (augmented)
        --------
        Requirements:
        Level: 65
        --------
        Item Level: 80
        --------
        30% increased Movement Speed
        +92 to maximum Life
        38% increased Evasion Rating
        +31% to Fire Resistance
        +28% to Cold Resistance
        12.4 Life Regeneration per second
        """;

    private const string Bow = """
        Item Class: Bows
        Rarity: Rare
        Brood Fletch
        Expert Composite Bow
        --------
        Quality: +14% (augmented)
        Physical Damage: 177-289 (augmented)
        Critical Hit Chance: 5.00%
        Attacks per Second: 1.20
        --------
        Requirements:
        Level: 72
        Dex: 125 (augmented)
        --------
        Item Level: 76
        --------
        73% increased Physical Damage
        Adds 24 to 37 Physical Damage
        35% reduced Attribute Requirements
        +3 to Level of all Projectile Skills
        Leeches 4.02% of Physical Damage as Mana
        """;

    [Fact]
    public async Task BootsAreAboutSpeedLifeAndResistances()
    {
        var (item, selection) = await SelectAsync(Boots);

        Assert.Equal("30% increased Movement Speed", selection.Picks[0].Filter.Text);
        Assert.Contains(selection.Picks, x => x.Filter is PseudoFilter { Stat.Id: "pseudo.pseudo_total_life", Min: 78 });
        Assert.Contains(selection.Picks, x => x.Filter is PseudoFilter { Stat.Id: "pseudo.pseudo_total_elemental_resistance", Min: 50 });
        Assert.Contains(selection.Picks, x => x.Filter is EvasionRatingFilter);

        // The regeneration is worth nothing, and the evasion is counted as the evasion of the boots.
        Assert.DoesNotContain(selection.Picks, x => x.Filter.Text.Contains("Regeneration") || x.Filter.Text.Contains("increased Evasion"));

        var query = GetQuery(item, selection);
        Assert.Null(query.Type);
        Assert.Equal("armour.boots", query.Filters.TypeFilters?.Filters.Category?.Option);
        Assert.Equal("rare", query.Filters.TypeFilters?.Filters.Rarity?.Option);
        Assert.Equal(3, query.Stats.Single(x => x.Type == StatType.And).Filters.Count);
    }

    [Fact]
    public async Task WeaponsAreAboutTheirDamagePerSecond()
    {
        var (item, selection) = await SelectAsync(Bow);

        Assert.IsType<PhysicalDpsFilter>(selection.Picks[0].Filter);
        Assert.Contains(selection.Picks, x => x.Filter.Text == "+3 to Level of all Projectile Skills");
        Assert.Equal(2, selection.Picks.Count);
        Assert.Equal("weapon.bow", GetQuery(item, selection).Filters.TypeFilters?.Filters.Category?.Option);
    }

    [Fact]
    public async Task LooseningDropsTheLeastImportantFirst()
    {
        var (item, selection) = await SelectAsync(Boots);
        var last = selection.Picks[^1];
        Assert.False(selection.IsLoose);

        Assert.True(selection.Loosen());
        Assert.True(selection.IsLoose);
        Assert.False(last.Filter.Checked);
        Assert.Equal(3, selection.Picks.Count);

        Assert.True(selection.Loosen());
        Assert.Equal(2, selection.Picks.Count);

        // Then the numbers get lower, and after that there is no point in asking for less.
        var life = selection.Picks.Select(x => x.Filter).OfType<PseudoFilter>().First();
        var minimum = life.Min;
        Assert.True(selection.Loosen());
        Assert.True(life.Min < minimum);
        Assert.False(selection.Loosen());
        Assert.NotEmpty(GetQuery(item, selection).Stats);
    }

    [Fact]
    public async Task OnlyRareItemsNeedAChoice()
    {
        var item = fixture.Parser.ParseItem("""
            Item Class: Staves
            Rarity: Magic
            Chalybeous Ashen Staff of the Augur
            --------
            Item Level: 60
            --------
            +148 to maximum Mana
            +20 to Intelligence
            """);
        Assert.True(QuickPriceSelector.CanSelect(item));
        Assert.Null(await fixture.QuickPrice.SelectAsync(item, await GetFiltersAsync(item)));
    }

    private async Task<(Item Item, QuickPriceSelection Selection)> SelectAsync(string text)
    {
        var item = fixture.Parser.ParseItem(text);
        Assert.True(QuickPriceSelector.IsNeeded(item));

        var selection = await fixture.QuickPrice.SelectAsync(item, await GetFiltersAsync(item));
        Assert.NotNull(selection);
        return (item, selection);
    }

    private async Task<List<TradeFilter>> GetFiltersAsync(Item item) => all = [.. await fixture.PropertyParser.GetFilters(item), .. await fixture.StatParser.GetFilters(item), .. await fixture.PseudoParser.GetFilters(item)];

    private List<TradeFilter> all = [];

    private Query GetQuery(Item item, QuickPriceSelection selection)
    {
        Assert.NotEmpty(selection.Picks);
        var query = new Query { Type = item.TradeItem?.Type };
        foreach (var filter in all)
        {
            filter.PrepareTradeRequest(query, item);
        }

        return query;
    }
}
