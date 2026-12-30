using Microsoft.Extensions.Logging;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;
using Sidekick.Common.Exceptions;
using Sidekick.Modules.Items.Shop.Prices;
using Sidekick.Modules.Items.Shop.Set;

namespace Sidekick.Modules.Items.Extras;

/// <summary>
/// Finds the best runes for empty sockets and the best anoint for the amulet. All of that is for sure, unlike crafting, and most of it is cheap.
/// </summary>
/// <param name="engine">Works out what each of them does for the character.</param>
/// <param name="items">Reads the items.</param>
/// <param name="market">Knows what they cost.</param>
/// <param name="logger">The logger.</param>
public sealed class ExtraAdviser(IDamageEngine engine, IItemAdvisor items, MarketPrices market, ILogger<ExtraAdviser> logger)
{
    /// <summary>
    /// What all the money is worth. A rune that is a bit better for ten times the price isn't better.
    /// </summary>
    private const double PriceWeight = 0.25;

    /// <summary>
    /// An anoint costs up to this part of the money.
    /// </summary>
    private const double AnointShare = 0.25;

    /// <summary>
    /// Without this much of a gain, it isn't worth the clicks.
    /// </summary>
    private const double SmallGain = 0.004;

    /// <summary>
    /// A rune in a socket that is there already takes a second.
    /// </summary>
    private const double TinyGain = 0.001;

    /// <summary>
    /// Trying one takes about 14 milliseconds, and all of them would be ten seconds or more.
    /// </summary>
    private const int MostAnoints = 420;

    private const int MostOthers = 3;

    private static readonly string[] RuneCategories = ["Runes", "SoulCores", "Idols", "Expedition"];

    /// <summary>
    /// Gets the best ones.
    /// </summary>
    /// <param name="outfit">A planned character, or null for the one that is played.</param>
    /// <param name="now">Its numbers.</param>
    /// <param name="rating">Says what is better.</param>
    /// <param name="money">The money for all of it in Exalted Orbs.</param>
    /// <param name="wanted">The passives the guide anoints.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>The plan, or null when nothing can be worked out.</returns>
    public async Task<ExtraPlan?> GetAsync(Outfit? outfit, CharacterNumbers now, SetRating rating, double money, IReadOnlyCollection<string> wanted, CancellationToken cancellationToken = default)
    {
        var sum = SetChange.Of(now);
        var picks = new List<ExtraPick>();

        // Sockets that aren't there yet cost an orb each, and then they are like any other.
        var orb = await GetOrbPriceAsync(cancellationToken);
        var added = new Dictionary<GearSlot, int>();
        if (outfit != null && orb != null)
        {
            foreach (var (slot, text) in outfit.Gear)
            {
                if (items.Parse(text) is { } item && SocketRoom.Get(item.ItemClass, item.Sockets, text) is > 0 and var room) added[slot] = room;
            }
        }

        var opened = outfit == null ? null : outfit with { Gear = outfit.Gear.ToDictionary(x => x.Key, x => SocketRoom.Add(x.Value, added.GetValueOrDefault(x.Key))) };

        // The resistances first: with those from runes, the anoint can be about something else.
        var prices = await GetPricesAsync(cancellationToken);
        var names = prices.Where(x => x.Value <= money).Select(x => x.Key).ToList();
        if (names.Count == 0) names = null;
        var places = await engine.GetSocketsAsync(opened, names, cancellationToken);
        if (places == null) return null;

        var left = money;
        foreach (var (place, rune, count) in ChooseRunes(places, rating, ref sum, prices, added, orb ?? 0, ref left))
        {
            picks.Add(new ExtraPick(place.Slot, ExtraKind.Rune, rune.Name, rune.Text, count, prices.TryGetValue(rune.Name, out var price) ? price * count : null, new NumbersChange(place.Numbers, rune.Numbers!)));
        }

        foreach (var (slot, room) in added)
        {
            var isThere = Math.Max(0, (places.FirstOrDefault(x => x.Slot == slot)?.Empty ?? 0) - room);
            var orbs = picks.Where(x => x.Slot == slot).Sum(x => x.Count) - isThere;
            if (orbs > 0) picks.Insert(0, new ExtraPick(slot, ExtraKind.Socket, SocketRoom.Orb, "Adds a socket", orbs, orbs * orb, null));
        }

        var anoints = await FindAnointsAsync(outfit, now, sum, rating, left, prices, wanted, cancellationToken);
        if (anoints.Count > 0) picks.Add(anoints[0]);
        return new ExtraPlan(picks, anoints.Skip(1).Take(MostOthers).ToList());
    }

