using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Authentication;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Builds;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Settings;
using Sidekick.Game;
using Sidekick.Game.Enums;
using Sidekick.Game.ItemClasses;
using Sidekick.Game.Parser;
using Sidekick.Game.Parser.Filters.Definitions;
using Sidekick.Game.Parser.Stats;
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;
using Sidekick.Game.Stats;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Looks on the trade site for something better than what is worn in a slot, by the stats the followed build wants there.
/// </summary>
/// <param name="session">The followed build and the character.</param>
/// <param name="gameData">The bases and uniques of the game.</param>
/// <param name="statParser">Knows the ids of stats on the trade site.</param>
/// <param name="tradeService">The trade site.</param>
/// <param name="authenticationService">Knows whether the player signed in there.</param>
/// <param name="settingsService">The settings.</param>
/// <param name="logger">The logger.</param>
public sealed partial class UpgradeFinder
(
    IBuildSession session,
    IBuildGameData gameData,
    StatParser statParser,
    IItemTradeService tradeService,
    IAuthenticationService authenticationService,
    ISettingsService settingsService,
    ILogger<UpgradeFinder> logger
)
{
    /// <summary>
    /// The trade site gives out ten items at a time.
    /// </summary>
    private const int PageSize = 10;

    private const int MostOffers = 20;

    /// <summary>
    /// Without signing in, the search asks for less when there are fewer items than this.
    /// </summary>
    private const int EnoughItems = 3;

    /// <summary>
    /// With more items than this, the cheapest ones are far from the best the budget can buy.
    /// </summary>
    private const int ManyItems = 40;

    private const int MostStats = 6;

    /// <summary>
    /// How much of what a good item has a stat needs to count.
    /// </summary>
    private const double UsualShare = 0.6;

    private const double HighShare = 0.9;

    private const double LowShare = 0.4;

    /// <summary>
    /// How much less each following stat of a guide counts. The build helper rates items the same way.
    /// </summary>
    private const double WeightStep = 0.15;

    private const double RequiredWeight = 1.5;

    private static readonly Dictionary<string, ItemClass> ItemClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Rings"] = ItemClass.Ring,
        ["Amulets"] = ItemClass.Amulet,
        ["Belts"] = ItemClass.Belt,
        ["Helmets"] = ItemClass.Helmet,
        ["Body Armours"] = ItemClass.BodyArmour,
        ["Gloves"] = ItemClass.Gloves,
        ["Boots"] = ItemClass.Boots,
        ["Quivers"] = ItemClass.Quiver,
        ["Shields"] = ItemClass.Shield,
        ["Bucklers"] = ItemClass.Buckler,
        ["Foci"] = ItemClass.Focus,
        ["Bows"] = ItemClass.Bow,
        ["Crossbows"] = ItemClass.Crossbow,
        ["Claws"] = ItemClass.Claw,
        ["Daggers"] = ItemClass.Dagger,
        ["Flails"] = ItemClass.Flail,
        ["Sceptres"] = ItemClass.Sceptre,
        ["Spears"] = ItemClass.Spear,
        ["Staves"] = ItemClass.Staff,
        ["Quarterstaves"] = ItemClass.Warstaff,
        ["Talismans"] = ItemClass.Talisman,
        ["Wands"] = ItemClass.Wand,
        ["One Hand Axes"] = ItemClass.OneHandAxe,
        ["One Hand Maces"] = ItemClass.OneHandMace,
        ["One Hand Swords"] = ItemClass.OneHandSword,
        ["Two Hand Axes"] = ItemClass.TwoHandAxe,
        ["Two Hand Maces"] = ItemClass.TwoHandMace,
        ["Two Hand Swords"] = ItemClass.TwoHandSword,
    };

    /// <summary>
    /// What helps every character, for a slot the guide says nothing about.
    /// </summary>
    private static readonly string[] UsualStats = ["+# to maximum Life", "+#% to Fire Resistance", "+#% to Cold Resistance", "+#% to Lightning Resistance"];

    /// <summary>
    /// Whether upgrades can be looked for in a slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    public static bool CanFind(GearSlot slot) => !slot.IsFlaskOrCharm();

    /// <summary>
    /// Looks for upgrades.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="budget">The highest price in Exalted Orbs, or null for any.</param>
    public async Task<UpgradeResult> FindAsync(GearSlot slot, int? budget)
    {
        if (await settingsService.GetGameAsync() != GameType.Poe2)
        {
            return Fail("This works for Path of Exile 2. Choose a PoE 2 league in the settings.");
        }

        if (session.Advice is not { } advice)
        {
            return Fail("Follow a build first, then I know what to look for.");
        }

        var worn = advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped;
        var wanted = GetWanted(advice, slot);
        var itemClass = GetItemClass(wanted) ?? worn?.ItemClass ?? GetUsualClass(slot);
        if (itemClass == null || !ItemClasses.TryGetValue(itemClass, out var type))
        {
            return Fail("The guide doesn't say what kind of item goes here.");
        }

        try
        {
            var query = await CreateQueryAsync(type, advice.Character.Level, budget);
            if (wanted?.UniqueName is { } unique)
            {
                return await FindUniqueAsync(query, unique, wanted.BaseType, itemClass, slot);
            }

            var stats = GetStats(wanted, slot);
            if (stats.Count == 0)
            {
                return Fail("The trade site knows none of the stats the guide wants here.");
            }

            var isSignedIn = await authenticationService.GetCurrentState() == AuthenticationState.Authenticated;
            var result = isSignedIn ? await FindBestAsync(query, stats) : null;
            var isBestFirst = result != null;
            result ??= await FindCheapestAsync(query, stats);
            return await CreateResultAsync(result, stats.Select(x => x.Name).ToList(), itemClass, slot, isBestFirst);
        }
        catch (SidekickException e)
        {
            return Fail(string.Join(" ", new[] { e.Message, e.AdditionalInformation.FirstOrDefault() }.Where(x => !string.IsNullOrEmpty(x))));
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Upgrades] The search failed.");
            return Fail("The trade site didn't answer.");
        }
    }

    private static UpgradeResult Fail(string problem) => new()
    {
        Problem = problem,
    };

    private static StageItem? GetWanted(BuildAdvice advice, GearSlot slot)
    {
        var wanted = advice.Stage.GetGear(slot).ToList();

        // Guides often describe only one ring and mean both.
        if (wanted.Count == 0 && slot is GearSlot.Ring2 or GearSlot.Ring3)
        {
            wanted = advice.Stage.GetGear(GearSlot.Ring1).Where(x => x.UniqueName == null).ToList();
        }

        return wanted.FirstOrDefault(x => (x.FromLevel ?? 1) <= advice.Character.Level) ?? wanted.FirstOrDefault();
    }

    private string? GetItemClass(StageItem? wanted) => wanted == null ? null : wanted.ItemClass ?? gameData.FindUnique(wanted.UniqueName)?.ItemClass ?? gameData.FindBase(wanted.BaseType)?.ItemClass;

    private static string? GetUsualClass(GearSlot slot) => slot switch
    {
        GearSlot.Helmet => "Helmets",
        GearSlot.BodyArmour => "Body Armours",
        GearSlot.Gloves => "Gloves",
        GearSlot.Boots => "Boots",
        GearSlot.Belt => "Belts",
        GearSlot.Amulet => "Amulets",
        GearSlot.Ring1 or GearSlot.Ring2 or GearSlot.Ring3 => "Rings",
        _ => null,
    };

    private async Task<Query> CreateQueryAsync(ItemClass type, int level, int? budget)
    {
        var query = new Query();
        query.Status.Option = await settingsService.GetStringAsync(PlayerStatusFilterFactory.SettingKey) ?? PlayerStatusFilterFactory.Securable;
        if (type.FindAttribute<ItemClassTradeId>(x => x.Game == GameType.Poe2)?.Id is { } category)
        {
            query.Filters.GetOrCreateTypeFilters().Filters.Category = new SearchFilterOption(category);
        }

        query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("nonunique");
        query.Filters.GetOrCreateRequirementsFilters().Filters.Level = new StatFilterValue
        {
            Max = level,
        };
        if (budget != null)
        {
            query.Filters.GetOrCreateTradeFilters().Filters.Price = new StatFilterValue
            {
                Max = budget,
            };
        }

        return query;
    }

    private async Task<UpgradeResult> FindUniqueAsync(Query query, string name, string? baseType, string itemClass, GearSlot slot)
    {
        query.Name = name;
        query.Type = baseType ?? gameData.FindUnique(name)?.BaseType;
        query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("unique");
        return await CreateResultAsync(await tradeService.Search(query, GameType.Poe2), [name], itemClass, slot, isBestFirst: false);
    }

    /// <summary>
    /// Lets the trade site add up the stats of every item, each as important as it is for the build.
    /// </summary>
    /// <returns>The result, or null when the trade site doesn't do that for this player.</returns>
    private async Task<TradeSearchResult?> FindBestAsync(Query query, List<WantedTradeStat> stats)
    {
        const double Scale = 100;
        query.Stats =
        [
            new StatFilterGroup
            {
                Type = StatType.Weight,
                Value = new StatFilterValue { Min = 1 },
                Filters = stats.SelectMany(stat => stat.TradeIds.Select(id => new StatFilters
                {
                    Id = id,
                    Value = new StatFilterValue { Weight = Math.Round(Scale * stat.Weight / stat.Usual, 2) },
                })).ToList(),
            },
        ];
        try
        {
            return await tradeService.Search(query, GameType.Poe2, new Dictionary<string, string> { ["statgroup.0"] = "desc" });
        }
        catch (SidekickException e)
        {
            // The sign-in can be too old, although it still looks fine from here.
            logger.LogWarning("[Upgrades] The trade site didn't sort by stats: {Message}", e.Message);
            return null;
        }
    }

    /// <summary>
    /// Looks for the cheapest items with as many of the stats as possible, and as much of them as there are items for.
    /// </summary>
    private async Task<TradeSearchResult> FindCheapestAsync(Query query, List<WantedTradeStat> stats)
    {
        var most = Math.Min(4, stats.Count);
        var usual = await SearchAsync(most, UsualShare);
        if (usual.Total > ManyItems)
        {
            var better = await SearchAsync(most, HighShare);
            return better.Total >= EnoughItems ? better : usual;
        }

        // Few searches are allowed in a short time, so this goes down in big steps.
        var result = usual;
        foreach (var (count, share) in new[] { (most, LowShare), (most - 1, LowShare), (most - 2, LowShare) })
        {
            if (result.Total >= EnoughItems || count < 1)
            {
                break;
            }

            result = await SearchAsync(count, share);
        }

        return result;

        Task<TradeSearchResult> SearchAsync(int count, double share)
        {
            query.Stats =
            [
                new StatFilterGroup
                {
                    Type = StatType.Count,
                    Value = new StatFilterValue { Min = count },
                    Filters = stats.SelectMany(stat => stat.TradeIds.Select(id => new StatFilters
                    {
                        Id = id,
                        Value = new StatFilterValue { Min = Math.Max(1, Math.Floor(stat.Usual * share)) },
                    })).ToList(),
                },
            ];
            return tradeService.Search(query, GameType.Poe2);
        }
    }

    private async Task<UpgradeResult> CreateResultAsync(TradeSearchResult result, IReadOnlyList<string> lookedFor, string itemClass, GearSlot slot, bool isBestFirst)
    {
        var offers = new List<UpgradeOffer>();
        foreach (var ids in (result.Result ?? []).Take(MostOffers).Chunk(PageSize))
        {
            offers.AddRange((await tradeService.GetResults(GameType.Poe2, result.Id!, [.. ids])).Select(x => CreateOffer(x, itemClass, slot)));
        }

        return new UpgradeResult
        {
            // The sort keeps the order of the trade site for equal ones, so the cheaper one comes first.
            Offers = offers.OrderByDescending(x => x.Verdict?.IsUpgrade != false).ThenByDescending(x => x.Verdict?.Score ?? 0).ToList(),
            Total = result.Total,
            QueryId = result.Id,
            LookedFor = lookedFor,
            IsBestFirst = isBestFirst,
        };
    }

    private UpgradeOffer CreateOffer(TradeResult result, string itemClass, GearSlot slot)
    {
        var text = TradeItemText.Create(result.Item, itemClass);
        var verdict = session.Evaluate(text);
        return new UpgradeOffer(result, text, verdict?.Item, verdict?.Slots.FirstOrDefault(x => x.Slot == slot));
    }

    private List<WantedTradeStat> GetStats(StageItem? wanted, GearSlot slot)
    {
        var texts = wanted?.Stats.Count > 0
            ? wanted.Stats
            : slot.IsWeapon()
                ? []
                : (slot == GearSlot.Boots ? UsualStats.Prepend("#% increased Movement Speed") : UsualStats).Select(x => new WantedStat { Text = x }).ToList();
        var result = new List<WantedTradeStat>();
        for (var i = 0; i < texts.Count && result.Count < MostStats; i++)
        {
            if (GetTradeIds(texts[i].Text) is { Count: > 0 } ids)
            {
                var usual = UsualStatValues.Get(texts[i].Text);
                var importance = (texts[i].IsRequired ? RequiredWeight : 1) / (1 + (i * WeightStep));
                result.Add(new WantedTradeStat(StatName.Get(texts[i].Text), ids, usual, importance));
            }
        }

        return result;
    }

    /// <summary>
    /// Finds the ids of a stat a guide wants. Guides leave its numbers open, but only a stat with numbers is recognized.
    /// </summary>
    private List<string> GetTradeIds(string text)
    {
        const string AnyNumber = "10";
        var ids = GetExplicitIds(statParser.ParseInvariant(StatCategory.Explicit, NumberExpression().Replace(text, AnyNumber))?.Definitions ?? []);
        return ids.Count > 0 ? ids : GetExplicitIds(statParser.FindInvariant(NumberExpression().Replace(text, "#")));
    }

    private static List<string> GetExplicitIds(IEnumerable<StatDefinition> definitions)
    {
        return definitions
            .SelectMany(x => x.TradeIds ?? [])
            .Where(x => x.GetStatCategory() == StatCategory.Explicit && !x.Contains('#'))
            .Distinct()
            .ToList();
    }

    [GeneratedRegex(@"#|\([\d.]+\s*[-–]\s*[\d.]+\)|\d+(\.\d+)?")]
    private static partial Regex NumberExpression();
}
