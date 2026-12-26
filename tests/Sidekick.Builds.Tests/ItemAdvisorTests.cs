using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Xunit;

namespace Sidekick.Builds.Tests;

public class ItemAdvisorTests
{
    private const string Ring = """
        Item Class: Rings
        Rarity: Rare
        Corpse Loop
        Ruby Ring
        --------
        Requires: Level 24
        --------
        Item Level: 30
        --------
        +27% to Fire Resistance (implicit)
        --------
        +44 to maximum Life
        +31% to Cold Resistance
        Adds 3 to 5 Lightning Damage to Attacks
        """;

    private const string PoorRing = """
        Item Class: Rings
        Rarity: Magic
        Iron Ring of the Fox
        --------
        Item Level: 5
        --------
        Adds 1 to 4 Physical Damage to Attacks (implicit)
        --------
        +6 to Dexterity
        """;

    private const string Bow = """
        Item Class: Bows
        Rarity: Rare
        Brood Fletch
        Recurve Bow
        --------
        Physical Damage: 20-40 (augmented)
        Lightning Damage: 1-49 (augmented)
        Critical Hit Chance: 5.00%
        Attacks per Second: 1.20
        --------
        Requires: Level 16, 48 Dex
        --------
        Sockets: S S
        --------
        Item Level: 20
        --------
        73% increased Physical Damage
        Adds 1 to 49 Lightning Damage
        10% increased Attack Speed
        """;

    private const string WeakBow = """
        Item Class: Bows
        Rarity: Normal
        Shortbow
        --------
        Physical Damage: 7-13
        Critical Hit Chance: 5.00%
        Attacks per Second: 1.25
        --------
        Item Level: 6
        """;

    private const string Crossbow = """
        Item Class: Crossbows
        Rarity: Rare
        Grim Mark
        Tense Crossbow
        --------
        Physical Damage: 20-60
        Attacks per Second: 1.60
        --------
        Requires: Level 4, 10 Str, 10 Dex
        --------
        Item Level: 20
        --------
        20% increased Physical Damage
        """;

    private const string UncutSkillGem = """
        Item Class: Uncut Skill Gems
        Rarity: Currency
        Uncut Skill Gem (Level 9)
        --------
        Creates a Skill Gem or Level an existing gem to level 9
        --------
        Right Click to engrave a Skill Gem.
        """;

    private static readonly BuildGameData GameData = new();

    private readonly ItemAdvisor advisor = new(GameData);

    [Theory]
    [InlineData("Adds # to # Lightning Damage", "Lightning Damage")]
    [InlineData("#% increased Attack Speed", "Attack Speed")]
    [InlineData("+(80-99) to maximum Life", "Life")]
    [InlineData("+2 to Level of all Projectile Skills", "+2 to Level of all Projectile Skills")]
    public void StatsAreShortToRead(string stat, string expected) => Assert.Equal(expected, StatName.Get(stat));

    [Fact]
    public void ReadsARing()
    {
        var item = advisor.Parse(Ring)!;

        Assert.Equal("Rings", item.ItemClass);
        Assert.Equal("Corpse Loop", item.Name);
        Assert.Equal("Ruby Ring", item.BaseType);
        Assert.Equal(24, item.RequiredLevel);
        Assert.Equal(44, item.Numbers.Life);
        Assert.Equal(27, item.Numbers.FireResistance);
        Assert.Equal(31, item.Numbers.ColdResistance);
        Assert.Equal("+27% to Fire Resistance", item.Stats[0]);
    }

    [Fact]
    public void ReadsAWeapon()
    {
        var item = advisor.Parse(Bow)!;

        Assert.Equal(66, item.Numbers.DamagePerSecond);
        Assert.Equal(2, item.Sockets);
        Assert.Equal(16, item.RequiredLevel);
        Assert.Equal(new AttributeValues(0, 48, 0), item.RequiredAttributes);
    }