    /// <summary>
    /// Fills one socket after the other with what helps the most then, so the resistances don't go far over the limit.
    /// </summary>
    private static List<(SocketPlace Place, ItemExtra Rune, int Count)> ChooseRunes(IReadOnlyList<SocketPlace> places, SetRating rating, ref SetChange sum, IReadOnlyDictionary<string, double> prices, IReadOnlyDictionary<GearSlot, int> added, double orb, ref double left)
    {
        var options = places.SelectMany(place => place.Runes.Where(x => x.Numbers != null).Select(rune => (Place: place, Rune: rune, Change: SetChange.Between(SetChange.Of(place.Numbers), rune.Numbers!), Price: prices.GetValueOrDefault(rune.Name)))).ToList();
        var free = places.ToDictionary(x => x.Slot, x => x.Empty);
        var used = new Dictionary<(GearSlot Slot, string Name), int>();
        var money = Math.Max(1, left);
        while (free.Values.Sum() > 0)
        {
            var current = sum;
            var now = rating.Get(current);
            var rest = left;
            var best = options
                .Where(x => free[x.Place.Slot] > 0 && GetCost(x.Place.Slot, x.Price) <= rest && used.GetValueOrDefault((x.Place.Slot, x.Rune.Name)) < x.Rune.Most)
                .Select(x => (Option: x, Gain: rating.Get(current + x.Change) - now, Value: rating.Get(current + x.Change) - now - (PriceWeight * GetCost(x.Place.Slot, x.Price) / money)))
                .Where(x => x.Gain > TinyGain)
                .OrderByDescending(x => x.Value)
                .FirstOrDefault();
            if (best.Option.Place == null || best.Value <= 0) break;

            sum += best.Option.Change;
            left -= GetCost(best.Option.Place.Slot, best.Option.Price);
            free[best.Option.Place.Slot]--;
            var key = (best.Option.Place.Slot, best.Option.Rune.Name);
            used[key] = used.GetValueOrDefault(key) + 1;
        }

        return used.Select(x => (places.First(y => y.Slot == x.Key.Slot), places.First(y => y.Slot == x.Key.Slot).Runes.First(y => y.Name == x.Key.Name), x.Value)).ToList();

        // The sockets it has are filled first, and only the others need an orb.
        double GetCost(GearSlot slot, double price) => price + (free[slot] <= added.GetValueOrDefault(slot) ? orb : 0);
    }

