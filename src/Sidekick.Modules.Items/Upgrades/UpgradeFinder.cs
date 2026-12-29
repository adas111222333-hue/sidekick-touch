using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Apis.Poe.Trade;
using Sidekick.Apis.Poe.Trade.Authentication;
using Sidekick.Apis.Poe.Trade.Results;
using Sidekick.Apis.PoeNinja.Exchange;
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
using Sidekick.Game.Parser.Trade.Requests;
using Sidekick.Game.Parser.Trade.Requests.Filters;

namespace Sidekick.Modules.Items.Upgrades;

/// <summary>
/// Looks on the trade site for something better than what is worn in a slot, by the stats the followed build wants there.
/// </summary>
/// <param name="session">The followed build and the character.</param>
/// <param name="gameData">The bases and uniques of the game.</param>
/// <param name="statParser">Knows the ids of stats on the trade site.</param>
/// <param name="items">Finds stats on items.</param>
/// <param name="advisor">Knows what the build stops working without.</param>
/// <param name="exchange">What currencies are worth.</param>
/// <param name="tradeService">The trade site.</param>
/// <param name="authenticationService">Knows whether the player signed in there.</param>
/// <param name="settingsService">The settings.</param>
/// <param name="memory">Keeps what was found.</param>
/// <param name="logger">The logger.</param>
public sealed partial class UpgradeFinder
(
    IBuildSession session,
    IBuildGameData gameData,
    StatParser statParser,
    IItemAdvisor items,
    IBuildAdvisor advisor,
    INinjaExchangeProvider exchange,
    IItemTradeService tradeService,
    IAuthenticationService authenticationService,
    ISettingsService settingsService,
    UpgradeMemory memory,
    ILogger<UpgradeFinder> logger
)
{
    /// <summary>
    /// The cheapest items of a search.
    /// </summary>
    private const int CheapOffers = 10;

    /// <summary>
    /// Items from all prices of a search, or from the top when the trade site sorted them by their stats.
    /// </summary>
    private const int OtherOffers = 20;

    /// <summary>
    /// How much better an item must be, or it is just another roll.
    /// </summary>
    private const double ClearDifference = 3;

    /// <summary>
    /// A stat far above the usual doesn't make up for everything else.
    /// </summary>
    private const double MostOfOneStat = 1.8;

    private const int MostLevels = 7;

    /// <summary>
    /// The highest level of a character.
    /// </summary>
    private const int MostLevel = 100;

    private const int MostFound = 8;

    /// <summary>
    /// How much a good roll of a missing resistance counts. Too little of it kills a character faster than anything else.
    /// </summary>
    private const double ResistanceWeight = 1.2;

    /// <summary>
    /// Chaos damage is rarer, and most characters live with little of it.
    /// </summary>
    private const double ChaosWeight = 0.6;

    /// <summary>
    /// Less than this is easy to get somewhere else.
    /// </summary>
    private const int SmallGap = 5;

    /// <summary>
    /// The damage of a weapon counts as much as this many stats.
    /// </summary>
    private const double DamageWeight = 2.5;

    /// <summary>
    /// The currency all prices are compared in.
    /// </summary>
    private const string CommonCurrency = "exalted";

    private const int MostStats = 6;

    /// <summary>
    /// How much of what a good item has a stat needs to count.
    /// </summary>
    private const double UsualShare = 0.6;

    /// <summary>
    /// How much less each following stat of a guide counts. The build helper rates items the same way.
    /// </summary>
    private const double WeightStep = 0.15;

    /// <summary>
    /// The most spirit an amulet has from its base.
    /// </summary>
    private const int SpiritOfBase = 15;

    private const double RequiredWeight = 1.5;

    /// <summary>
    /// Sorts by the sum of the weights.
    /// </summary>
    private static readonly Dictionary<string, string> BestFirst = new() { ["statgroup.0"] = "desc" };

    private static readonly Dictionary<string, ItemClass> ItemClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        [Worth.KnownStats.Tablets] = ItemClass.Tablet,
        ["Rings"] = ItemClass.Ring,
        ["Amulets"] = ItemClass.Amulet,
        ["Belts"] = ItemClass.Belt,
        ["Helmets"] = ItemClass.Helmet,
        ["Body Armours"] = ItemClass.BodyArmour,
        ["Gloves"] = ItemClass.Gloves,
        ["Boots"] = ItemClass.Boots,
        ["Quivers"] = ItemClass.Quiver,
        ["Shields"] = ItemClass.Shield,
        ["Tower Shields"] = ItemClass.Shield,
        ["Crest Shields"] = ItemClass.Shield,
        ["Targes"] = ItemClass.Shield,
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
        ["Traps"] = ItemClass.Trap,
    };

    /// <summary>
    /// The trade site knows more kinds of shields than the app, and only one of them has the armour a build is made for.
    /// </summary>
    private static readonly Dictionary<string, string> ShieldCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Tower Shields"] = "armour.towershield",
        ["Crest Shields"] = "armour.crestshield",
        ["Targes"] = "armour.targe",
    };

    /// <summary>
    /// Stats a player can add to those of the guide.
    /// </summary>
    private static readonly string[] MoreStats = ["+# to maximum Life", "+#% to Fire Resistance", "+#% to Cold Resistance", "+#% to Lightning Resistance", "+#% to Chaos Resistance", "+# to maximum Mana", "+# to maximum Energy Shield", "+# to Strength", "+# to Dexterity", "+# to Intelligence", "#% increased Rarity of Items found"];

    /// <summary>
    /// The levels of skills that items can add.
    /// </summary>
    private static readonly string[] SkillLevels = ["# to Level of all Melee Skills", "# to Level of all Projectile Skills", "# to Level of all Attack Skills", "# to Level of all Spell Skills", "# to Level of all Minion Skills"];

    private static readonly string[] MoreWeaponStats = ["#% increased Physical Damage", "#% increased Attack Speed", "#% increased Cast Speed", "+#% to Critical Hit Chance", "#% increased Spell Damage"];

    /// <summary>
    /// What helps every character, for a slot the guide says nothing about.
    /// </summary>
    private static readonly string[] UsualStats = ["+# to maximum Life", "+#% to Fire Resistance", "+#% to Cold Resistance", "+#% to Lightning Resistance"];

    /// <summary>
    /// Gets what the trade site calls a class of items, or null.
    /// </summary>
    /// <param name="itemClass">The class, like "Rings".</param>
    internal static string? GetCategory(string itemClass) => ItemClasses.TryGetValue(itemClass, out var type) ? ShieldCategories.GetValueOrDefault(itemClass) ?? type.FindAttribute<ItemClassTradeId>(x => x.Game == GameType.Poe2)?.Id : null;

    /// <summary>
    /// Whether upgrades can be looked for in a slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    public static bool CanFind(GearSlot slot) => !slot.IsFlaskOrCharm();

    /// <summary>
    /// Looks for upgrades, or gets what the same search found a moment ago.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="budget">The highest price in Exalted Orbs, or null for any.</param>
    /// <param name="options">What the player chose.</param>
    /// <param name="advice">The advice for another stage of the guide, or null for the one of the character.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    public async Task<UpgradeResult> FindAsync(GearSlot slot, int? budget, UpgradeOptions options, BuildAdvice? advice = null, CancellationToken cancellationToken = default)
    {
        advice ??= session.Advice;
        var search = GetKey(slot, budget, options, advice);
        if (memory.Find(search) is { } known)
        {
            return known;
        }

        var result = await SearchAsync(slot, budget, options, advice, cancellationToken);
        memory.Keep(search, result);
        return result;
    }

    /// <summary>
    /// Whether the result of a search is still there, so that asking for it doesn't need the trade site.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="budget">The highest price in Exalted Orbs, or null for any.</param>
    /// <param name="options">What the player chose.</param>
    /// <param name="advice">The advice for another stage of the guide, or null for the one of the character.</param>
    public bool IsKnown(GearSlot slot, int? budget, UpgradeOptions options, BuildAdvice? advice = null) => memory.Find(GetKey(slot, budget, options, advice ?? session.Advice)) != null;

    /// <summary>
    /// Everything a search depends on. The order of the offers needs no other search.
    /// </summary>
    private string GetKey(GearSlot slot, int? budget, UpgradeOptions options, BuildAdvice? advice) => JsonSerializer.Serialize(new
    {
        slot,
        budget,
        options.Status,
        options.IsWearableNow,
        options.Choice,
        options.IsCorrupted,
        options.MinimumItemLevel,
        options.MinimumSockets,
        options.MinimumPrice,
        options.MostSearches,
        Ignored = options.Ignored.Order().ToList(),
        Need = advice == null ? null : GetNeed(slot, options, advice),
        Stats = GetStats(slot, options, advice),
        Guide = advice?.Guide.Id,
        Stage = advice?.Stage.Id,
        advice?.Character.Level,
        Worn = advice?.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped?.Text,
        Resistances = advice == null ? null : ResistanceSwap.Create(advice, slot),
    });

    private async Task<UpgradeResult> SearchAsync(GearSlot slot, int? budget, UpgradeOptions options, BuildAdvice? advice, CancellationToken cancellationToken)
    {
        if (await settingsService.GetGameAsync() != GameType.Poe2)
        {
            return Fail("This works for Path of Exile 2. Choose a PoE 2 league in the settings.");
        }

        if (advice == null)
        {
            return Fail("Follow a build first, then I know what to look for.");
        }

        var worn = advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped;
        var wanted = GetWanted(advice, slot, options);
        var need = GetNeed(slot, options, advice);
        var itemClass = GetItemClass(wanted, need, worn, slot);
        if (itemClass == null || !ItemClasses.TryGetValue(itemClass, out var type))
        {
            return Fail("The guide doesn't say what kind of item goes here.");
        }

        try
        {
            var category = ShieldCategories.GetValueOrDefault(itemClass) ?? type.FindAttribute<ItemClassTradeId>(x => x.Game == GameType.Poe2)?.Id;
            var query = CreateQuery(category, options.IsWearableNow ? advice.Character.Level : null, budget, options);
            if (wanted?.UniqueName is { } unique)
            {
                return await FindUniqueAsync(query, unique, wanted.BaseType, itemClass, slot, advice, cancellationToken);
            }

            var stats = GetStats(wanted, slot, options, advice).Where(x => x.Wish != UpgradeWish.Skip).ToList();
            if (stats.Count == 0)
            {
                return Fail("Choose at least one stat to look for, under Customize.");
            }

            // Nobody can wear the base of the guide before its level, so until then a smaller one with the same stat has to do.
            var isBaseNeeded = need.Has(GearNeedKind.Base) && !options.Ignored.Contains(GearNeedKind.Base);
            var isTooEarly = isBaseNeeded && options.IsWearableNow && need.BaseFromLevel != null;
            var baseType = isTooEarly ? gameData.FindWearableBase(need.BaseType, advice.Character.Level)?.Name : need.BaseType;
            var note = !isTooEarly ? null
                : baseType == null ? $"Your build wants a {need.BaseType}, but that needs level {need.BaseFromLevel}. These are other {itemClass.ToLowerInvariant()} until then."
                : $"Your build wants a {need.BaseType}, but that needs level {need.BaseFromLevel}. The {baseType} has the same built-in stat and you can wear it now, but it is weaker. Untick the stat to see stronger ones without it.";
            var needed = AddNeed(query, need, options, baseType);
            var damage = slot.IsWeapon() ? WeaponDamage.Find(itemClass, wanted?.Stats ?? []) : null;
            var (cheapest, results) = await FindItemsAsync(query, stats, needed, damage, worn, options.MostSearches, cancellationToken);
            if (cheapest.Total == 0 && results.Count == 0 && isBaseNeeded && baseType != null)
            {
                // Something close is more useful than an empty page.
                query.Type = null;
                needed = AddNeed(query, need, options, null);
                (cheapest, results) = await FindItemsAsync(query, stats, needed, damage, worn, options.MostSearches, cancellationToken);
                if (results.Count > 0)
                {
                    note = $"Nobody sells a fitting item with \"{need.GetText(GearNeedKind.Base)}\" right now{(isTooEarly ? $" that you can wear before level {need.BaseFromLevel}" : "")}. These are other {itemClass.ToLowerInvariant()} with the stats you want.";
                }
            }

            var offers = await RateAsync(results, stats, itemClass, slot, worn, options, advice, need);
            return new UpgradeResult
            {
                Offers = offers.Offers,
                WornScore = offers.WornScore,
                IsWornDamageUnknown = worn != null && slot.IsWeapon() && IsDamageUnknown(worn, offers.Offers.Select(x => x.Item?.Numbers.DamagePerSecond ?? 0).DefaultIfEmpty(0).Max()),
                Total = Math.Max(cheapest.Total, results.Count),

                // The one that is sorted by stats is full of odd factors, and nobody can read it on the trade site.
                QueryId = cheapest.Id,
                LookedFor = stats.Select(x => x.Name).ToList(),
                Note = note,
                LaterBase = isTooEarly ? (need.BaseType!, need.BaseFromLevel!.Value) : null,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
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

    /// <summary>
    /// What the guide has for a slot, to choose from. Empty when there is nothing to choose.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="advice">The advice for another stage of the guide, or null for the one of the character.</param>
    /// <returns>The titles with whether they are uniques. A rare item is always one of them when the guide wants a unique.</returns>
    public IReadOnlyList<(string Id, string Label, bool IsUnique)> GetChoices(GearSlot slot, BuildAdvice? advice = null)
    {
        if ((advice ?? session.Advice)?.Stage.GetGear(slot).ToList() is not { Count: > 0 } wanted) return [];

        var choices = wanted.DistinctBy(x => x.GetTitle()).Select(x => (x.GetTitle(), x.GetTitle(), x.UniqueName != null)).ToList();
        if (wanted.All(x => x.UniqueName != null)) choices.Add((UpgradeOptions.Rare, "A rare instead", false));
        return choices.Count > 1 ? choices : [];
    }

    private StageItem? GetWanted(BuildAdvice advice, GearSlot slot, UpgradeOptions options)
    {
        var first = GetWanted(advice, slot);
        if (options.Choice == null) return first;

        // The guide says nothing about a rare one here, so it is only about the kind of item.
        if (options.Choice == UpgradeOptions.Rare) return first?.UniqueName == null ? first : new StageItem { Slot = slot, ItemClass = GetItemClass(first) };

        return advice.Stage.GetGear(slot).FirstOrDefault(x => x.GetTitle() == options.Choice) ?? first;
    }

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

    private string? GetItemClass(StageItem? wanted, GearNeed need, CopiedItem? worn, GearSlot slot) => GetItemClass(wanted) ?? need.ItemClass ?? worn?.ItemClass ?? GetUsualClass(slot);

    /// <summary>
    /// The stats that the items of a search can have.
    /// </summary>
    private IReadOnlyDictionary<long, string> GetPossibleStats(StageItem? wanted, GearSlot slot, UpgradeOptions options, BuildAdvice advice) =>
        gameData.GetRareStats(GetItemClass(wanted, GetNeed(slot, options, advice), advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped, slot));

    /// <summary>
    /// Gets the kind of item that goes into a slot, like "Daggers".
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="advice">The character and its build.</param>
    public string? GetItemClass(GearSlot slot, BuildAdvice advice) => GetItemClass(GetWanted(advice, slot), GetNeed(slot, new UpgradeOptions(), advice), null, slot);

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

    private static Query CreateQuery(string? category, int? level, int? budget, UpgradeOptions options)
    {
        var query = new Query();
        query.Status.Option = options.Status;
        if (category != null)
        {
            query.Filters.GetOrCreateTypeFilters().Filters.Category = new SearchFilterOption(category);
        }

        query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("nonunique");
        if (options.MinimumItemLevel is { } itemLevel)
        {
            query.Filters.GetOrCreateTypeFilters().Filters.ItemLevel = new StatFilterValue
            {
                Min = itemLevel,
            };
        }

        if (options.MinimumSockets is { } sockets)
        {
            query.Filters.GetOrCreateEquipmentFilters().Filters.RuneSockets = new StatFilterValue
            {
                Min = sockets,
            };
        }

        if (options.IsCorrupted is { } isCorrupted)
        {
            query.Filters.GetOrCreateMiscFilters().Filters.Corrupted = new SearchFilterOption(isCorrupted ? "true" : "false");
        }

        if (level != null)
        {
            query.Filters.GetOrCreateRequirementsFilters().Filters.Level = new StatFilterValue
            {
                Max = level,
            };
        }

        if (budget != null || options.MinimumPrice != null)
        {
            query.Filters.GetOrCreateTradeFilters().Filters.Price = new StatFilterValue
            {
                Min = options.MinimumPrice,
                Max = budget,
            };
        }

        return query;
    }

    /// <summary>
    /// Looks for a unique by its name, also one that the guide says nothing about.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="name">Its name.</param>
    /// <param name="baseType">Its base.</param>
    /// <param name="budget">The highest price in Exalted Orbs.</param>
    /// <param name="advice">The character and its build.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The cheapest ones that the character can wear.</returns>
    public async Task<IReadOnlyList<UpgradeOffer>> FindUniqueAsync(GearSlot slot, string name, string? baseType, int budget, BuildAdvice advice, CancellationToken cancellationToken = default)
    {
        var itemClass = gameData.FindUnique(name)?.ItemClass ?? gameData.FindBase(baseType)?.ItemClass;
        if (itemClass == null) return [];

        var query = CreateQuery(null, advice.Character.Level, budget, new UpgradeOptions());
        return (await FindUniqueAsync(query, name, baseType, itemClass, slot, advice, cancellationToken)).Offers;
    }

    private async Task<UpgradeResult> FindUniqueAsync(Query query, string name, string? baseType, string itemClass, GearSlot slot, BuildAdvice advice, CancellationToken cancellationToken)
    {
        query.Name = name;
        query.Type = baseType ?? gameData.FindUnique(name)?.BaseType;
        query.Filters.GetOrCreateTypeFilters().Filters.Rarity = new SearchFilterOption("unique");
        var result = await tradeService.Search(query, GameType.Poe2, cancellationToken: cancellationToken);
        var rates = await GetRatesAsync();
        return new UpgradeResult
        {
            Offers = (await GetOffersAsync(result, CheapOffers + OtherOffers, [], cancellationToken)).Select(x => CreateOffer(x, itemClass, slot, rates, advice)).ToList(),
            Total = result.Total,
            QueryId = result.Id,
            LookedFor = [name],
        };
    }

    /// <summary>
    /// What an item for a slot must have so that the build keeps working.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="options">What the player chose.</param>
    /// <param name="advice">The character and its build.</param>
    public GearNeed GetNeed(GearSlot slot, UpgradeOptions options, BuildAdvice advice) => advisor.GetNeed(advice, slot, GetWanted(advice, slot, options));

    /// <summary>
    /// Asks only for items the build works with.
    /// </summary>
    /// <param name="query">The search.</param>
    /// <param name="need">What the build needs.</param>
    /// <param name="options">What the player chose.</param>
    /// <param name="baseType">A base with the stat that the build needs, or null to do without.</param>
    /// <returns>The stats that every search must ask for.</returns>
    private List<StatFilterGroup> AddNeed(Query query, GearNeed need, UpgradeOptions options, string? baseType)
    {
        var groups = new List<StatFilterGroup>();
        if (baseType != null && IsWanted(GearNeedKind.Base))
        {
            // Bases of several levels have the same stat, so that finds more than the name does.
            if (TradeStatIds.FindOnBase(statParser, need.BaseStats) is { } stats) groups.AddRange(stats.Select(x => CreateGroup(x, null)));
            else query.Type = baseType;
        }

        if (IsWanted(GearNeedKind.Defence))
        {
            // The trade site can't look for one or the other, so that is sorted out later.
            var filters = query.Filters.GetOrCreateEquipmentFilters().Filters;
            var isClear = need.NeedsAllDefences || need.Defences is Defences.Armour or Defences.Evasion or Defences.EnergyShield;
            if (isClear && need.Defences.HasFlag(Defences.Armour)) filters.Armour = new StatFilterValue { Min = 1 };
            if (isClear && need.Defences.HasFlag(Defences.Evasion)) filters.EvasionRating = new StatFilterValue { Min = 1 };
            if (isClear && need.Defences.HasFlag(Defences.EnergyShield)) filters.EnergyShield = new StatFilterValue { Min = 1 };
        }

        if (IsWanted(GearNeedKind.Spirit))
        {
            if (need.Slot.IsWeapon())
            {
                query.Filters.GetOrCreateEquipmentFilters().Filters.Spirit = new StatFilterValue { Min = need.Spirit };
            }
            else if (TradeStatIds.FindAnywhere(statParser, "+# to Spirit") is { Count: > 0 } ids)
            {
                // Some amulets have a bit of it from their base, so the other part can be smaller. The sum is checked later.
                groups.Add(CreateGroup(ids, Math.Max(1, need.Spirit - SpiritOfBase)));
            }
        }

        return groups;

        bool IsWanted(GearNeedKind kind) => need.Has(kind) && !options.Ignored.Contains(kind);

        static StatFilterGroup CreateGroup(List<string> ids, double? minimum) => new()
        {
            Type = StatType.Count,
            Value = new StatFilterValue { Min = 1 },
            Filters = ids.Select(x => new StatFilters { Id = x, Value = minimum == null ? null : new StatFilterValue { Min = minimum } }).ToList(),
        };
    }

    /// <summary>
    /// Looks for items in the way that says the most about them. For weapons to attack with that is their damage, and for everything else it is how many of the stats they have.
    /// </summary>
    private async Task<(TradeSearchResult Cheapest, List<TradeResult> Items)> FindItemsAsync(Query query, List<WantedTradeStat> stats, List<StatFilterGroup> needed, WeaponDamage? damage, CopiedItem? worn, int mostSearches, CancellationToken cancellationToken)
    {
        // What is already in the damage would count twice.
        var search = new UpgradeSearch(tradeService, query, damage == null ? stats : stats.Where(x => x.Wish == UpgradeWish.Must || !WeaponDamage.Includes(x.ItemText)).ToList(), needed, mostSearches, logger);
        List<TradeResult> best = [];
        if (damage != null)
        {
            var strongest = await search.FindStrongestAsync(damage, cancellationToken);

            // This asked for nothing but the damage, so the others won't find anything either.
            if (strongest.Total == 0) return (strongest, []);

            best = await GetAsync(strongest, (strongest.Result ?? []).Take(UpgradeSearch.PageSize), cancellationToken);
            search.AskForDamage(damage, best, worn?.Numbers.DamagePerSecond ?? 0);
        }
        else if (await authenticationService.GetCurrentState() == AuthenticationState.Authenticated)
        {
            AddWeights(query, stats, needed);
            if (await FindBestAsync(query, cancellationToken) is { } sorted)
            {
                best = await GetAsync(sorted, (sorted.Result ?? []).Take(OtherOffers), cancellationToken);
            }
        }

        var cheapest = await search.FindCheapestAsync(cancellationToken);
        return (cheapest, await GetOffersAsync(cheapest, CheapOffers + OtherOffers - (best.Count > UpgradeSearch.PageSize ? OtherOffers : best.Count), best, cancellationToken));
    }

    /// <summary>
    /// Lets the trade site add up the stats of every item, each as important as it is for the build.
    /// </summary>
    private static void AddWeights(Query query, List<WantedTradeStat> stats, List<StatFilterGroup> needed)
    {
        const double Scale = 100;
        query.Stats =
        [
            new StatFilterGroup
            {
                Type = StatType.Weight,
                Value = new StatFilterValue { Min = 1 },
                Filters = stats.SelectMany(stat => stat.UsefulIds.Select(id => new StatFilters
                {
                    Id = id,
                    Value = new StatFilterValue { Weight = Math.Round(Scale * stat.Weight / stat.Usual, 2) },
                })).ToList(),
            },
            .. UpgradeSearch.CreateMustGroups(stats),
            .. needed,
        ];
    }

    /// <summary>
    /// Runs a search with weights.
    /// </summary>
    /// <returns>The result, or null when the trade site doesn't do that for this player.</returns>
    private async Task<TradeSearchResult?> FindBestAsync(Query query, CancellationToken cancellationToken)
    {
        try
        {
            return await tradeService.Search(query, GameType.Poe2, BestFirst, cancellationToken);
        }
        catch (SidekickException e)
        {
            // The sign-in can be too old, although it still looks fine from here.
            logger.LogWarning("[Upgrades] The trade site didn't sort by stats: {Message}", e.Message);
            return null;
        }
    }

    /// <summary>
    /// Gets the items of a search: the cheapest ones, and some from all prices up to the budget, because the cheapest are rarely the best for the money.
    /// </summary>
    private async Task<List<TradeResult>> GetOffersAsync(TradeSearchResult found, int most, IReadOnlyCollection<TradeResult> known, CancellationToken cancellationToken)
    {
        var ids = (found.Result ?? []).Except(known.Select(x => x.Id)).ToList();
        var cheap = Math.Min(CheapOffers, most);
        var others = ids.Skip(cheap).ToList();
        var step = Math.Max(1, others.Count / (double)Math.Max(1, most - cheap));
        return [.. known, .. await GetAsync(found, ids.Take(cheap).Concat(Enumerable.Range(0, Math.Min(most - cheap, others.Count)).Select(x => others[(int)(x * step)])), cancellationToken)];
    }

    private async Task<List<TradeResult>> GetAsync(TradeSearchResult search, IEnumerable<string> wanted, CancellationToken cancellationToken)
    {
        var results = new List<TradeResult>();
        foreach (var page in wanted.Chunk(UpgradeSearch.PageSize))
        {
            results.AddRange(await tradeService.GetResults(GameType.Poe2, search.Id!, [.. page], cancellationToken));
        }

        return results;
    }

    private async Task<(IReadOnlyList<UpgradeOffer> Offers, double? WornScore)> RateAsync(List<TradeResult> results, List<WantedTradeStat> stats, string itemClass, GearSlot slot, CopiedItem? worn, UpgradeOptions options, BuildAdvice advice, GearNeed need)
    {
        var rates = await GetRatesAsync();

        // The search asked for the stat of the base already, and it can be written in another way here.
        HashSet<GearNeedKind> ignored = [.. options.Ignored, GearNeedKind.Base];
        var offers = results.Select(x => CreateOffer(x, itemClass, slot, rates, advice)).Where(x => x.Item == null || (need with { ItemClass = null }).GetMisfit(x.Item, ignored) == null).ToList();
        var wanted = stats.ToDictionary(x => new WantedStat { Text = x.ItemText });

        // What good damage is depends on the kind of weapon and the level, so the best one here says it.
        var damage = slot.IsWeapon() ? offers.Max(x => x.Item?.Numbers.DamagePerSecond) ?? 0 : 0;
        var possible = stats.Sum(x => x.Weight) + (damage > 0 ? DamageWeight : 0);
        var swap = ResistanceSwap.Create(advice, slot);
        var resistances = swap == null ? [] : GetResistances(swap.Missing).Where(x => !options.IsSkipped(x.Name)).ToList();
        if (swap != null)
        {
            // They are counted by what the character needs instead, and not by how high they are.
            foreach (var stat in wanted.Where(x => GetResistance(x.Value.Text) != null).ToList())
            {
                wanted.Remove(stat.Key);
                possible -= stat.Value.Weight;
            }

            possible += resistances.Sum(x => x.Weight * Math.Min(1, x.Value / x.Usual));
        }

        if (damage > 0 && WeaponDamage.Find(itemClass, advice.Stage.GetGear(slot).FirstOrDefault()?.Stats ?? []) != null)
        {
            foreach (var stat in wanted.Where(x => WeaponDamage.Includes(x.Value.ItemText)).ToList())
            {
                wanted.Remove(stat.Key);
                possible -= stat.Value.Weight;
            }
        }

        possible = Math.Max(1, possible);
        var wornScore = worn == null || IsDamageUnknown(worn, damage) ? (double?)null : GetScore(worn);
        return (offers.Select(x =>
        {
            var score = x.Item == null ? 0 : GetScore(x.Item);
            return x with
            {
                Score = score,
                Resistances = swap,
                IsBetter = wornScore == null ? null : score > wornScore + ClearDifference,
            };
        }).ToList(), wornScore);

        double GetScore(CopiedItem item)
        {
            // The levels of melee skills and those of fire melee skills have most words in common, but they aren't the same.
            var points = items.FindStats([.. wanted.Keys], item).Where(x => x.IsMatch && (!IsLevel(x.Wanted.Text) || GetPlain(x.Wanted.Text) == GetPlain(x.ItemText!))).Sum(x =>
            {
                var stat = wanted[x.Wanted];
                return stat.Weight * Math.Min(MostOfOneStat, (x.ItemValue ?? stat.Usual) / stat.Usual);
            });
            if (damage > 0)
            {
                points += DamageWeight * item.Numbers.DamagePerSecond / damage;
            }

            if (swap != null)
            {
                // Going below what the character has now is worse than not getting better: another item has to make up for it.
                points += GetResistances(swap.GetUseful(item)).Where(IsCounted).Sum(x => x.Weight * x.Value / x.Usual);
                points -= GetResistances(swap.GetLoss(item)).Where(IsCounted).Sum(x => x.Weight * x.Value / x.Usual);
            }

            return Math.Max(0, 100 * points / possible);
        }

        bool IsCounted((string Name, double Value, double Weight, double Usual) resistance) => resistances.Any(x => x.Name == resistance.Name);
    }

    private static bool IsDamageUnknown(CopiedItem worn, double best) => best > 0 && worn.Numbers.DamagePerSecond <= 0;

    private static bool IsLevel(string text) => text.Contains("to Level of", StringComparison.OrdinalIgnoreCase);

    private static string GetPlain(string text) => TradeStatIds.OpenNumbers(text).Replace("+", string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Searches all stats of the trade site.
    /// </summary>
    /// <param name="search">Words of the stat. A number in front is the least the player wants, like in "+2 melee skills".</param>
    /// <param name="slot">The slot.</param>
    /// <param name="options">What the player chose.</param>
    /// <param name="advice">The advice for another stage of the guide, or null for the one of the character.</param>
    /// <returns>The texts of the stats, and that number or null.</returns>
    public (IReadOnlyList<string> Stats, double? Minimum) SearchStats(string search, GearSlot slot, UpgradeOptions options, BuildAdvice? advice = null)
    {
        var number = SearchedNumberExpression().Match(search);
        var words = (number.Success ? search[number.Length..] : search).Split([' ', '+', '%', '#'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Sum(x => x.Length) < 3)
        {
            return ([], null);
        }

        double? minimum = number.Success && double.TryParse(number.Groups[1].Value, CultureInfo.InvariantCulture, out var value) ? value : null;
        var possible = (advice ?? session.Advice) is { } current ? GetPossibleStats(GetWanted(current, slot, options), slot, options, current) : new Dictionary<long, string>();
        var found = statParser.SearchInvariant(words)
            .Where(x => x.Text.Contains('#') && !x.Text.Contains('\n') && !x.MatchedFuzzily && TradeStatIds.GetExplicit([x]).Count > 0)
            .Select(x => TradeStatIds.FindOnItem(statParser, x.Text, possible).Text)
            .Distinct(StringComparer.OrdinalIgnoreCase)

            // Only levels of skills have such small numbers, and nobody looks for less of something.
            .OrderBy(x => minimum <= MostLevels && !IsLevel(x))
            .ThenBy(x => !possible.Values.Contains(x, StringComparer.OrdinalIgnoreCase))
            .ThenBy(x => x.Contains("reduced", StringComparison.OrdinalIgnoreCase))
            .Take(MostFound)
            .ToList();
        return (found, minimum);
    }

    private static (string Name, double Value, double Weight, double Usual)[] GetResistances(ResistanceValues values) =>
    [
        .. values.GetAll().Select(x => (x.Name, (double)x.Value, x.Name == "Chaos" ? ChaosWeight : ResistanceWeight, UsualStatValues.Get($"{x.Name} Resistance"))),
    ];

    /// <summary>
    /// Gets which resistance a stat gives: "Fire", "Cold", "Lightning", "Chaos" or "Elemental". Null for anything else, also for maximum resistances.
    /// </summary>
    private static string? GetResistance(string text) => ResistanceExpression().Match(text) is { Success: true } match ? match.Groups[1].Value : null;

    /// <summary>
    /// What currencies are worth. Without that, prices in other currencies can't be compared, but the search still works.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, decimal>> GetRatesAsync()
    {
        try
        {
            return await exchange.GetRates(CommonCurrency);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "[Upgrades] The rates of the currencies are not known.");
            return new Dictionary<string, decimal> { [CommonCurrency] = 1 };
        }
    }

    private UpgradeOffer CreateOffer(TradeResult result, string itemClass, GearSlot slot, IReadOnlyDictionary<string, decimal> rates, BuildAdvice advice)
    {
        var text = TradeItemText.Create(result.Item, itemClass);
        var verdict = items.Evaluate(text, advice.Guide, advice.Character, advice.Stage);
        var price = result.Listing.Price is { Currency: { } currency, Amount: var amount } && rates.TryGetValue(currency, out var rate) ? (double)(amount * rate) : (double?)null;
        return new UpgradeOffer(result, text, verdict.Item, verdict.Slots.FirstOrDefault(x => x.Slot == slot), price, verdict.Best?.Score ?? 0);
    }

    /// <summary>
    /// Looks whether an item is still on sale, and for how much. An item can't be asked for by its id alone, so this looks through what the seller has like it.
    /// </summary>
    /// <param name="offer">The item.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    /// <returns>The offer with the price of now, or null when it can't be bought any more.</returns>
    public async Task<UpgradeOffer?> LookAgainAsync(UpgradeOffer offer, CancellationToken cancellationToken = default)
    {
        if (SellerQuery.Create(offer.Result, offer.Item?.IsUnique == true, new UpgradeOptions().Status) is not { } query) return null;

        var search = await tradeService.Search(query, GameType.Poe2, cancellationToken: cancellationToken);
        if (search.Id == null || search.Result?.Contains(offer.Result.Id) != true) return null;

        var listing = (await tradeService.GetResults(GameType.Poe2, search.Id, [offer.Result.Id], cancellationToken)).FirstOrDefault()?.Listing;
        if (listing?.Price is not { Currency: { } currency } price) return offer;

        var rates = await GetRatesAsync();
        return offer with
        {
            Result = new TradeResult { Id = offer.Result.Id, Item = offer.Result.Item, Listing = listing },
            Price = rates.TryGetValue(currency, out var rate) ? (double)(price.Amount * rate) : offer.Price,
        };
    }

    /// <summary>
    /// Gets a link to one item on the trade site, to buy it there.
    /// </summary>
    /// <param name="offer">The item.</param>
    /// <param name="status">Which sellers count.</param>
    public Uri? GetBuyUri(UpgradeOffer offer, string status) => SellerQuery.Create(offer.Result, offer.Item?.IsUnique == true, status) is { } query ? tradeService.GetSearchUri(query, GameType.Poe2) : null;

    /// <summary>
    /// The stats that can be looked for in a slot: first those of the guide, then others that are good to have.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="options">What the player chose.</param>
    /// <param name="advice">The advice for another stage of the guide, or null for the one of the character.</param>
    public IReadOnlyList<WantedTradeStat> GetStats(GearSlot slot, UpgradeOptions options, BuildAdvice? advice = null) => (advice ?? session.Advice) is { } current && GetWanted(current, slot, options) is var wanted && wanted?.UniqueName == null
        ? GetStats(wanted, slot, options, current)
        : [];

    private List<WantedTradeStat> GetStats(StageItem? wanted, GearSlot slot, UpgradeOptions options, BuildAdvice advice)
    {
        var fromGuide = wanted?.Stats.Count > 0
            ? wanted.Stats
            : slot.IsWeapon()
                ? []
                : (slot == GearSlot.Boots ? UsualStats.Prepend("#% increased Movement Speed") : UsualStats).Select(x => new WantedStat { Text = x }).ToList();
        var missing = ResistanceSwap.Create(advice, slot)?.Missing;
        var itemClass = GetItemClass(wanted, GetNeed(slot, options, advice), advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped, slot);
        var possible = gameData.GetRareStats(itemClass);
        var result = new List<WantedTradeStat>();
        foreach (var stat in fromGuide)
        {
            if (result.Count < MostStats)
            {
                Add(stat.Text, stat.IsRequired ? RequiredWeight : 1, true);
            }
        }

        foreach (var text in slot switch
                 {
                     GearSlot.Boots => MoreStats.Prepend("#% increased Movement Speed"),
                     GearSlot.BodyArmour => MoreStats.Append("+# to Spirit"),
                     GearSlot.Amulet => SkillLevels.Concat(MoreStats).Append("+# to Spirit"),
                     GearSlot.Helmet => SkillLevels.Concat(MoreStats),
                     GearSlot.Gloves => SkillLevels.Concat(MoreStats).Append("#% increased Attack Speed"),
                     GearSlot.Offhand1 or GearSlot.Offhand2 or GearSlot.Offhand3 => SkillLevels.Concat(MoreStats).Concat(MoreWeaponStats),
                     _ when slot.IsWeapon() => SkillLevels.Concat(MoreWeaponStats),
                     _ => MoreStats,
                 })
        {
            Add(text, 1, false);
        }

        // Those the player searched for.
        foreach (var text in options.Wishes.Keys)
        {
            Add(text, 1, false);
        }

        // "Adds # to # Physical Damage" and "#% increased Physical Damage" are both just physical damage in short.
        foreach (var same in result.GroupBy(x => x.Name).Where(x => x.Count() > 1).SelectMany(x => x).ToList())
        {
            result[result.IndexOf(same)] = same with { Name = $"{same.Name} ({(same.ItemText.Contains('%') ? "%" : "flat")})" };
        }

        return result;

        // The character knows better than the guide which resistances are missing. Null for everything else.
        bool? IsNeeded(string text) => missing is not { } gap || slot.IsWeapon() && !fromGuide.Any(x => x.Text == text) ? null : GetResistance(text) switch
        {
            "Fire" => gap.Fire > SmallGap,
            "Cold" => gap.Cold > SmallGap,
            "Lightning" => gap.Lightning > SmallGap,
            "Elemental" => Math.Max(gap.Fire, Math.Max(gap.Cold, gap.Lightning)) > SmallGap,
            _ => null,
        };

        void Add(string text, double importance, bool isFromGuide)
        {
            var (itemText, ids, isPossible) = TradeStatIds.FindOnItem(statParser, text, possible);
            if (ids.Count == 0 || (!isPossible && !isFromGuide && !options.Wishes.ContainsKey(text)) || result.Any(x => x.TradeIds.Intersect(ids).Any()))
            {
                return;
            }

            // The game data knows what this kind of item can have at this level. Asking for more finds nothing.
            var range = gameData.GetStatRange(itemClass, TradeStatIds.GetNumbers(ids), options.IsWearableNow ? advice.Character.Level : MostLevel);
            var usual = range is { Good: > 0 } ? range.Good : UsualStatValues.Get(itemText);
            if (isFromGuide && itemText == text) usual = UsualStatValues.Limit(itemText, text, usual);
            var decent = range is { Decent: > 0 } ? Math.Min(range.Decent, usual) : usual * UsualShare;

            // What the player adds is as important as what the guide starts with, or adding it would change nothing.
            var weight = isFromGuide ? importance / (1 + (result.Count * WeightStep)) : importance;
            var wish = options.Wishes.TryGetValue(text, out var chosen) ? chosen : IsNeeded(text) ?? isFromGuide ? UpgradeWish.Nice : UpgradeWish.Skip;
            if (wish == UpgradeWish.Must)
            {
                weight = Math.Max(weight, 1);
            }

            var minimum = options.Minimums.TryGetValue(text, out var least) ? least : Math.Max(1, Math.Floor(decent));
            var allIds = TradeStatIds.AddOtherOrigins(statParser, itemText, ids);
            result.Add(new WantedTradeStat(text, StatName.Get(TradeStatIds.OpenNumbers(itemText)), ids, usual, weight, wish, minimum, isFromGuide)
            {
                ItemText = itemText,
                AllIds = allIds,
                UsefulIds = isPossible && range?.IsRare != true ? ids : allIds,
                Decent = decent,
                IsRare = !isPossible || range is { IsRare: true } || (range == null && possible.Count > 0),
                Resistance = GetResistance(itemText),
            });
        }
    }

    [GeneratedRegex(@"^\s*\+?\s*(\d+(?:\.\d+)?)\s*%?")]
    private static partial Regex SearchedNumberExpression();

    [GeneratedRegex(@"^\+?[^a-z]*to (?:all )?(Fire|Cold|Lightning|Chaos|Elemental) Resistances?$", RegexOptions.IgnoreCase)]
    private static partial Regex ResistanceExpression();
}
