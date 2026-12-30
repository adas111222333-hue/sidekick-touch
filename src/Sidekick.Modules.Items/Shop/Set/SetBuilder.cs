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
    /// The most of the money that goes into the main weapon of each set, and into any other slot. One great item can't make up for ten bad ones.
    /// </summary>
    private const double WeaponShare = 0.6;

    private const double OtherShare = 0.35;

    private const double SecondShare = 0.2;

    private const string SecondPart = "second";

    /// <summary>
    /// How often the numbers are worked out again with a better set. They only add up for a set that is close.
    /// </summary>
    private const int Rounds = 8;

    /// <summary>
    /// How often everything that was found is tried again.
    /// </summary>
    private const int Passes = 2;

    /// <summary>
    /// How many slots change at most in the sets that are tried next. With all of them the numbers are only rough, and with one they are exact.
    /// </summary>
    private static readonly int[] MostChanges = [12, 3];

    /// <summary>
    /// How many items stay in a slot of each kind of good ones, after all of them were tried once.
    /// </summary>
    private const int Finalists = 6;

    private const int MostOptions = 8;

    private const int MostMade = 40;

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

    /// <summary>
    /// What the items on sale were looked for.
    /// </summary>
    private SetSubject? subject;

    /// <summary>
    /// The same for what the player wants now, which can be a bit different.
    /// </summary>
    private SetSubject? wanted;

    /// <summary>
    /// Goes up when everything starts over, so that what is still on its way isn't mixed with it.
    /// </summary>
    private int generation;

    /// <summary>
    /// Goes up with every change of what is on sale.
    /// </summary>
    private int stock;

    /// <summary>
    /// What the player bought. It outlives everything else.
    /// </summary>
    private readonly Dictionary<GearSlot, SetBought> bought = [];

    private bool isBoughtLoaded;

    /// <summary>
    /// How much of what the guide wants each item has, since reading an item takes a moment. Only used while a set is picked.
    /// </summary>
    private readonly Dictionary<string, double> scores = [];

    /// <summary>
    /// The sets that were picked from what is on sale now, by what they were picked for. The player can go back to them without waiting.
    /// </summary>
    private readonly Dictionary<string, GearSet> made = [];

    private string? requestKey;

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
    /// Gets a value indicating whether the set was picked for something else than what the player wants now, like the money of before.
    /// </summary>
    public bool IsOutdated => Set is { } set && set.MadeFor != requestKey;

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
        if (generation != start || !IsStarted) return;

        await PlanAsync(CancellationToken.None);

        // Stopped by the player, so this is what there is.
        if (generation != start || Left.Count > 0) return;

        await FindUniquesAsync(start);
        if (generation != start || Left.Count > 0) return;

        await FindMoreResistancesAsync(start);
        if (Set is { } done && generation == start) notices.Add(new Notice(NoticeKind.Done, "Your full set is ready", string.Create(CultureInfo.InvariantCulture, $"{done.Profile.Numbers.Damage:#,0} damage, {done.Profile.Numbers.HitPool:#,0} toughness, {done.Price:0} ex"), "/gear/set"));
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
            subject = wanted;
        }

        return RunAsync();
    }

    private async Task FindMoreResistancesAsync(int start)
    {
        if (GetExtraSlots() is not { Count: > 0 } extra) return;

        await runner.RunAsync(extra, x => $"{x.GetName()} with more resistance", (slot, token) => Task.Run(() => FindResistancesAsync(slot, token), token));
        if (generation == start) await PlanAsync(CancellationToken.None);
    }

    /// <summary>
    /// Goes on until everything in the set was on sale after a time.
    /// </summary>
    private async Task CheckAsync(int start, DateTimeOffset since)
    {
        LastCheck = null;
        var (sold, changed) = (0, 0);
        var searched = new HashSet<string>();
        for (var i = 0; i < MostChecks; i++)
        {
            if (generation != start || Set is not { } set) return;

            var old = GetToBuy(set).Where(x => x.Item.SeenAt < since).ToList();
            if (old.Count == 0) break;

            var (soldBefore, changedBefore) = (sold, changed);
            await runner.RunAsync(old, x => $"{x.Slot.GetName()} of your set, if it is still there", LookAgainAsync, requests: CheckRequests);
            var isStopped = runner.Done < runner.Total;
            if (generation != start) return;

            if (sold > soldBefore && !isStopped)
            {
                await runner.RunAsync(Left, x => $"another {x.GetName()}", (slot, token) => Task.Run(() => FindAsync(slot, token), token));
                isStopped = runner.Done < runner.Total;
            }

            if (sold > soldBefore || changed > changedBefore) await PlanAsync(CancellationToken.None);
            if (sold > soldBefore && !isStopped && generation == start) await FindMoreResistancesAsync(start);
            if (isStopped) return;
        }

        LastCheck = new SetCheck(sold, changed);
        Save();

        async Task LookAgainAsync((GearSlot Slot, SetItem Item) entry, CancellationToken token)
        {
            var (slot, item) = entry;
            var offer = await finder.LookAgainAsync(item.Offer!, token);
            if (generation != start) return;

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
    private IEnumerable<(GearSlot Slot, SetItem Item)> GetToBuy(GearSet set) => set.Items.Where(x => x.Value is { IsMine: false }).Select(x => (x.Key, x.Value!));

    private void Replace(SetItem item)
    {
        lock (gate)
        {
            // Another price can make another set the best.
            if (found.Values.SelectMany(x => x).Any(x => x.Id == item.Id && Math.Abs(x.Price - item.Price) > 0.01)) stock++;

            foreach (var key in found.Keys.ToList()) found[key] = found[key].Select(x => x.Id == item.Id ? item : x).ToList();
            if (Set is { } set) Set = With(set, item);
            foreach (var (key, other) in made.ToList()) made[key] = With(other, item);
        }

        Save();
        Changed?.Invoke();
    }

    /// <summary>
    /// Gets the set with something new about one of its items.
    /// </summary>
    private static GearSet With(GearSet set, SetItem item) => set.Items.Values.All(x => x?.Id != item.Id) ? set : set with { Items = set.Items.ToDictionary(x => x.Key, x => x.Value?.Id == item.Id ? item : x.Value) };

    /// <summary>
    /// Does something that takes minutes, and only one such thing at a time.
    /// </summary>
    private async Task WorkAsync(Func<int, Task> work)
    {
        if (IsBusy) return;

        IsBusy = true;
        LastCheck = null;
        runner.Changed += Raise;
        try
        {
            await work(generation);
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
    /// Says what the set is for. Another build, or a level or money that is far from the last one, makes it start again. Everything else only picks again.
    /// </summary>
    /// <param name="request">What it is for.</param>
    public void Prepare(SetRequest request)
    {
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
        var stage = advisor.GetStage(request.Guide, character).Stage.Id;
        var next = new SetSubject(request.Guide.Id, stage, request.Level, request.Budget, request.MoneyText);
        var key = request.GetKey(stage);
        bool isOther;
        lock (gate)
        {
            if (Request != null && key == requestKey && (request.Budget <= 0 || Math.Abs(request.Budget - Request.Budget) < 0.01)) return;

            isOther = subject?.Covers(next) != true || (found.Count == 0 && next with { Budget = subject.Budget } != subject);
            if (isOther) subject = next;
            else if (subject!.Budget <= 0 && subject.Money == next.Money) subject = subject with { Budget = next.Budget };

            // What was searched without rarity has none, and a search for it finds other items. The old ones stay as choices.
            if (!isOther && Request != null && request.Rarity > Request.Rarity) outdated.UnionWith(found.Keys.Where(IsForRarity));

            // Without the rates of the currencies, the money is still worth what it was before.
            if (request.Budget <= 0 && !isOther && Request != null) request = request with { Budget = Request.Budget };
            LoadBought(request);
            if (isOther)
            {
                generation++;
                stock++;
                found.Clear();
                searchedAgain.Clear();
                outdated.Clear();
                pins.Clear();
                gone.Clear();
                tooExpensive.Clear();
                made.Clear();
                scores.Clear();
                chase = [];
                Set = null;
                IsFailed = false;
                LastCheck = null;
                if (store.Current is { } saved && saved.GuideId == next.GuideId && GetSubject(saved, request, character) is { } old && old.Covers(next))
                {
                    subject = old;
                    Restore(saved);
                    if (request.Budget <= 0) request = request with { Budget = saved.Budget };
                }

                foreach (var (slot, item) in bought.Where(x => x.Value.GuideId == request.Guide.Id)) pins[slot] = item.Item.Id;
            }

            wanted = next;
            requestKey = key;
            if (Set is { } known && known.MadeFor == key) Remember(request, known);
        }

        if (isOther) runner.Stop();
        if (isOther || Advice?.Character.Level != request.Level) Advice = advisor.GetAdvice(request.Guide, character);
        Request = request;
        Changed?.Invoke();
    }

    private SetSubject GetSubject(SetFile file, SetRequest request, CharacterState character) => file.FoundFor
        ?? new SetSubject(file.GuideId, advisor.GetStage(request.Guide, character with { Level = file.Level, PinnedStageId = file.StageId }).Stage.Id, file.Level, file.Budget, (request with { Money = file.Money, Currency = file.Currency, Budget = file.Budget }).MoneyText);

    /// <summary>
    /// Gets what the player bought from the file, and forgets what the character wears by now. That is gear like any other.
    /// </summary>
    private void LoadBought(SetRequest request)
    {
        if (!isBoughtLoaded && store.Current is { } file)
        {
            foreach (var (slot, item) in file.BoughtItems) bought[slot] = item;

            // Older versions only wrote down the ids.
            var money = (request with { Money = file.Money, Currency = file.Currency, Budget = file.Budget }).MoneyText;
            foreach (var (slot, id) in file.Pins.Where(x => file.Bought.Contains(x.Value) && !bought.ContainsKey(x.Key)))
            {
                if (file.Items.FirstOrDefault(x => x.Id == id) is { } item) bought[slot] = new SetBought(item with { IsBought = true }, file.GuideId, money);
            }
        }

        isBoughtLoaded = true;
        if (bought.Count == 0 || request.Own.Count == 0) return;

        var worn = request.Own.Values.Select(items.Parse).OfType<CopiedItem>().ToList();
        foreach (var (slot, item) in bought.Where(x => worn.Any(y => IsSame(y, x.Value.Item.Item))).ToList())
        {
            bought.Remove(slot);
            if (pins.GetValueOrDefault(slot) == item.Item.Id) pins.Remove(slot);
        }

        // The game makes up a new name for every rare item, but all uniques of a kind have the same.
        static bool IsSame(CopiedItem one, CopiedItem other) => one.Name == other.Name && one.BaseType == other.BaseType && (!one.IsUnique || one.Stats.Order().SequenceEqual(other.Stats.Order()));
    }

    /// <summary>
    /// Says that the player bought an item of the set. It stays in there from now on, whatever else changes.
    /// </summary>
    /// <param name="slot">The slot it is for.</param>
    /// <param name="item">The item.</param>
    /// <param name="isBought">False when that was a mistake.</param>
    public void MarkBought(GearSlot slot, SetItem item, bool isBought)
    {
        if (Request is not { } request) return;

        var changed = item with { IsBought = isBought };
        lock (gate)
        {
            if (isBought)
            {
                bought[slot] = new SetBought(SetFileItem.From(changed), request.Guide.Id, request.MoneyText);
                pins[slot] = item.Id;
            }
            else
            {
                bought.Remove(slot);
                if (pins.GetValueOrDefault(slot) == item.Id) pins.Remove(slot);
            }

            if (Set is { } set)
            {
                Set = With(set, changed) with { Swaps = isBought ? set.Swaps?.Where(x => x.Slot != slot).ToList() : set.Swaps };

                // It is what the set had anyway, so there is nothing to pick again.
                if (isBought && !IsOutdated) Remember(request, Set);
            }
        }

        Save();
        Changed?.Invoke();
    }

    /// <summary>
    /// Whether the set for these skills was picked already, so that it is there without waiting.
    /// </summary>
    /// <param name="main">The skill that counts.</param>
    /// <param name="other">The skill of the other weapon set, or empty.</param>
    public bool Knows(string main, string other)
    {
        lock (gate)
        {
            return Request is { } request && wanted is { } subject && made.ContainsKey(GetMadeKey(request with { MainSkill = main, OtherSkill = other }, subject.StageId));
        }
    }

    private void Remember(SetRequest request, GearSet set)
    {
        if (wanted is not { } now) return;

        // More than anybody goes back to.
        if (made.Count >= MostMade) made.Clear();

        made[GetMadeKey(request, now.StageId)] = set;

        // The player can also choose the skills that the app did.
        if (set.Profile.Skill is { } main) made[GetMadeKey(request with { MainSkill = main.Name, OtherSkill = set.Profile.Other?.Name ?? "" }, now.StageId)] = set;
    }

    private string GetMadeKey(SetRequest request, string stageId) => $"{request.GetKey(stageId)}|{stock}|{string.Join(',', pins.OrderBy(x => x.Key).Select(x => $"{x.Key}:{x.Value}"))}";

    /// <summary>
    /// Looks for what is on sale for a slot.
    /// </summary>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task FindAsync(GearSlot slot, CancellationToken cancellationToken)
    {
        if (Advice is not { } advice || Request is not { } request) return;

        var start = generation;
        var key = GetKey(slot);
        var budget = GetBudget(slot, request, advice);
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
            if (generation == start) tooExpensive[slot] = expensive;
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
    private async Task FindUniquesAsync(int start)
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

        if (generation != start) return;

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
            if (generation == start) searchedAgain.Add(UniquesKey);
        }

        if (wanted.Count > 0 && generation == start) await PlanAsync(CancellationToken.None);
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

        var start = generation;
        var options = GetResistanceOptions(slot, advice);

        // Nothing but resistances this time.
        foreach (var stat in finder.GetStats(slot, options, advice).Where(x => !IsElemental(x.Resistance))) options.Wishes[stat.Text] = UpgradeWish.Skip;

        var offers = (await finder.FindAsync(slot, GetBudget(slot, request, advice), options, advice, cancellationToken)).Offers;
        lock (gate)
        {
            if (generation == start) searchedAgain.Add(GetKey(slot));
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
        var start = generation;
        try
        {
            if (Advice is not { } advice || Request is not { } request || requestKey is not { } key || wanted is not { } now) return;

            string madeKey;
            lock (gate)
            {
                madeKey = GetMadeKey(request, now.StageId);
                if (made.TryGetValue(madeKey, out var known))
                {
                    Set = known with { MadeFor = key };
                    IsFailed = false;
                }
            }

            if (Set == null || IsOutdated || !made.ContainsKey(madeKey))
            {
                IsPlanning = true;
                Changed?.Invoke();
                var set = await Task.Run(() => CreateAsync(advice, request, cancellationToken), cancellationToken);
                if (generation != start) return;

                IsFailed = set == null;
                if (set != null)
                {
                    lock (gate)
                    {
                        Set = set with { MadeFor = key };
                        if (madeKey == GetMadeKey(request, now.StageId)) Remember(request, Set);
                    }
                }
            }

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
            stock++;
            foreach (var slot in pins.Where(x => x.Value == id).Select(x => x.Key).ToList()) pins.Remove(slot);
        }

        Save();
    }

    private void Keep(int start, string key, IEnumerable<UpgradeOffer> offers, bool isExtra = false)
    {
        var good = offers
            .Where(x => x is { Price: not null, Item: not null })
            .Select(x => new SetItem(x.Result.Id ?? x.Text, x.Text, x.Item!, x.Price!.Value, x.Item!.IsUnique ? isExtra ? 0 : 100 : x.Score, x) { IsExtra = isExtra })
            .ToList();
        lock (gate)
        {
            // The player can have changed the money while this was on its way.
            if (generation != start) return;

            // New ones first, they have the price of now.
            var before = found.GetValueOrDefault(key) ?? [];
            if (!isExtra && outdated.Remove(key) && good.Count > 0) before = before.Where(x => x.IsExtra || pins.ContainsValue(x.Id) || Set?.Items.Values.Any(y => y?.Id == x.Id) == true).ToList();
            found[key] = good.Concat(before).DistinctBy(x => x.Id).ToList();
            stock++;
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
                FoundFor = subject,
                GuideId = request.Guide.Id,
                StageId = request.StageId,
                Level = request.Level,
                Budget = request.Budget,
                Money = request.Money,
                Currency = request.Currency,
                Goal = request.Goal,
                MainSkill = request.MainSkill,
                OtherSkill = request.OtherSkill,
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
                BoughtItems = new Dictionary<GearSlot, SetBought>(bought),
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
        chase = file.Chase;

        // What is on sale doesn't know that the player bought it.
        foreach (var item in bought.Values.Where(x => all.ContainsKey(x.Item.Id))) all[item.Item.Id] = all[item.Item.Id] with { IsBought = true };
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
        OtherSkill = request.OtherSkill,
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
    private static EngineSkill? FindMain(BuildStage stage, DamageProfile profile) => FindBest(stage, profile.Skills) ?? profile.Skill;

    /// <summary>
    /// The same for the other weapon set, or null when the build does no damage with it.
    /// </summary>
    private static EngineSkill? FindOther(BuildStage stage, DamageProfile profile, EngineSkill? main) => main is not { Set: not 0 }
        ? null
        : FindBest(stage, profile.Skills.Where(x => x.Set != 0 && x.Set != main.Set)) ?? (profile.Skill?.Name == main.Name ? profile.Other : null);

    private static EngineSkill? FindBest(BuildStage stage, IEnumerable<EngineSkill> skills)
    {
        var supports = stage.Skills.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.Max(y => y.Supports.Count), StringComparer.OrdinalIgnoreCase);
        var own = skills.Where(x => x.Damage > 0 && supports.ContainsKey(x.Name)).ToList();
        if (own.Count == 0) return null;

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
        var costs = new SetCosts(money);

        // A first guess from what is written on the items. Without a weapon, there is no damage that could get better.
        var guess = slots.Select((slot, i) => (IReadOnlyList<SetOption>)choices[i].Select(x => new SetOption(slot, x, Guess(bare.Numbers, slot, x)) { Cost = GetCost(i, x) }).ToList()).ToList();
        var picks = solver.Solve(bare.Numbers, choices.Select(x => x.Count - 1).ToArray(), guess, slots.Count);

        // The set of before is a good start as well. Then what is still right stays, and the player doesn't get another set for every little change.
        var isSide = new bool[slots.Count];
        var earlier = Set is { } old ? slots.Select((slot, i) => choices[i].FindIndex(x => x?.Id == old.Items.GetValueOrDefault(slot)?.Id)).ToArray() : [];
        if (earlier.Length > 0 && earlier.All(x => x >= 0) && !earlier.SequenceEqual(picks) && earlier.Select((x, i) => choices[i][x]?.Price ?? 0).Sum() <= money
            && await MeasureAsync(earlier) is { } worn && await MeasureAsync(picks) is { } guessed && Rate(worn, earlier) > Rate(guessed, picks)) picks = earlier;

        // The strongest skill can be another one with other gear, and then the numbers can't be compared. So the first real set decides, for both weapon sets.
        if (await WearAsync(picks) is { } first)
        {
            var main = request.MainSkill == null ? FindMain(advice.Stage, first) : first.Skill;
            character = character with { MainSkill = request.MainSkill ?? main?.Name, OtherSkill = request.OtherSkill ?? FindOther(advice.Stage, first, main)?.Name ?? "" };
        }

        // Only the weapons the skill is used with change its damage. That stays the same for all sets.
        await FindSidesAsync(picks);
        if (await MeasureAsync(picks) is not { } start) return null;

        (int[] Picks, CharacterNumbers Numbers, double Value) best = (picks, start, Rate(start, picks));
        var seen = new HashSet<string> { string.Join(',', picks) };
        var active = choices.Select(x => Enumerable.Range(0, x.Count).ToList()).ToList();
        List<IReadOnlyList<SetOption>> options = [];
        for (var pass = 0; pass < Passes; pass++)
        {
            // Every item once, in the best set so far. What is good depends on the rest of the set, so the last look is another one than the first.
            active = choices.Select(x => Enumerable.Range(0, x.Count).ToList()).ToList();
            if (await TryAllAsync(best.Picks) is not { } all) return null;

            options = Narrow(best.Picks, all);
            var before = best.Value;
            for (var round = 0; round < Rounds; round++)
            {
                if (!await ImproveAsync()) break;

                if (await TryAllAsync(best.Picks) is not { } next) return null;

                options = next;
            }

            if (pass > 0 && best.Value <= before) break;
        }

        if (await WearAsync(best.Picks) is not { } profile) return null;

        var final = (best.Picks, Profile: profile, best.Value, Options: options);
        logger.LogInformation("[Set] {Damage:0} damage, {HitPool:0} toughness, {Fire:0}/{Cold:0}/{Lightning:0} resistances.", final.Profile.Numbers.Damage, final.Profile.Numbers.HitPool, final.Profile.Numbers.FireTotal, final.Profile.Numbers.ColdTotal, final.Profile.Numbers.LightningTotal);
        var chosen = slots.Select((x, i) => (Slot: x, Item: choices[i][final.Picks[i]])).ToDictionary(x => x.Slot, x => x.Item);
        var price = chosen.Values.Sum(x => x?.Price ?? 0);
        var (finished, plan) = await FinishAsync();
        return new GearSet(chosen, finished, final.Value, slots.Select((slot, i) => (slot, Options: (IReadOnlyList<SetOption>)final.Options[i]
                .Where(x => x.Item != null && x.Item != chosen[slot] && price - (chosen[slot]?.Price ?? 0) + x.Item.Price <= request.Budget)
                .OrderByDescending(x => x.Item!.IsMine)
                .ThenByDescending(x => rating.Get(x.Numbers, x.Points))
                .Take(MostOptions)
                .ToList()))
            .ToDictionary(x => x.slot, x => x.Options)) { Extras = plan, Bare = final.Profile.Numbers, Before = await GetBeforeAsync(), Swaps = await GetSwapsAsync(), IsPlayed = request.IsPlayed };

        // The gear of now on the same character, or nobody could tell whether the set is better.
        async Task<CharacterNumbers?> GetBeforeAsync() =>
            request.Played?.Equipment is { Count: > 0 } worn && await engine.PlanAsync(character, worn, cancellationToken) is { Numbers.Damage: > 0 } now ? now.Numbers : null;

        // What each new item is worth on its own, so the player can leave out what isn't enough for the price.
        async Task<IReadOnlyList<SetSwap>?> GetSwapsAsync()
        {
            if (request.Own.Count == 0) return null;

            var gear = GetGear(final.Picks);
            var result = new List<SetSwap>();
            for (var i = 0; i < slots.Count; i++)
            {
                if (choices[i][final.Picks[i]] is not { IsMine: false } bought) continue;

                var own = request.Own.GetValueOrDefault(slots[i]) ?? string.Empty;
                if (await engine.TryInPlaceAsync(character, gear, slots[i], [own, string.Empty], cancellationToken) is not [var with, var empty] || (with ?? empty) is not { } without) continue;

                // The points and the sockets of the others are the same with both.
                var before = choices[i].FirstOrDefault(x => x is { Offer: null });
                var others = final.Picks.Select((x, j) => j == i ? 0 : choices[j][x]?.RuneSockets ?? 0).Sum();
                var gain = rating.Get(final.Profile.Numbers, GetPoints(i, bought), others + bought.RuneSockets) - rating.Get(without, GetPoints(i, before), others + (before?.RuneSockets ?? 0));
                result.Add(new SetSwap(slots[i], without, gain, own.Length == 0));
            }

            return result.OrderByDescending(x => x.Gain).ToList();
        }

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

        // The same as wearing it, but only the numbers, which is much faster.
        async Task<CharacterNumbers?> MeasureAsync(int[] numbers)
        {
            var gear = GetGear(numbers);
            return await engine.TryInPlaceAsync(character, gear, slots[0], [gear.GetValueOrDefault(slots[0]) ?? string.Empty], cancellationToken) is [{ } result] ? result : null;
        }

        // The numbers of the options only add up roughly, so several sets that could be better are really tried.
        async Task<bool> ImproveAsync()
        {
            var now = best.Picks.Select((x, i) => active[i].IndexOf(x)).ToArray();
            var found = best;
            foreach (var changes in MostChanges)
            {
                foreach (var proposal in solver.Propose(best.Numbers, now, options, changes))
                {
                    var next = proposal.Select((x, i) => active[i][x]).ToArray();
                    if (!seen.Add(string.Join(',', next)) || await MeasureAsync(next) is not { } measured) continue;

                    var value = Rate(measured, next);
                    if (value > found.Value + 1e-6) found = (next, measured, value);
                }
            }

            if (found.Value <= best.Value) return false;

            best = found;
            return true;
        }

        double Rate(CharacterNumbers measured, int[] numbers) => rating.Get(measured, numbers.Select((x, i) => GetPoints(i, choices[i][x])).Sum(), numbers.Select((x, i) => choices[i][x]?.RuneSockets ?? 0).Sum()) - numbers.Select((x, i) => GetCost(i, choices[i][x])).Sum();

        double GetCost(int slot, SetItem? item) => costs.Get(item, choices[slot].Any(x => x is { IsMine: true }));

        // Trying takes time, and most items will never be in the set. The good ones are those that are strong, those that are strong for their price, and
        // those that have what others lack.
        List<IReadOnlyList<SetOption>> Narrow(int[] numbers, List<IReadOnlyList<SetOption>> tried)
        {
            var result = new List<IReadOnlyList<SetOption>>();
            for (var i = 0; i < numbers.Length; i++)
            {
                var all = tried[i];
                var kept = new HashSet<int> { numbers[i], all.Count - 1 };
                kept.UnionWith(Enumerable.Range(0, all.Count).Where(x => all[x].Item is { IsMine: true }));
                Take(x => rating.Get(x.Numbers, x.Points));
                Take(x => rating.GetWithoutShortage(x.Numbers, x.Points));
                Take(x => rating.GetWithoutShortage(x.Numbers, x.Points) - (0.3 * Math.Log10(Math.Max(1, x.Item?.Price ?? 0))));
                Take(x => x.Numbers.FireTotal + x.Numbers.ColdTotal + x.Numbers.LightningTotal);
                Take(x => x.Numbers.HitPool);
                active[i] = kept.Order().ToList();
                result.Add(active[i].Select(x => all[x]).ToList());

                void Take(Func<SetOption, double> value) => kept.UnionWith(Enumerable.Range(0, all.Count).OrderByDescending(x => value(all[x])).Take(Finalists));
            }

            return result;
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
                if (await engine.TryInPlaceAsync(character, gear, slots[i], active[i].Select(x => choices[i][x]?.Text ?? string.Empty).ToList(), cancellationToken) is not { } tried) return null;

                // What can't be put on stays an option that is never chosen, so that the numbers of the options stay the same.
                result.Add(active[i].Select(x => choices[i][x]).Select((x, j) => new SetOption(slots[i], x, tried[j] ?? new CharacterNumbers { FireTotal = -500, FreeSpirit = -500 }) { Points = GetPoints(i, x), Cost = GetCost(i, x) }).ToList());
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
        SetBought? paid;
        lock (gate)
        {
            pin = pins.GetValueOrDefault(slot);
            paid = bought.GetValueOrDefault(slot);
            var ids = bought.Values.Select(x => x.Item.Id).ToHashSet();
            var key = GetKey(slot);
            result = [.. found.Where(x => x.Key == key || (slot.IsWeapon() && IsSameSearch(x.Key, key))).SelectMany(x => x.Value).DistinctBy(x => x.Id).Where(x => !gone.Contains(x.Id) && !ids.Contains(x.Id) && x.Price <= request.Budget && (request.IsTryingUniques || !x.IsExtra) && x.Item.RequiredLevel <= request.Level)];
        }

        // Each search has its own idea of what 100 points are, and none of them knows the gear of the player. So here all are measured the same way.
        result = result.Select(x => x is { Item.IsUnique: false } ? x with { Score = GetScore(x.Id, x.Text) } : x).ToList();
        if (request.Own.GetValueOrDefault(slot) is { } text && items.Evaluate(text, advice.Guide, advice.Character, advice.Stage) is { Item: { } own } verdict && own.RequiredLevel <= request.Level && Fits(own))
        {
            result.Add(new SetItem($"own {slot}", text, own, 0, verdict.Slots.FirstOrDefault(x => x.Slot == slot)?.Score ?? 0, null));
        }

        // As long as the player has the same money typed in as before, a part of it is gone for this.
        if (paid?.Item.ToItem() is { } mine && mine.Item.RequiredLevel <= request.Level && (pin == mine.Id || Fits(mine.Item)))
        {
            result.Add(mine with { Price = paid.Money == request.MoneyText ? mine.Price : 0, Score = mine.Item.IsUnique ? mine.Score : GetScore(mine.Id, mine.Text) });
        }

        if (pin != null && result.FirstOrDefault(x => x?.Id == pin) is { } pinned) return [pinned];

        result.Add(null);
        return result;

        double GetScore(string id, string itemText)
        {
            var key = $"{id}|{slot}|{advice.Stage.Id}|{advice.Character.Level}";
            if (!scores.TryGetValue(key, out var score)) scores[key] = score = items.Evaluate(itemText, advice.Guide, advice.Character, advice.Stage)?.Slots.FirstOrDefault(x => x.Slot == slot)?.Score ?? 0;
            return score;
        }

        // What the player wears works well enough to play with. The engine knows what it lacks, like spirit, and only can't tell when a skill needs another
        // kind of weapon.
        bool Fits(CopiedItem item) => advice.Needs.GetValueOrDefault(slot)?.GetMisfit(item, [GearNeedKind.Base, GearNeedKind.Defence, GearNeedKind.Spirit]) == null;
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

    private static int GetBudget(GearSlot slot, SetRequest request, BuildAdvice advice) => (int)Math.Clamp(Math.Ceiling(request.Budget * (IsSecond(slot, advice) ? SecondShare : slot is GearSlot.Weapon1 or GearSlot.Weapon2 ? WeaponShare : OtherShare)), 1, 1_000_000);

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

        // The same weapons for both sets need twice as many to choose from, so the second search is for cheaper ones. Each set can take from both.
        var wanted = GetWanted(slot, advice);
        var offhand = slot switch { GearSlot.Weapon1 => GearSlot.Offhand1, GearSlot.Weapon2 => GearSlot.Offhand2, _ => slot };
        var part = IsSecond(slot, advice) ? SecondPart
            : offhand != slot && advice.Stage.GetGear(slot).FirstOrDefault() is { } main && !advice.Stage.GetGear(offhand).Any(x => x.ItemClass == main.ItemClass) ? "main"
            : string.Empty;
        return $"{kind}|{part}|{wanted}";
    }

    private static bool IsSecond(GearSlot slot, BuildAdvice advice) => slot switch
    {
        GearSlot.Weapon2 => GetWanted(slot, advice) is { Length: > 0 } wanted && wanted == GetWanted(GearSlot.Weapon1, advice),
        GearSlot.Offhand2 => GetWanted(slot, advice) is { Length: > 0 } wanted && (wanted == GetWanted(GearSlot.Offhand1, advice) || wanted == GetWanted(GearSlot.Weapon1, advice)),
        _ => false,
    };

    private static string GetWanted(GearSlot slot, BuildAdvice advice)
    {
        var wanted = advice.Stage.GetGear(slot).ToList();
        if (wanted.Count == 0 && slot is GearSlot.Ring2 or GearSlot.Ring3) wanted = advice.Stage.GetGear(GearSlot.Ring1).Where(x => x.UniqueName == null).ToList();
        return string.Join('|', wanted.Select(x => $"{x.GetTitle()}:{string.Join(',', x.Stats.Select(y => y.Text))}"));
    }

    /// <summary>
    /// Whether two searches were for the same, and only the money for it was different.
    /// </summary>
    private static bool IsSameSearch(string one, string other) => one.Split('|', 3) is [var kind, _, var wanted] && other.Split('|', 3) is [var otherKind, _, var otherWanted] && kind == otherKind && wanted == otherWanted;
}
