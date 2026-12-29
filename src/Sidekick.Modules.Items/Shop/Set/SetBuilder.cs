using System.Globalization;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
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
/// <param name="logger">The logger.</param>
public sealed class SetBuilder(UpgradeFinder finder, AffordableChoice affordable, IBuildAdvisor advisor, IItemAdvisor items, IDamageEngine engine, ShopRunner runner, ILogger<SetBuilder> logger)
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

    /// <summary>
    /// How many slots are searched again for more resistances.
    /// </summary>
    private const int MostExtraSlots = 4;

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

    private readonly Dictionary<GearSlot, string> pins = [];

    private readonly HashSet<string> gone = [];

    private readonly Dictionary<GearSlot, string> tooExpensive = [];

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
    public async Task RunAsync()
    {
        if (IsBusy) return;

        IsBusy = true;
        var start = subject;
        runner.Changed += Raise;
        try
        {
            await runner.RunAsync(Left, x => x.GetName(), (slot, token) => Task.Run(() => FindAsync(slot, token), token));
            if (subject != start || !IsStarted) return;

            await PlanAsync(CancellationToken.None);

            // Stopped by the player, so this is what there is.
            if (subject != start || Left.Count > 0 || GetExtraSlots() is not { Count: > 0 } extra) return;

            await runner.RunAsync(extra, x => $"{x.GetName()} with more resistance", (slot, token) => Task.Run(() => FindResistancesAsync(slot, token), token));
            if (subject == start) await PlanAsync(CancellationToken.None);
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
                return Slots.Where(x => !found.ContainsKey(GetKey(x))).DistinctBy(GetKey).ToList();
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
        var next = string.Create(CultureInfo.InvariantCulture, $"{request.Guide.Id}|{request.StageId}|{request.Level}|{request.Budget:0}");
        var isOther = false;
        lock (gate)
        {
            if (Request != null && next == subject && request.Goal == Request.Goal && request.Own.Count == Request.Own.Count && request.MainSkill == Request.MainSkill) return;

            isOther = next != subject;
            subject = next;
            if (isOther)
            {
                found.Clear();
                searchedAgain.Clear();
                pins.Clear();
                gone.Clear();
                tooExpensive.Clear();
                Set = null;
                IsFailed = false;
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

        Keep(start, key, offers);
        if (expensive == null) return;

        lock (gate)
        {
            if (subject == start) tooExpensive[slot] = expensive;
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
    }

    private void Keep(string? start, string key, IEnumerable<UpgradeOffer> offers)
    {
        var good = offers
            .Where(x => x is { Price: not null, Item: not null })
            .Select(x => new SetItem(x.Result.Id ?? x.Text, x.Text, x.Item!, x.Price!.Value, x.Item!.IsUnique ? 100 : x.Score, x))
            .ToList();
        lock (gate)
        {
            // The player can have changed the money while this was on its way.
            if (subject != start) return;

            found[key] = (found.GetValueOrDefault(key) ?? []).Concat(good).DistinctBy(x => x.Id).ToList();
        }

        Changed?.Invoke();
    }

    private async Task<GearSet?> CreateAsync(BuildAdvice advice, SetRequest request, CancellationToken cancellationToken)
    {
        var character = new PlannedCharacter
        {
            Key = $"{request.Guide.Id}|{advice.Stage.Id}|{request.Level}",
            ClassName = request.Guide.ClassName,
            Ascendancy = request.Guide.Ascendancy,
            Level = request.Level,
            Stage = advice.Stage,
            MainSkill = request.MainSkill,
        };
        if (await engine.PlanAsync(character, new Dictionary<GearSlot, string>(), cancellationToken) is not { } bare) return null;

        var slots = Slots;
        var choices = slots.Select(x => GetChoices(x, advice, request)).ToList();
        var rating = new SetRating(request.Goal);
        var solver = new SetSolver(rating, request.Budget);

        // A first guess from what is written on the items. Without a weapon, there is no damage that could get better.
        var guess = slots.Select((slot, i) => (IReadOnlyList<SetOption>)choices[i].Select(x => new SetOption(slot, x, Guess(bare.Numbers, slot, x))).ToList()).ToList();
        var picks = solver.Solve(bare.Numbers, choices.Select(x => x.Count - 1).ToArray(), guess, slots.Count);

        // The strongest skill can be another one with other gear, and then the numbers can't be compared. So the first real set decides.
        if (request.MainSkill == null && await WearAsync(picks) is { } first)
        {
            var own = advice.Stage.Skills.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            character = character with { MainSkill = first.Skills.Where(x => own.Contains(x.Name)).MaxBy(x => x.Damage)?.Name ?? first.Skill?.Name };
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
        return new GearSet(chosen, final.Profile, final.Value, slots.Select((slot, i) => (slot, Options: (IReadOnlyList<SetOption>)final.Options[i]
                .Where(x => x.Item != null && x.Item != chosen[slot] && price - (chosen[slot]?.Price ?? 0) + x.Item.Price <= request.Budget)
                .OrderByDescending(x => rating.Get(x.Numbers, x.Points))
                .Take(MostOptions)
                .ToList()))
            .ToDictionary(x => x.slot, x => x.Options));

        Dictionary<GearSlot, string> GetGear(int[] numbers) => slots.Select((x, i) => (Slot: x, Item: choices[i][numbers[i]])).Where(x => x.Item != null).ToDictionary(x => x.Slot, x => x.Item!.Text);

        Task<DamageProfile?> WearAsync(int[] numbers) => engine.PlanAsync(character, GetGear(numbers), cancellationToken);

        double Rate(DamageProfile profile, int[] numbers) => rating.Get(profile.Numbers, numbers.Select((x, i) => GetPoints(i, choices[i][x])).Sum());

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

        double GetPoints(int slot, SetItem? item) => item == null ? 0 : item.Score + (isSide[slot] && item.Item.Numbers.DamagePerSecond > 1 ? SidePoints * Math.Log(item.Item.Numbers.DamagePerSecond / 100) : 0);

        async Task FindSidesAsync(int[] numbers)
        {
            var gear = GetGear(numbers);
            for (var i = 0; i < slots.Count; i++)
            {
                if (!slots[i].IsWeapon() || !gear.ContainsKey(slots[i])) continue;

                // Without the weapon the damage is the same, so it is for something else.
                if (await engine.TryInPlaceAsync(character, gear, slots[i], [string.Empty, gear[slots[i]]], cancellationToken) is [{ } without, { } with]) isSide[i] = Math.Abs(without.Damage - with.Damage) < 0.5;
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
            result = [.. (found.GetValueOrDefault(GetKey(slot)) ?? []).Where(x => !gone.Contains(x.Id) && x.Price <= request.Budget && x.Item.RequiredLevel <= request.Level)];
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
