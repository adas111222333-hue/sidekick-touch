using System.Globalization;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Sidekick.Common.Exceptions;
using Sidekick.Common.Notices;
using Sidekick.Modules.Items.Extras;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Round;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Puts a full set of gear together for a build: it collects what is on sale for each slot, and picks what is the best together for the money. The character is
/// made from the guide, so it works for a build the player only thinks about. What was found stays, a look at the game loses nothing.
/// </summary>
/// <param name="finder">Finds items for a slot.</param>
/// <param name="affordable">Finds something else for uniques that cost too much.</param>
/// <param name="advisor">Knows what the build needs.</param>
/// <param name="items">Rates what the player has already.</param>
/// <param name="engine">Works out the numbers of the character.</param>
/// <param name="runner">Goes through the slots within the limits of the trade site.</param>
/// <param name="store">Keeps the set after a restart.</param>
/// <param name="place">Knows what the player bought.</param>
/// <param name="gameData">Knows the gems and what items can have.</param>
/// <param name="market">Knows what uniques cost.</param>
/// <param name="extras">Finds runes and an anoint for the set.</param>
/// <param name="notices">Tells the player when it is done.</param>
/// <param name="logger">The logger.</param>
public sealed class SetBuilder(UpgradeFinder finder, AffordableChoice affordable, IBuildAdvisor advisor, IItemAdvisor items, IDamageEngine engine, ShopRunner runner, SetStore store, ShopPlace place, IBuildGameData gameData, MarketPrices market, ExtraAdviser extras, NoticeBoard notices, ILogger<SetBuilder> logger)
{
    /// <summary>
    /// The most of the money that goes into the main weapon, and into any other slot. One great item can't make up for ten bad ones.
    /// </summary>
    private const double WeaponShare = 0.6;

    private const double OtherShare = 0.35;

    /// <summary>
    /// How often the numbers are worked out again with a better set. They only add up for a set that is close.
    /// </summary>
    private const int Rounds = 7;

    /// <summary>
    /// How many slots change when changing all of them made it worse. For one, the numbers are exact.
    /// </summary>
    private static readonly int[] FewerChanges = [3, 1];

    /// <summary>
    /// How many items stay in a slot of each kind of good ones, after all of them were tried once.
    /// </summary>
    private const int Finalists = 9;

    private const int MostOptions = 8;

    /// <summary>
    /// How often the trade site is asked for one kind of item. There are about twenty kinds, and it only allows thirty searches in five minutes.
    /// </summary>
    private const int MostSearches = 2;

    /// <summary>
    /// From this price on, the cheapest items aren't worth a look when there is a lot of money. Those are found with the resistances.
    /// </summary>
    private const int MuchMoney = 50;

    private const int CheapPart = 25;

    /// <summary>
    /// The points for a weapon that is e times as strong, when the main skill isn't used with it. The other skills of the build are.
    /// </summary>
    private const double SidePoints = 200;

    private const string Life = "+# to maximum Life";

    private const string RarityStat = "#% increased Rarity of Items found";

    /// <summary>
    /// How many levels of skills an item needs at least to be worth a look for them, as a part of the most it can have.
    /// </summary>
    private const double GoodLevels = 0.6;

    /// <summary>
    /// How many uniques that the guide doesn't name are searched. The engine picks them, and each costs one search.
    /// </summary>
    private const int MostUniques = 6;

    private const int MostUniquesPerSlot = 2;

    /// <summary>
    /// About the same as the item in the set is good enough for a search, because the others change with it.
    /// </summary>
    private const double UniqueHope = -0.03;

    /// <summary>
    /// The slots whose items can have item rarity.
    /// </summary>
    private static readonly GearSlot[] RaritySlots = [GearSlot.Helmet, GearSlot.BodyArmour, GearSlot.Gloves, GearSlot.Boots, GearSlot.Amulet, GearSlot.Ring1];

    private const string UniquesKey = "uniques";

    /// <summary>
    /// This part of the money is kept for runes and the anoint. A few of them do more than a slightly better item.
    /// </summary>
    private const double ExtraMoney = 0.05;

    private static readonly string[] UniqueCategories = ["UniqueWeapons", "UniqueArmours", "UniqueAccessories"];

    /// <summary>
    /// What these do is in no calculation: they take over what monsters have, change the loot, or have a new roll of the dice on every item.
    /// </summary>
    private static readonly string[] ChaseNames = ["Headhunter", "Mageblood", "Ingenuity", "Ventor's Gamble", "Temporalis", "Kalandra's Touch", "Dream Fragments"];

    /// <summary>
    /// How many slots are searched again for more resistances.
    /// </summary>
    private const int MostExtraSlots = 4;

    /// <summary>
    /// How often a set is looked at again after sold items were replaced. Each time, only the new ones that weren't seen lately are left.
    /// </summary>
    private const int MostChecks = 5;

    /// <summary>
    /// How many requests it takes to look at one item again.
    /// </summary>
    private const int CheckRequests = 2;

    /// <summary>
    /// After this time, an item is looked at again before it is in a finished set. That happens when a search goes on after a break.
    /// </summary>
    private static readonly TimeSpan OldAge = TimeSpan.FromHours(1);

    private static readonly string[] Resistances = ["+#% to Fire Resistance", "+#% to Cold Resistance", "+#% to Lightning Resistance"];

    private static readonly GearSlot[] AllSlots =
    [
        GearSlot.Weapon1, GearSlot.Offhand1, GearSlot.BodyArmour, GearSlot.Helmet, GearSlot.Gloves, GearSlot.Boots, GearSlot.Amulet, GearSlot.Ring1, GearSlot.Ring2, GearSlot.Belt,
        GearSlot.Weapon2, GearSlot.Offhand2,
    ];

    /// <summary>
    /// These have room for a lot of resistance, those that lose the least with it first.
    /// </summary>
    private static readonly GearSlot[] ResistanceSlots = [GearSlot.Ring1, GearSlot.Belt, GearSlot.Boots, GearSlot.Gloves, GearSlot.Helmet, GearSlot.Amulet, GearSlot.BodyArmour];

    private readonly Lock gate = new();

    private readonly SemaphoreSlim planning = new(1, 1);