    private async Task<List<ExtraPick>> FindAnointsAsync(Outfit? outfit, CharacterNumbers before, SetChange sum, SetRating rating, double money, IReadOnlyDictionary<string, double> prices, IReadOnlyCollection<string> wanted, CancellationToken cancellationToken)
    {
        if (await engine.ListAnointsAsync(outfit, cancellationToken) is not { } all) return [];

        // Two passives can have the same name, and the game only has a recipe for one of them.
        var known = all.All.DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var costs = known.ToDictionary(x => x.Name, x => GetPrice(x, prices), StringComparer.OrdinalIgnoreCase);
        var limit = Math.Max(1, money * AnointShare);
        var names = known
            .Where(x => wanted.Contains(x.Name, StringComparer.OrdinalIgnoreCase) || (costs[x.Name] ?? 0) <= limit)
            .OrderByDescending(x => wanted.Contains(x.Name, StringComparer.OrdinalIgnoreCase))
            .ThenByDescending(GetPromise)
            .Select(x => x.Name)
            .Take(MostAnoints)
            .ToList();
        if (all.Current != null && costs.ContainsKey(all.Current) && !names.Contains(all.Current)) names.Add(all.Current);
        if (names.Count == 0 || await engine.TryAnointsAsync(outfit, names, cancellationToken) is not { Without: { } without } tried) return [];

        // The amulet can have one already. The new one takes its place, so it has to be better than that.
        var bare = SetChange.Of(without);
        var start = sum + SetChange.Between(SetChange.Of(before), without);
        var now = rating.Get(sum);
        var rated = tried.All
            .Where(x => x.Numbers != null)
            .Select(x => (Extra: x, Gain: rating.Get(start + SetChange.Between(bare, x.Numbers!)) - now, IsWanted: wanted.Contains(x.Name, StringComparer.OrdinalIgnoreCase)))
            .ToList();
        logger.LogInformation("[Extras] Tried {Count} anoints, now {Current}, without one {Without:0.000}. Best: {Best}.", rated.Count, all.Current ?? "none", rating.Get(start) - now, string.Join(", ", rated.OrderByDescending(x => x.Gain).Take(3).Select(x => $"{x.Extra.Name} {x.Gain:0.000}")));
        return rated

            // The author has a reason that no calculation may show, so the guide's own stays first as long as it isn't far behind.
            .OrderByDescending(x => x.Gain + (x.IsWanted ? GuideHead : 0) - (PriceWeight * (costs[x.Extra.Name] ?? 0) / Math.Max(1, money)))
            .Where(x => x.Gain > SmallGain || (x.IsWanted && all.Current == null))
            .DistinctBy(x => x.Extra.Name, StringComparer.OrdinalIgnoreCase)
            .Take(MostOthers + 1)
            .Select(x => new ExtraPick(GearSlot.Amulet, ExtraKind.Anoint, x.Extra.Name, x.Extra.Text, 1, costs[x.Extra.Name], new NumbersChange(without, x.Extra.Numbers!)) { Needs = x.Extra.Needs.Select(EmotionNames.Get).ToList(), IsFromGuide = x.IsWanted })
            .ToList();
    }

    /// <summary>
    /// How much better another anoint has to be than the one of the guide.
    /// </summary>
    private const double GuideHead = 0.05;

    /// <summary>
    /// A rough guess from the words, only to decide which ones are tried first when there are too many. Most passives are about damage, life or defences,
    /// and those about flasks, charms or curses rarely change a number.
    /// </summary>
    private static int GetPromise(ItemExtra extra)
    {
        var text = extra.Text;
        var points = 0;
        foreach (var word in (string[])["damage", "critical", "speed", "Life", "Energy Shield", "Evasion", "Armour", "Resistance", "Level of"])
        {
            if (text.Contains(word, StringComparison.OrdinalIgnoreCase)) points += 2;
        }

        foreach (var word in (string[])["Flask", "Charm", "Mark", "Curse", "Stun", "Light Radius", "Mana Regeneration", "Presence"])
        {
            if (text.Contains(word, StringComparison.OrdinalIgnoreCase)) points--;
        }

        return points;
    }

    private async Task<double?> GetOrbPriceAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (double?)(await market.GetAsync(MarketCategory.Get("Currency", true), cancellationToken)).FirstOrDefault(x => x.Name == SocketRoom.Orb)?.Price;
        }
        catch (Exception e) when (e is SidekickException or HttpRequestException)
        {
            logger.LogWarning(e, "[Extras] No price for sockets.");
            return null;
        }
    }

    private static double? GetPrice(ItemExtra anoint, IReadOnlyDictionary<string, double> prices)
    {
        var all = anoint.Needs.Select(x => prices.TryGetValue(EmotionNames.Get(x), out var price) ? price : (double?)null).ToList();
        return all.Any(x => x == null) ? null : all.Sum();
    }

    private async Task<IReadOnlyDictionary<string, double>> GetPricesAsync(CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in RuneCategories.Append("Delirium"))
        {
            try
            {
                foreach (var entry in await market.GetAsync(MarketCategory.Get(type, true), cancellationToken))
                {
                    if (entry.Price is { } price) result.TryAdd(entry.Name, (double)price);
                }
            }
            catch (Exception e) when (e is SidekickException or HttpRequestException)
            {
                logger.LogWarning(e, "[Extras] No prices for {Type}.", type);
            }
        }

        return result;
    }
}