    [Fact]
    public void ReadsOldRequirementsAndDetailedStats()
    {
        var item = advisor.Parse("""
            Item Class: Boots
            Rarity: Rare
            Doom Stride
            Rawhide Boots
            --------
            Evasion Rating: 1,029 (augmented)
            --------
            Requirements:
            Level: 72
            Dex: 125 (augmented)
            --------
            Item Level: 76
            --------
            { Prefix Modifier "Cheetah's" (Tier: 1) — Speed }
            30(30-35)% increased Movement Speed
            { Suffix Modifier "of the Rainbow" (Tier: 1) }
            +15(12-18)% to all Elemental Resistances
            """)!;

        Assert.Equal(72, item.RequiredLevel);
        Assert.Equal(125, item.RequiredAttributes.Dexterity);
        Assert.Equal(1029, item.Numbers.Evasion);
        Assert.Equal(30, item.Numbers.MovementSpeed);
        Assert.Equal(15, item.Numbers.LightningResistance);
        Assert.Equal(2, item.Stats.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://mobalytics.gg/poe-2/builds/something")]
    [InlineData("just: some\ntext: with\n--------\nlines")]
    public void IgnoresOtherTexts(string? text) => Assert.Equal(VerdictKind.NotAnItem, advisor.Evaluate(text, CreateGuide(), CreateCharacter()).Kind);

    [Theory]
    [InlineData("+# to maximum Life", "+44 to maximum Life", true)]
    [InlineData("Life", "+44 to maximum Life", true)]
    [InlineData("Life", "2.1 Life Regeneration per second", false)]
    [InlineData("Movement speed", "25% increased Movement Speed", true)]
    [InlineData("Fire res", "+27% to Fire Resistance", true)]
    [InlineData("Resistances", "+27% to Chaos Resistance", true)]
    [InlineData("Elemental Resistances", "+27% to Chaos Resistance", false)]
    [InlineData("+#% to Cold Resistance", "+12% to all Elemental Resistances", true)]
    [InlineData("+#% to Fire Resistance", "+27% to Cold Resistance", false)]
    [InlineData("+#% to Fire Resistance", "+3% to Maximum Fire Resistance", false)]
    [InlineData("Crit chance", "30% increased Critical Hit Chance", true)]
    [InlineData("Crit chance", "+20% to Critical Damage Bonus", false)]
    [InlineData("#% increased Attack Speed", "10% reduced Attack Speed", false)]
    [InlineData("+# to Dexterity", "+12 to Strength and Dexterity", true)]
    [InlineData("+# to Dexterity", "+12 to all Attributes", true)]
    [InlineData("+# to Dexterity", "+12 to Strength", false)]
    [InlineData("Adds # to # Lightning Damage", "40% increased Lightning Damage", false)]
    [InlineData("+# to Level of all Projectile Skills", "+3 to Level of all Projectile Skills", true)]
    [InlineData("+# to Level of all Projectile Skills", "+3 to Level of all Spell Skills", false)]
    [InlineData("+# to Level of all Projectile Skills", "20% increased Projectile Speed", false)]
    public void ComparesStats(string wanted, string line, bool isMatch) => Assert.Equal(isMatch, new StatText(wanted).IsGivenBy(new StatText(line)));

    [Fact]
    public void PraisesAGoodRing()
    {
        var character = CreateCharacter() with
        {
            Equipment = new Dictionary<GearSlot, string> { [GearSlot.Ring1] = Ring.Replace("Corpse", "Other"), [GearSlot.Ring2] = PoorRing },
        };

        var verdict = advisor.Evaluate(Ring, CreateGuide(), character);

        // It is no better than the ring on the left hand, but much better than the one on the right.
        Assert.Equal(GearSlot.Ring2, verdict.Best!.Slot);
        Assert.True(verdict.Best.IsUpgrade);
        Assert.True(verdict.Kind is VerdictKind.Good or VerdictKind.Perfect);
        Assert.Contains("+44 life", verdict.Best.Differences);
        Assert.Empty(verdict.Problems);
    }

    [Fact]
    public void KnowsTheWornItem()
    {
        var character = CreateCharacter() with
        {
            Equipment = new Dictionary<GearSlot, string> { [GearSlot.Ring1] = Ring },
        };

        Assert.Contains("You wear this", advisor.Evaluate(Ring, CreateGuide(), character).Summary);
    }

    [Fact]
    public void JudgesBothWeaponSets()
    {
        var bow = advisor.Evaluate(Bow, CreateGuide(), CreateCharacter());
        var crossbow = advisor.Evaluate(Crossbow, CreateGuide(), CreateCharacter());

        Assert.Equal([GearSlot.Weapon1], bow.Slots.Select(x => x.Slot));
        Assert.Equal([GearSlot.Weapon2], crossbow.Slots.Select(x => x.Slot));
    }

    [Fact]
    public void MoreDamageIsBetter()
    {
        var character = CreateCharacter() with
        {
            Equipment = new Dictionary<GearSlot, string> { [GearSlot.Weapon1] = Bow },
        };

        var verdict = advisor.Evaluate(WeakBow, CreateGuide(), character);

        Assert.False(verdict.Best!.IsUpgrade);
        Assert.Equal(VerdictKind.Weak, verdict.Kind);
    }

    [Fact]
    public void RefusesOtherWeapons()
    {
        var verdict = advisor.Evaluate(Bow.Replace("Item Class: Bows", "Item Class: Staves").Replace("Recurve Bow", "Ashen Staff"), CreateGuide(), CreateCharacter());

        Assert.Equal(VerdictKind.NotForBuild, verdict.Kind);
        Assert.Equal("Your build doesn't use staves", verdict.Summary);
    }

    [Fact]
    public void KeepsTheUniqueForLater()
    {
        var verdict = advisor.Evaluate("""
            Item Class: Helmets
            Rarity: Unique
            Goldrim
            Felt Cap
            --------
            Item Level: 20
            --------
            +33% to all Elemental Resistances
            """, CreateGuide(), CreateCharacter());

        Assert.Equal("Keep it for Endgame: it is the build's unique", verdict.KeepForLater);
    }

    [Fact]
    public void WarnsWhenItCantBeUsedYet()
    {
        var verdict = advisor.Evaluate(Bow, CreateGuide(), CreateCharacter() with { Level = 10, Attributes = new AttributeValues(10, 30, 10) });

        Assert.Equal(["Needs level 16, you are 10", "You need 18 Dex more for it"], verdict.Problems);
    }

    [Fact]
    public void TellsWhatToCutFromAnUncutGem()
    {
        var lightningArrow = GameData.FindGem("Lightning Arrow")!;

        var first = advisor.Evaluate(UncutSkillGem, CreateGuide(), CreateCharacter());
        var second = advisor.Evaluate(UncutSkillGem, CreateGuide(), CreateCharacter() with { Gems = new Dictionary<string, int> { [lightningArrow.Id] = 5 } });

        Assert.Equal("Cut Lightning Arrow from it", first.Summary);
        Assert.Equal("Raise Lightning Arrow from level 5 to 9 with it", second.Summary);
    }

    [Theory]
    [InlineData("Pierce I", "Put it into Lightning Arrow")]
    [InlineData("Pierce II", "Put it into Lightning Arrow, it is another version of Pierce I")]
    public void KnowsWhereASupportGoes(string name, string expected)
    {
        var verdict = advisor.Evaluate($"""
            Item Class: Support Gems
            Rarity: Gem
            {name}
            --------
            Support, Attack, Projectile
            """, CreateGuide(), CreateCharacter());

        Assert.Equal(expected, verdict.Summary);
        Assert.Equal(VerdictKind.Perfect, verdict.Kind);
    }

    [Fact]
    public void MakesAShortShopSearch()
    {
        var text = ShopSearch.Create([
            new StageItem { Slot = GearSlot.Boots, Stats = [Want("Movement Speed"), Want("+# to maximum Life"), Want("Resistances")] },
            new StageItem { Slot = GearSlot.Ring1, Stats = [Want("+#% to Cold Resistance"), Want("+# to maximum Life"), Want("Spell Damage"), Want("#% increased Cast Speed")] },
        ])!;

        Assert.StartsWith("\"ent sp|cold res|um life|", text);
        Assert.True(text.Length <= 50);
    }

    [Fact]
    public void HasNoOpinionAboutCurrency() => Assert.Equal(VerdictKind.NotAnItem, advisor.Evaluate("""
        Item Class: Stackable Currency
        Rarity: Currency
        Exalted Orb
        --------
        Stack Size: 2/20
        """, CreateGuide(), CreateCharacter()).Kind);

    internal static CharacterState CreateCharacter() => new()
    {
        Id = "test",
        Name = "Test",
        ClassName = "Ranger",
        Level = 27,
    };

    internal static BuildGuide CreateGuide() => new()
    {
        Id = "guide",
        Name = "Lightning Arrow: Deadeye",
        Author = "Someone",
        Url = "https://mobalytics.gg/poe-2/builds/test",
        ClassName = "Ranger",
        Ascendancy = "Deadeye",
        Stages =
        [
            new BuildStage
            {
                Id = "leveling",
                Name = "Act 2",
                MinLevel = 1,
                MaxLevel = 64,
                Skills =
                [
                    new StageSkill
                    {
                        GemId = GameData.FindGem("Lightning Arrow")!.Id,
                        Name = "Lightning Arrow",
                        WeaponSets = WeaponSets.Set1,
                        Note = "Shoot <from> {far} away",
                        Supports = [new StageSupport { GemId = GameData.FindGem("Pierce I")!.Id, Name = "Pierce I" }],
                    },
                ],
                Gear =
                [
                    new StageItem { Slot = GearSlot.Weapon1, ItemClass = "Bows", Stats = [Want("#% increased Physical Damage"), Want("#% increased Attack Speed")] },
                    new StageItem { Slot = GearSlot.Weapon2, BaseType = "Tense Crossbow" },
                    new StageItem { Slot = GearSlot.Ring1, Stats = [Want("+# to maximum Life"), Want("Elemental Resistances"), Want("Mana")] },
                ],
            },
            new BuildStage
            {
                Id = "endgame",
                Name = "Endgame",
                MinLevel = 65,
                Gear = [new StageItem { Slot = GearSlot.Helmet, UniqueName = "Goldrim", BaseType = "Felt Cap" }],
            },
        ],
    };

    private static WantedStat Want(string text) => new()
    {
        Text = text,
    };
}