    /// <summary>
    /// What is on sale, by what was looked for. Two rings are the same search.
    /// </summary>
    private readonly Dictionary<string, IReadOnlyList<SetItem>> found = [];

    private readonly HashSet<string> searchedAgain = [];

    /// <summary>
    /// What has to be looked for again. The old items stay until there are new ones.
    /// </summary>
    private readonly HashSet<string> outdated = [];

    private readonly Dictionary<GearSlot, string> pins = [];

    private readonly HashSet<string> gone = [];

    private readonly Dictionary<GearSlot, string> tooExpensive = [];

    private IReadOnlyList<ChaseUnique> chase = [];

    private string? subject;

    /// <summary>
    /// Gets what the set is for, or null before that is known.
    /// </summary>
    public SetRequest? Request { get; private set; }

    /// <summary>
    /// Gets the advice for the character that wears the set.
    /// </summary>
    public BuildAdvice? Advice { get; private set; }

    /// <summary>
    /// Gets the best set so far, or null.
    /// </summary>
    public GearSet? Set { get; private set; }

    /// <summary>
    /// Gets a value indicating whether it is putting the set together right now.
    /// </summary>
    public bool IsPlanning { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the numbers of the character can't be worked out, so the set can't be made.
    /// </summary>
    public bool IsFailed { get; private set; }

    /// <summary>
    /// Gets the uniques of the guide that cost too much, by their slot.
    /// </summary>
    public IReadOnlyDictionary<GearSlot, string> TooExpensive
    {
        get
        {
            lock (gate)
            {
                return new Dictionary<GearSlot, string>(tooExpensive);
            }
        }
    }

    /// <summary>
    /// Gets the last set that is kept in a file, or null.
    /// </summary>
    public SetFile? Saved => store.Current;

    /// <summary>
    /// Gets what came out when the items were looked at again, or null when nobody asked for that yet.
    /// </summary>
    public SetCheck? LastCheck { get; private set; }

    /// <summary>
    /// Gets when all items of the set were on sale for sure, or null when there is nothing left to buy.
    /// </summary>
    public DateTimeOffset? SeenAt => Set == null ? null : GetToBuy(Set).Select(x => (DateTimeOffset?)x.Item.SeenAt).Min();

    /// <summary>
    /// Gets uniques for the money that no calculation can judge.
    /// </summary>
    public IReadOnlyList<ChaseUnique> Chase => chase;

    /// <summary>
    /// Raised when anything changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets what goes through the slots. It doesn't belong to a page, since it takes minutes and nobody stays on one page for so long.
    /// </summary>
    public ShopRunner Runner => runner;

    /// <summary>
    /// Gets a value indicating whether it still works on the set.
    /// </summary>
    public bool IsBusy { get; private set; }

    /// <summary>
    /// Gets how many different items were found so far.
    /// </summary>
    public int FoundCount
    {
        get
        {
            lock (gate)
            {
                return found.Values.SelectMany(x => x).DistinctBy(x => x.Id).Count();
            }
        }
    }

    /// <summary>
    /// Searches the slots that are left and puts the set together. When the resistances aren't high enough with that, it looks for more of them.
    /// </summary>
    public Task RunAsync() => WorkAsync(async start =>
    {
        await runner.RunAsync(Left, x => x.GetName(), (slot, token) => Task.Run(() => FindAsync(slot, token), token));
        if (subject != start || !IsStarted) return;

        await PlanAsync(CancellationToken.None);

        // Stopped by the player, so this is what there is.
        if (subject != start || Left.Count > 0) return;

        await FindUniquesAsync(start);
        if (subject != start || Left.Count > 0) return;

        await FindMoreResistancesAsync(start);
        if (Set is { } done && subject == start) notices.Add(new Notice(NoticeKind.Done, "Your full set is ready", string.Create(CultureInfo.InvariantCulture, $"{done.Profile.Numbers.Damage:#,0} damage, {done.Profile.Numbers.HitPool:#,0} toughness, {done.Price:0} ex"), "/gear/set"));
        if (Set != null && GetToBuy(Set).Any(x => DateTimeOffset.Now - x.Item.SeenAt > OldAge)) await CheckAsync(start, DateTimeOffset.Now - OldAge);
    });

    /// <summary>
    /// Looks whether the items of the set are still on sale, and for how much. Sold ones are replaced with new ones.
    /// </summary>
    public Task RefreshAsync() => WorkAsync(start => CheckAsync(start, DateTimeOffset.Now));

    /// <summary>
    /// Searches all slots again. What was found stays until there is something new, so nothing is lost when the player stops it.
    /// </summary>
    public Task SearchAgainAsync()
    {
        if (IsBusy) return Task.CompletedTask;

        lock (gate)
        {
            outdated.UnionWith(found.Keys);
            searchedAgain.Clear();
        }

        return RunAsync();
    }

    private async Task FindMoreResistancesAsync(string? start)
    {
        if (GetExtraSlots() is not { Count: > 0 } extra) return;

        await runner.RunAsync(extra, x => $"{x.GetName()} with more resistance", (slot, token) => Task.Run(() => FindResistancesAsync(slot, token), token));
        if (subject == start) await PlanAsync(CancellationToken.None);
    }

    /// <summary>
    /// Goes on until everything in the set was on sale after a time.
    /// </summary>
    private async Task CheckAsync(string? start, DateTimeOffset since)
    {
        LastCheck = null;
        var (sold, changed) = (0, 0);
        var searched = new HashSet<string>();
        for (var i = 0; i < MostChecks; i++)
        {
            if (subject != start || Set is not { } set) return;

            var old = GetToBuy(set).Where(x => x.Item.SeenAt < since).ToList();
            if (old.Count == 0) break;

            var (soldBefore, changedBefore) = (sold, changed);
            await runner.RunAsync(old, x => $"{x.Slot.GetName()} of your set, if it is still there", LookAgainAsync, requests: CheckRequests);
            var isStopped = runner.Done < runner.Total;
            if (subject != start) return;

            if (sold > soldBefore && !isStopped)
            {
                await runner.RunAsync(Left, x => $"another {x.GetName()}", (slot, token) => Task.Run(() => FindAsync(slot, token), token));
                isStopped = runner.Done < runner.Total;
            }

            if (sold > soldBefore || changed > changedBefore) await PlanAsync(CancellationToken.None);
            if (sold > soldBefore && !isStopped && subject == start) await FindMoreResistancesAsync(start);
            if (isStopped) return;
        }

        LastCheck = new SetCheck(sold, changed);
        Save();

        async Task LookAgainAsync((GearSlot Slot, SetItem Item) entry, CancellationToken token)
        {
            var (slot, item) = entry;
            var offer = await finder.LookAgainAsync(item.Offer!, token);
            if (subject != start) return;

            if (offer == null)
            {
                sold++;
                Remove(item.Id);

                // Once is enough, there won't be more of them a minute later.
                lock (gate)
                {
                    if (searched.Add(GetKey(slot))) outdated.Add(GetKey(slot));
                }

                return;
            }

            if (Math.Abs((offer.Price ?? item.Price) - item.Price) > 0.005 * item.Price) changed++;
            Replace(item with { Offer = offer, Price = offer.Price ?? item.Price, SeenAt = DateTimeOffset.Now });
        }
    }

    /// <summary>
    /// What the player still has to buy.
    /// </summary>
    private IEnumerable<(GearSlot Slot, SetItem Item)> GetToBuy(GearSet set) => set.Items.Where(x => x.Value is { Offer: not null } item && !place.Bought.Contains(item.Id)).Select(x => (x.Key, x.Value!));

    private void Replace(SetItem item)
    {
        lock (gate)
        {
            foreach (var key in found.Keys.ToList()) found[key] = found[key].Select(x => x.Id == item.Id ? item : x).ToList();
            if (Set is { } set) Set = set with { Items = set.Items.ToDictionary(x => x.Key, x => x.Value?.Id == item.Id ? item : x.Value) };
        }

        Save();
        Changed?.Invoke();
    }

    /// <summary>
    /// Does something that takes minutes, and only one such thing at a time.
    /// </summary>
    private async Task WorkAsync(Func<string?, Task> work)
    {
        if (IsBusy) return;

        IsBusy = true;
        LastCheck = null;
        runner.Changed += Raise;
        try
        {
            await work(subject);
        }
        catch (Exception e)
        {
            logger.LogError(e, "[Set] The set could not be finished.");
        }
        finally
        {
            runner.Changed -= Raise;
            IsBusy = false;
            Raise();
        }

        void Raise() => Changed?.Invoke();
    }

    /// <summary>
    /// Gets the slots of the set, the most important first.
    /// </summary>
    public IReadOnlyList<GearSlot> Slots => Advice is not { } advice ? [] : AllSlots.Where(x => IsUsed(advice, x)).ToList();

    /// <summary>
    /// Gets the slots that weren't searched yet. Those with the same search are only there once.
    /// </summary>
    public IReadOnlyList<GearSlot> Left
    {
        get
        {
            lock (gate)
            {
                return Slots.Where(x => !found.ContainsKey(GetKey(x)) || outdated.Contains(GetKey(x))).DistinctBy(GetKey).ToList();
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the uniques that the guide doesn't name are still missing in the choices.
    /// </summary>
    public bool CanTryUniques
    {
        get
        {
            lock (gate)
            {
                return Set != null && Request is { IsTryingUniques: true } && !searchedAgain.Contains(UniquesKey);
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether some slots were searched already.
    /// </summary>
    public bool IsStarted
    {
        get
        {
            lock (gate)
            {
                return found.Count > 0;
            }
        }
    }

    /// <summary>
    /// Says what the set is for. Another build, level or amount of money makes it start again, everything else only picks again.
    /// </summary>
    /// <param name="request">What it is for.</param>
    public void Prepare(SetRequest request)
    {
        var next = string.Create(CultureInfo.InvariantCulture, $"{request.Guide.Id}|{request.StageId}|{request.Level}|{(request.Money is { } money ? $"{money:0.##} {request.Currency}" : $"{request.Budget:0}")}");
        var isOther = false;
        lock (gate)
        {
            if (Request != null && next == subject && request.Goal == Request.Goal && request.Own.Count == Request.Own.Count && request.IsPlayed == Request.IsPlayed && request.Played?.Code == Request.Played?.Code && request.Played?.Passives.Count == Request.Played?.Passives.Count && request.MainSkill == Request.MainSkill && request.Rarity == Request.Rarity && request.IsTryingUniques == Request.IsTryingUniques && (request.Budget <= 0 || Math.Abs(request.Budget - Request.Budget) < 0.01)) return;

            isOther = next != subject;
            subject = next;

            // What was searched without rarity has none, and a search for it finds other items. The old ones stay as choices.
            if (!isOther && Request != null && request.Rarity > Request.Rarity) outdated.UnionWith(found.Keys.Where(IsForRarity));

            // Without the rates of the currencies, the money is still worth what it was before.
            if (request.Budget <= 0 && !isOther && Request != null) request = request with { Budget = Request.Budget };
            if (isOther)
            {
                found.Clear();
                searchedAgain.Clear();
                outdated.Clear();
                pins.Clear();
                gone.Clear();
                tooExpensive.Clear();
                chase = [];
                Set = null;
                IsFailed = false;
                LastCheck = null;
                if (store.Current is { } saved && saved.Subject == next)
                {
                    Restore(saved);
                    if (request.Budget <= 0) request = request with { Budget = saved.Budget };
                }
            }
        }

        // Without any gear, since the set is all it wears.
        var character = new CharacterState
        {
            Id = "set",
            Name = request.Guide.Name,
            ClassName = request.Guide.ClassName,
            Ascendancy = request.Guide.Ascendancy,
            Level = request.Level,
            ReachedEndgame = request.Level >= 65,
            PinnedStageId = request.StageId,
        };
        if (isOther) runner.Stop();
        if (isOther) Advice = advisor.GetAdvice(request.Guide, character);
        Request = request;
        Changed?.Invoke();
    }

    /// <summary>
    /// Looks for what is on sale for a slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task FindAsync(GearSlot slot, CancellationToken cancellationToken)
    {
        if (Advice is not { } advice || Request is not { } request) return;

        var start = subject;
        var key = GetKey(slot);
        var budget = GetBudget(slot, request);
        var options = new UpgradeOptions { MostSearches = MostSearches, MinimumPrice = budget >= MuchMoney ? budget / CheapPart : null };
        if (!slot.IsWeapon())
        {
            // Items with resistances have a search of their own. Together, everything would have a bit of them, and the set far too much.
            foreach (var stat in finder.GetStats(slot, options, advice).Where(x => IsElemental(x.Resistance))) options.Wishes[stat.Text] = UpgradeWish.Skip;
            options.Wishes.TryAdd(Life, UpgradeWish.Nice);
            if (request.Rarity != SetRarity.None && CanHave(slot, advice, RarityStat)) options.Wishes[RarityStat] = UpgradeWish.Nice;
        }

        var offers = new List<UpgradeOffer>();
        var choices = finder.GetChoices(slot, advice);
        var (cheaper, expensive) = await affordable.GetAsync(slot, options, advice, budget, cancellationToken);
        if (choices.Count > 0 && choices[0].IsUnique)
        {
            if (expensive == null) offers.AddRange((await finder.FindAsync(slot, budget, options, advice, cancellationToken)).Offers);

            options.Choice = cheaper ?? choices.FirstOrDefault(x => !x.IsUnique).Id;
        }

        if (options.Choice != null || offers.Count == 0) offers.AddRange((await finder.FindAsync(slot, budget, options, advice, cancellationToken)).Offers);

        if (ResistanceSlots.Contains(slot)) offers.AddRange((await finder.FindAsync(slot, budget, GetResistanceOptions(slot, advice), advice, cancellationToken)).Offers);

        if (LevelStat.Find(gameData, advice.Stage, slot) is { } levels) offers.AddRange(await FindWithAsync(levels, GoodLevels));
        if (request.Rarity == SetRarity.Lots && !slot.IsWeapon()) offers.AddRange(await FindWithAsync(RarityStat, GoodLevels));

        Keep(start, key, offers);
        if (expensive == null) return;

        lock (gate)
        {
            if (subject == start) tooExpensive[slot] = expensive;
        }

        // Items that have a lot of one stat, whatever the others are. Next to the usual ones, the engine decides what is better.
        async Task<IReadOnlyList<UpgradeOffer>> FindWithAsync(string text, double share)
        {
            var special = new UpgradeOptions { MostSearches = 1, Choice = options.Choice, MinimumPrice = options.MinimumPrice };
            if (GetRange(slot, advice, text) is not { } range) return [];

            foreach (var (stat, wish) in options.Wishes) special.Wishes[stat] = wish;
            special.Wishes[text] = UpgradeWish.Must;
            special.Minimums[text] = Math.Max(1, Math.Floor(range.Highest * share));
            return (await finder.FindAsync(slot, budget, special, advice, cancellationToken)).Offers;
        }
    }

    private bool CanHave(GearSlot slot, BuildAdvice advice, string text) => GetRange(slot, advice, text) != null;

    /// <summary>
    /// What the kind of item the guide wants in a slot can have of a stat, or null when it can't have it.
    /// </summary>
    private StatRange? GetRange(GearSlot slot, BuildAdvice advice, string text)
    {
        var stat = finder.GetStats(slot, new UpgradeOptions { Choice = finder.GetChoices(slot, advice) is { Count: > 0 } choices && choices[0].IsUnique ? UpgradeOptions.Rare : null, Wishes = { [text] = UpgradeWish.Must } }, advice).FirstOrDefault(x => x.Text == text);
        if (stat == null || stat.IsRare) return null;

        return gameData.GetStatRange(finder.GetItemClass(slot, advice), TradeStatIds.GetNumbers(stat.TradeIds), advice.Character.Level);
    }

    private static bool IsForRarity(string key) => RaritySlots.Any(x => key.StartsWith(x.ToString(), StringComparison.Ordinal));

    /// <summary>
    /// Lets the engine try every unique that the money is enough for, and looks for the best ones on the trade site.
    /// </summary>
    private async Task FindUniquesAsync(string? start)
    {
        if (Request is not { IsTryingUniques: true } request || Advice is not { } advice || Set is not { } set || searchedAgain.Contains(UniquesKey)) return;

        IReadOnlyList<UniqueTry> wanted;
        IsPlanning = true;
        Changed?.Invoke();
        try
        {
            wanted = await Task.Run(() => ChooseUniquesAsync(request, advice, set));
        }
        finally
        {
            IsPlanning = false;
            Changed?.Invoke();
        }

        if (subject != start) return;

        if (wanted.Count > 0)
        {
            await runner.RunAsync(wanted, x => x.Name, async (unique, token) =>
            {
                var offers = await Task.Run(() => finder.FindUniqueAsync(unique.Slot, unique.Name, unique.BaseType, (int)Math.Ceiling(request.Budget), advice, token), token);
                Keep(start, GetKey(unique.Slot), offers, isExtra: true);
            }, requests: CheckRequests);
            if (runner.Done < runner.Total) return;
        }

        lock (gate)
        {
            if (subject == start) searchedAgain.Add(UniquesKey);
        }

        if (wanted.Count > 0 && subject == start) await PlanAsync(CancellationToken.None);
        else Save();
    }

    private async Task<IReadOnlyList<UniqueTry>> ChooseUniquesAsync(SetRequest request, BuildAdvice advice, GearSet set)
    {
        var prices = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in UniqueCategories)
        {
            try
            {
                foreach (var entry in await market.GetAsync(MarketCategory.Get(type, false)))
                {
                    if (entry.Price is { } price && (double)price <= request.Budget) prices[entry.Name] = Math.Min((double)price, prices.GetValueOrDefault(entry.Name, double.MaxValue));
                }
            }
            catch (Exception e) when (e is SidekickException or HttpRequestException)
            {
                logger.LogWarning(e, "[Set] No prices for {Type}.", type);
            }
        }

        // Where the guide wants a unique, it has a reason. The others are free.
        var slots = Slots.Where(x => !IsPinned(x) && advice.Stage.GetGear(x).All(y => y.UniqueName == null) && x is not (GearSlot.Ring3 or GearSlot.Weapon3 or GearSlot.Offhand3)).ToList();
        var names = prices.Keys.ToList();
        if (names.Count == 0 || slots.Count == 0) return [];

        var character = CreateCharacter(request, advice) with { MainSkill = set.Profile.Skill?.Name, OtherSkill = set.Profile.Other?.Name ?? "" };
        var gear = set.Items.Where(x => x.Value != null).ToDictionary(x => x.Key, x => x.Value!.Text);
        var rating = new SetRating(request.Goal, request.Rarity);
        if (await engine.TryUniquesAsync(new Outfit(character, gear), slots, names) is not { } tried) return [];

        chase = tried
            .Where(x => ChaseNames.Contains(x.Name, StringComparer.OrdinalIgnoreCase))
            .DistinctBy(x => x.Name)
            .Select(x => new ChaseUnique(x.Slot, x.Name, x.BaseType, x.Lines, prices[x.Name]))
            .OrderByDescending(x => x.Price)
            .ToList();

        var now = set.Bare ?? set.Profile.Numbers;
        return tried
            .Where(x => advice.Needs.GetValueOrDefault(x.Slot)?.ItemClass is not { } needed || needed == gameData.FindUnique(x.Name)?.ItemClass)
            .Select(x => (Try: x, Gain: GetGain(x)))
            .Where(x => x.Gain > UniqueHope)
            .OrderByDescending(x => x.Gain)
            .DistinctBy(x => x.Try.Name)
            .GroupBy(x => x.Try.Slot)
            .SelectMany(x => x.Take(MostUniquesPerSlot))
            .OrderByDescending(x => x.Gain)
            .Take(MostUniques)
            .Select(x => x.Try)
            .ToList();

        // Other slots can bring the resistances it lacks, but not for nothing. And what it costs is missing somewhere else.
        double GetGain(UniqueTry unique)
        {
            var worn = set.Items.GetValueOrDefault(unique.Slot);
            var points = worn == null ? 0 : worn.Score + rating.GetRarityScore(worn.Rarity);
            var with = (rating.Get(unique.Numbers, 0) + rating.GetWithoutShortage(unique.Numbers, 0)) / 2;
            var without = (rating.Get(now, points) + rating.GetWithoutShortage(now, points)) / 2;
            return with - without - (0.2 * (prices[unique.Name] - (worn?.Price ?? 0)) / Math.Max(1, request.Budget));
        }
    }

    /// <summary>
    /// Gets the slots to search again when the resistances aren't high enough with what was found.
    /// </summary>
    public IReadOnlyList<GearSlot> GetExtraSlots()
    {
        if (Set == null || SetShortage.Of(Set.Profile.Numbers).Elemental < 1) return [];

        lock (gate)
        {
            return ResistanceSlots.Where(x => Slots.Contains(x) && !searchedAgain.Contains(GetKey(x)) && !pins.ContainsKey(x)).Take(MostExtraSlots).ToList();
        }
    }

    /// <summary>
    /// Looks for items that have mostly resistances, whatever else they lack.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task FindResistancesAsync(GearSlot slot, CancellationToken cancellationToken)
    {
        if (Advice is not { } advice || Request is not { } request) return;

        var start = subject;
        var options = GetResistanceOptions(slot, advice);

        // Nothing but resistances this time.
        foreach (var stat in finder.GetStats(slot, options, advice).Where(x => !IsElemental(x.Resistance))) options.Wishes[stat.Text] = UpgradeWish.Skip;

        var offers = (await finder.FindAsync(slot, GetBudget(slot, request), options, advice, cancellationToken)).Offers;
        lock (gate)
        {
            if (subject == start) searchedAgain.Add(GetKey(slot));
        }

        Keep(start, GetKey(slot), offers);
    }

    /// <summary>
    /// Puts the best set together from what was found so far.
    /// </summary>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task PlanAsync(CancellationToken cancellationToken)
    {
        await planning.WaitAsync(cancellationToken);
        var start = subject;
        IsPlanning = true;
        Changed?.Invoke();
        try
        {
            if (Advice is not { } advice || Request is not { } request) return;

            var set = await Task.Run(() => CreateAsync(advice, request, cancellationToken), cancellationToken);
            if (subject != start) return;

            IsFailed = set == null;
            if (set != null) Set = set;
            Save();
        }
        finally
        {
            IsPlanning = false;
            planning.Release();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Keeps an item in the set, whatever else changes, or lets it go again.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="id">The id of the item, or null to let the app choose.</param>
    public void Pin(GearSlot slot, string? id)
    {
        lock (gate)
        {
            if (id == null) pins.Remove(slot);
            else pins[slot] = id;
        }

        Save();
    }

    /// <summary>
    /// Whether the player chose what is in a slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    public bool IsPinned(GearSlot slot)
    {
        lock (gate)
        {
            return pins.ContainsKey(slot);
        }
    }

    /// <summary>
    /// Takes an item out for good, because somebody else bought it.
    /// </summary>
    /// <param name="id">The id of the item.</param>
    public void Remove(string id)
    {
        lock (gate)
        {
            gone.Add(id);
            foreach (var slot in pins.Where(x => x.Value == id).Select(x => x.Key).ToList()) pins.Remove(slot);
        }

        Save();
    }

    private void Keep(string? start, string key, IEnumerable<UpgradeOffer> offers, bool isExtra = false)
    {
        var good = offers
            .Where(x => x is { Price: not null, Item: not null })
            .Select(x => new SetItem(x.Result.Id ?? x.Text, x.Text, x.Item!, x.Price!.Value, x.Item!.IsUnique ? isExtra ? 0 : 100 : x.Score, x) { IsExtra = isExtra })
            .ToList();
        lock (gate)
        {
            // The player can have changed the money while this was on its way.
            if (subject != start) return;

            // New ones first, they have the price of now.
            var before = found.GetValueOrDefault(key) ?? [];
            if (!isExtra && outdated.Remove(key) && good.Count > 0) before = before.Where(x => x.IsExtra || pins.ContainsValue(x.Id) || place.Bought.Contains(x.Id) || Set?.Items.Values.Any(y => y?.Id == x.Id) == true).ToList();
            found[key] = good.Concat(before).DistinctBy(x => x.Id).ToList();
        }

        Save();
        Changed?.Invoke();
    }

    /// <summary>
    /// Writes everything into the file. That happens after each slot, so a crash costs one search and not all of them.
    /// </summary>
    private void Save()
    {
        SetFile file;
        lock (gate)
        {
            if (Request is not { } request || subject == null || found.Count == 0) return;

            var inSet = Set == null ? [] : Set.Items.Values.Concat(Set.Options.Values.SelectMany(x => x).Select(x => x.Item)).OfType<SetItem>();
            file = new SetFile
            {
                Subject = subject,
                GuideId = request.Guide.Id,
                StageId = request.StageId,
                Level = request.Level,
                Budget = request.Budget,
                Money = request.Money,
                Currency = request.Currency,
                Goal = request.Goal,
                MainSkill = request.MainSkill,
                IsUsingOwnGear = place.IsUsingOwnGear,
                IsForGuide = place.IsSetForGuide,
                Rarity = request.Rarity,
                IsWithoutUniques = !request.IsTryingUniques,
                Chase = chase,
                Items = found.Values.SelectMany(x => x).Concat(inSet).DistinctBy(x => x.Id).Select(SetFileItem.From).ToList(),
                Found = found.ToDictionary(x => x.Key, x => (IReadOnlyList<string>)x.Value.Select(y => y.Id).ToList()),
                Outdated = [.. outdated],
                SearchedAgain = [.. searchedAgain],
                Pins = new Dictionary<GearSlot, string>(pins),
                Gone = [.. gone],
                Bought = [.. place.Bought],
                TooExpensive = new Dictionary<GearSlot, string>(tooExpensive),
                Pick = Set == null ? null : SetFilePick.From(Set),
            };
        }

        store.Save(file);
    }

    private void Restore(SetFile file)
    {
        var all = file.Items.ToDictionary(x => x.Id, x => x.ToItem());
        foreach (var (key, ids) in file.Found) found[key] = ids.Where(all.ContainsKey).Select(x => all[x]).ToList();
        foreach (var (slot, id) in file.Pins) pins[slot] = id;
        foreach (var (slot, name) in file.TooExpensive) tooExpensive[slot] = name;
        outdated.UnionWith(file.Outdated);
        searchedAgain.UnionWith(file.SearchedAgain);
        gone.UnionWith(file.Gone);
        place.Bought.UnionWith(file.Bought);
        chase = file.Chase;
        Set = file.Pick?.ToSet(all);
    }

    private static PlannedCharacter CreateCharacter(SetRequest request, BuildAdvice advice) => new()
    {
        Key = request.IsPlayed ? $"played|{GetVersion(request.Played)}|{request.Level}" : $"{request.Guide.Id}|{advice.Stage.Id}|{request.Level}|{GetVersion(request.Played)}",
        ClassName = request.Guide.ClassName,
        Ascendancy = request.Guide.Ascendancy,
        Level = request.Level,
        Stage = advice.Stage,
        MainSkill = request.MainSkill,
        Played = request.Played,
        IsPlayed = request.IsPlayed,
    };

    /// <summary>
    /// Gets a text that is another one as soon as the character changed in a way that matters here.
    /// </summary>
    private static string? GetVersion(CharacterState? played) => played == null ? null : $"{played.Id}|{played.Code?.GetHashCode()}|{played.Passives.Count}|{played.Equipment.Values.Aggregate(0, (sum, x) => sum ^ x.GetHashCode())}";

    /// <summary>
    /// Gets the character of the set with everything it wears, to work out more about it. Null before there is a set.
    /// </summary>
    public Outfit? GetOutfit() => Set is { } set && Request is { } request && Advice is { } advice
        ? new Outfit(CreateCharacter(request, advice) with { MainSkill = set.Profile.Skill?.Name, OtherSkill = set.Profile.Other?.Name ?? "" }, ItemTextExtras.Apply(set.Items.Where(x => x.Value != null).ToDictionary(x => x.Key, x => x.Value!.Text), set.Extras?.Picks ?? []))
        : null;

    /// <summary>
    /// Finds the skill the build is about. Authors give it the most supports, and only between those with about as many the damage decides. The strongest
    /// number alone can be a skill that is only there to set something up.
    /// </summary>
    private static EngineSkill? FindMain(BuildStage stage, DamageProfile profile)
    {
        var supports = stage.Skills.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.Max(y => y.Supports.Count), StringComparer.OrdinalIgnoreCase);
        var own = profile.Skills.Where(x => x.Damage > 0 && supports.ContainsKey(x.Name)).ToList();
        if (own.Count == 0) return profile.Skill;

        var most = own.Max(x => supports[x.Name]);
        return own.Where(x => supports[x.Name] >= most - 1).MaxBy(x => x.Damage);
    }

    private async Task<GearSet?> CreateAsync(BuildAdvice advice, SetRequest request, CancellationToken cancellationToken)
    {
        var character = CreateCharacter(request, advice);
        if (await engine.PlanAsync(character, new Dictionary<GearSlot, string>(), cancellationToken) is not { } bare) return null;

        var slots = Slots;
        var choices = slots.Select(x => GetChoices(x, advice, request)).ToList();
        var rating = new SetRating(request.Goal, request.Rarity);
        var money = request.Budget * (1 - ExtraMoney);
        var solver = new SetSolver(rating, money);

        // A first guess from what is written on the items. Without a weapon, there is no damage that could get better.
        var guess = slots.Select((slot, i) => (IReadOnlyList<SetOption>)choices[i].Select(x => new SetOption(slot, x, Guess(bare.Numbers, slot, x))).ToList()).ToList();
        var picks = solver.Solve(bare.Numbers, choices.Select(x => x.Count - 1).ToArray(), guess, slots.Count);

        // The strongest skill can be another one with other gear, and then the numbers can't be compared. So the first real set decides, for both weapon sets.
        if (await WearAsync(picks) is { } first)
        {
            var own = advice.Stage.Skills.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var main = request.MainSkill == null ? FindMain(advice.Stage, first) : first.Skill;
            var other = first.Skills.Where(x => own.Contains(x.Name) && x.Set != 0 && main is { Set: not 0 } && x.Set != main.Set).MaxBy(x => x.Damage);
            character = character with { MainSkill = main?.Name ?? request.MainSkill, OtherSkill = other?.Name ?? "" };
        }

        (int[] Picks, DamageProfile Profile, double Value, List<IReadOnlyList<SetOption>> Options)? best = null;
        var isSide = new bool[slots.Count];
        for (var round = 0; round < Rounds; round++)
        {
            if (await WearAsync(picks) is not { } profile) break;

            // Only the weapons the skill is used with change its damage. That stays the same for all sets.
            if (round == 0) await FindSidesAsync(picks);

            var value = Rate(profile, picks);
            if (best is { } last && value <= last.Value + 1e-6)
            {
                if (picks.SequenceEqual(last.Picks)) break;

                // Too much at once. The numbers of the last set are right for a few changes.
                var isFound = false;
                foreach (var changes in FewerChanges)
                {
                    picks = solver.Solve(last.Profile.Numbers, last.Picks, last.Options, changes);
                    if (picks.SequenceEqual(last.Picks) || await WearAsync(picks) is not { } smaller) break;

                    (profile, value) = (smaller, Rate(smaller, picks));
                    isFound = value > last.Value + 1e-6;
                    if (isFound) break;
                }

                if (!isFound) break;
            }

            if (await TryAllAsync(picks) is not { } options) break;

            if (round == 0) (picks, options) = Narrow(picks, options);

            best = (picks, profile, value, options);
            picks = solver.Solve(profile.Numbers, picks, options, slots.Count);
            if (picks.SequenceEqual(best.Value.Picks)) break;
        }

        if (best is not { } final) return null;

        logger.LogInformation("[Set] {Damage:0} damage, {HitPool:0} toughness, {Fire:0}/{Cold:0}/{Lightning:0} resistances.", final.Profile.Numbers.Damage, final.Profile.Numbers.HitPool, final.Profile.Numbers.FireTotal, final.Profile.Numbers.ColdTotal, final.Profile.Numbers.LightningTotal);
        var chosen = slots.Select((x, i) => (Slot: x, Item: choices[i][final.Picks[i]])).ToDictionary(x => x.Slot, x => x.Item);
        var price = chosen.Values.Sum(x => x?.Price ?? 0);
        var (finished, plan) = await FinishAsync();
        return new GearSet(chosen, finished, final.Value, slots.Select((slot, i) => (slot, Options: (IReadOnlyList<SetOption>)final.Options[i]
                .Where(x => x.Item != null && x.Item != chosen[slot] && price - (chosen[slot]?.Price ?? 0) + x.Item.Price <= request.Budget)
                .OrderByDescending(x => rating.Get(x.Numbers, x.Points))
                .Take(MostOptions)
                .ToList()))
            .ToDictionary(x => x.slot, x => x.Options)) { Extras = plan, Bare = final.Profile.Numbers, Before = await GetBeforeAsync(), IsPlayed = request.IsPlayed };

        // The gear of now on the same character, or nobody could tell whether the set is better.
        async Task<CharacterNumbers?> GetBeforeAsync() =>
            request.Played?.Equipment is { Count: > 0 } worn && await engine.PlanAsync(character, worn, cancellationToken) is { Numbers.Damage: > 0 } now ? now.Numbers : null;

        // Runes and the anoint come last, since they fit any item.
        async Task<(DamageProfile Profile, ExtraPlan? Plan)> FinishAsync()
        {
            var gear = GetGear(final.Picks);
            var wanted = advice.Stage.Gear.Select(x => x.Anointment).OfType<string>().ToList();
            var found = await extras.GetAsync(new Outfit(character, gear), final.Profile.Numbers, rating, request.Budget - price, wanted, cancellationToken);
            if (found is not { Picks.Count: > 0 } || await engine.PlanAsync(character, ItemTextExtras.Apply(gear, found.Picks), cancellationToken) is not { } better) return (final.Profile, null);

            // Together they can do less than each of them alone.
            return rating.Get(better.Numbers, 0) > rating.Get(final.Profile.Numbers, 0) ? (better, found) : (final.Profile, null);
        }

        Dictionary<GearSlot, string> GetGear(int[] numbers) => slots.Select((x, i) => (Slot: x, Item: choices[i][numbers[i]])).Where(x => x.Item != null).ToDictionary(x => x.Slot, x => x.Item!.Text);

        Task<DamageProfile?> WearAsync(int[] numbers) => engine.PlanAsync(character, GetGear(numbers), cancellationToken);

        double Rate(DamageProfile profile, int[] numbers) => rating.Get(profile.Numbers, numbers.Select((x, i) => GetPoints(i, choices[i][x])).Sum(), numbers.Select((x, i) => choices[i][x]?.RuneSockets ?? 0).Sum());

        // Trying takes time, and most items will never be in the set. The good ones are those that are strong, those that are strong for their price, and
        // those that have what others lack.
        (int[] Picks, List<IReadOnlyList<SetOption>> Options) Narrow(int[] numbers, List<IReadOnlyList<SetOption>> options)
        {
            var next = new int[numbers.Length];
            for (var i = 0; i < numbers.Length; i++)
            {
                var all = options[i];
                var kept = new HashSet<int> { numbers[i], all.Count - 1 };
                Take(x => rating.Get(x.Numbers, x.Points));
                Take(x => rating.GetWithoutShortage(x.Numbers, x.Points));
                Take(x => rating.GetWithoutShortage(x.Numbers, x.Points) - (0.3 * Math.Log10(Math.Max(1, x.Item?.Price ?? 0))));
                Take(x => x.Numbers.FireTotal + x.Numbers.ColdTotal + x.Numbers.LightningTotal);
                Take(x => x.Numbers.HitPool);
                var order = kept.Order().ToList();
                next[i] = order.IndexOf(numbers[i]);
                options[i] = order.Select(x => all[x]).ToList();
                choices[i] = order.Select(x => choices[i][x]).ToList();

                void Take(Func<SetOption, double> value) => kept.UnionWith(Enumerable.Range(0, all.Count).OrderByDescending(x => value(all[x])).Take(Finalists));
            }

            return (next, options);
        }

        double GetPoints(int slot, SetItem? item) => item == null ? 0 : item.Score + rating.GetRarityScore(item.Rarity) + (isSide[slot] && item.Item.Numbers.DamagePerSecond > 1 ? SidePoints * Math.Log(item.Item.Numbers.DamagePerSecond / 100) : 0);

        async Task FindSidesAsync(int[] numbers)
        {
            var gear = GetGear(numbers);
            for (var i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsWeapon() || !gear.ContainsKey(slots[i])) continue;

                // Without the weapon the damage is the same, so it is for something else.
                if (await engine.TryInPlaceAsync(character, gear, slots[i], [string.Empty, gear[slots[i]]], cancellationToken) is [{ } without, { } with]) isSide[i] = Math.Abs(without.CombinedDamage - with.CombinedDamage) < 0.5;
            }
        }

        async Task<List<IReadOnlyList<SetOption>>?> TryAllAsync(int[] numbers)
        {
            var gear = GetGear(numbers);
            var result = new List<IReadOnlyList<SetOption>>();
            for (var i = 0; i < slots.Count; i++)
            {
                if (await engine.TryInPlaceAsync(character, gear, slots[i], choices[i].Select(x => x?.Text ?? string.Empty).ToList(), cancellationToken) is not { } tried) return null;

                // What can't be put on stays an option that is never chosen, so that the numbers of the options stay the same.
                result.Add(choices[i].Select((x, j) => new SetOption(slots[i], x, tried[j] ?? new CharacterNumbers { FireTotal = -500, FreeSpirit = -500 }) { Points = GetPoints(i, x) }).ToList());
            }

            return result;
        }
    }

    /// <summary>
    /// Everything that can go into a slot, and last nothing at all.
    /// </summary>
    private List<SetItem?> GetChoices(GearSlot slot, BuildAdvice advice, SetRequest request)
    {
        List<SetItem?> result;
        string? pin;
        lock (gate)
        {
            pin = pins.GetValueOrDefault(slot);
            result = [.. (found.GetValueOrDefault(GetKey(slot)) ?? []).Where(x => !gone.Contains(x.Id) && x.Price <= request.Budget && (request.IsTryingUniques || !x.IsExtra) && x.Item.RequiredLevel <= request.Level)];
        }

        if (request.Own.GetValueOrDefault(slot) is { } text && items.Evaluate(text, advice.Guide, advice.Character, advice.Stage) is { Item: { } own } verdict && own.RequiredLevel <= request.Level && Fits(own))
        {
            result.Add(new SetItem($"own {slot}", text, own, 0, verdict.Slots.FirstOrDefault(x => x.Slot == slot)?.Score ?? 0, null));
        }

        if (pin != null && result.FirstOrDefault(x => x?.Id == pin) is { } pinned) return [pinned];

        result.Add(null);
        return result;

        bool Fits(CopiedItem item) => advice.Needs.GetValueOrDefault(slot)?.GetMisfit(item) == null;
    }

    private static CharacterNumbers Guess(CharacterNumbers bare, GearSlot slot, SetItem? item)
    {
        if (item == null) return bare;

        var values = ResistanceValues.Of(item.Item);
        var damage = slot.IsWeapon() && item.Item.Numbers.DamagePerSecond > 0 ? Math.Log(item.Item.Numbers.DamagePerSecond) : 0;
        return bare with
        {
            Damage = Math.Max(1, bare.Damage) * Math.Exp(damage),
            OtherDamage = null,
            HitPool = Math.Max(1, bare.HitPool) * Math.Exp(0.15 * item.Score / 100),
            FireTotal = bare.FireTotal + values.Fire,
            ColdTotal = bare.ColdTotal + values.Cold,
            LightningTotal = bare.LightningTotal + values.Lightning,
            ChaosTotal = bare.ChaosTotal + values.Chaos,
        };
    }

    private static bool IsElemental(string? resistance) => resistance is "Fire" or "Cold" or "Lightning";

    /// <summary>
    /// Resistances next to what the guide wants.
    /// </summary>
    private UpgradeOptions GetResistanceOptions(GearSlot slot, BuildAdvice advice)
    {
        var options = new UpgradeOptions
        {
            Choice = finder.GetChoices(slot, advice) is { Count: > 0 } choices && choices[0].IsUnique ? UpgradeOptions.Rare : null,
            MostSearches = MostSearches,
        };
        foreach (var text in Resistances) options.Wishes[text] = UpgradeWish.Nice;
        return options;
    }

    private static int GetBudget(GearSlot slot, SetRequest request) => (int)Math.Clamp(Math.Ceiling(request.Budget * (slot == GearSlot.Weapon1 ? WeaponShare : OtherShare)), 1, 1_000_000);

    /// <summary>
    /// The guide says which hands are used. Everything else is always worn.
    /// </summary>
    private static bool IsUsed(BuildAdvice advice, GearSlot slot) => !slot.IsWeapon()
        || advice.Stage.GetGear(slot).Any()
        || (slot == GearSlot.Weapon1 && advice.Needs.GetValueOrDefault(slot)?.ItemClass != null);

    /// <summary>
    /// What is looked for in a slot. Rings, and two daggers for the same stats, are the same.
    /// </summary>
    private string GetKey(GearSlot slot)
    {
        if (Advice is not { } advice) return slot.ToString();

        var kind = slot switch
        {
            GearSlot.Ring2 or GearSlot.Ring3 => GearSlot.Ring1,
            _ when slot.IsWeapon() => GearSlot.Offhand1,
            _ => slot,
        };
        var wanted = advice.Stage.GetGear(slot).ToList();
        if (wanted.Count == 0 && kind == GearSlot.Ring1) wanted = advice.Stage.GetGear(GearSlot.Ring1).Where(x => x.UniqueName == null).ToList();
        var budget = slot == GearSlot.Weapon1 && wanted.Count > 0 && !advice.Stage.GetGear(GearSlot.Offhand1).Any(x => x.ItemClass == wanted[0].ItemClass) ? "main" : string.Empty;
        return $"{kind}|{budget}|{string.Join('|', wanted.Select(x => $"{x.GetTitle()}:{string.Join(',', x.Stats.Select(y => y.Text))}"))}";
    }
}
