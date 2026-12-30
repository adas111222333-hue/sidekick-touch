using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;

namespace Sidekick.Modules.Items.Worth;

/// <inheritdoc cref="IItemWorth"/>
/// <param name="items">Reads items.</param>
/// <param name="gameData">Knows what each kind of item can have.</param>
public sealed partial class ItemWorth(IItemAdvisor items, IBuildGameData gameData) : IItemWorth
{
    /// <summary>
    /// From this score on it is worth a look at the price, and from the other one on people pay a lot.
    /// </summary>
    internal const double GoodScore = 42;

    internal const double GreatScore = 62;

    private const double UsableScore = 20;

    /// <summary>
    /// Any level can wear the best items.
    /// </summary>
    private const int AnyLevel = 100;

    /// <summary>
    /// Rolls below this part of the best one are on every other item, so nobody pays for them.
    /// </summary>
    private const double CommonRoll = 0.3;

    /// <summary>
    /// From this part on, it is as good as the best one for a buyer.
    /// </summary>
    private const double PerfectRoll = 0.95;

    /// <summary>
    /// The same for the damage of weapons. The best possible one needs six perfect mods, so the best on sale is a good deal below it.
    /// </summary>
    private const double CommonDamage = 0.22;

    private const double PerfectDamage = 0.8;

    /// <summary>
    /// Below this quality, what buyers look for first counts as missing more and more.
    /// </summary>
    private const double MustQuality = 0.3;

    /// <summary>
    /// From this quality on, a stat that sells an item alone is good enough for that.
    /// </summary>
    private const double AloneQuality = 0.85;

    private const int MostKeys = 5;

    /// <summary>
    /// A part needs this much of the points of the best one to matter for the price.
    /// </summary>
    private const double KeyShare = 0.2;

    /// <summary>
    /// Buyers can't make a corrupted item better.
    /// </summary>
    private const double CorruptedShare = 0.9;

    /// <summary>
    /// What rolls of increased defences the best items have, in relation to the best single one. They can have a second mod for it.
    /// </summary>
    private const double SecondModShare = 1.35;

    private const double BestQuality = 1.2;

    private const string AnyLevels = "# to level of all";

    /// <summary>
    /// Up to this level, items are bought to level a new character faster. The best stats of the endgame can't be on them, so they are compared with what is
    /// possible at their level.
    /// </summary>
    private const int LastLevelingLevel = 55;

    /// <summary>
    /// The level of the best bases.
    /// </summary>
    private const double TopBaseLevel = 75;

    /// <summary>
    /// How much of the numbers of the best base the first one has. In between they grow about evenly.
    /// </summary>
    private const double FirstBaseShare = 0.1;

    /// <summary>
    /// The tiers only change every few levels.
    /// </summary>
    private const int LevelStep = 5;

    private readonly ConcurrentDictionary<(string Name, int Level), IReadOnlyDictionary<string, ClassStat>> stats = new();

    /// <inheritdoc/>
    public ItemJudgement? Judge(string text)
    {
        if (items.Parse(text) is not { IsUnique: false, IsUnidentified: false } item || item.Rarity is not ("Rare" or "Magic")) return null;

        var worthItem = WorthItem.Read(item);
        if (Read(worthItem) is not { } reading) return null;

        // Without a single stat it knows, the text is in another language, and then it is no use to say "junk".
        var known = GetStats(worthItem.ItemClass);
        if (worthItem.Lines.Count > 0 && worthItem.Lines.All(x => !known.ContainsKey(x.Key)) && worthItem.ItemClass != "Jewels") return null;

        var grade = GetGrade(reading);
        if (grade < ItemGrade.Good && JudgeForLeveling(worthItem) is { } early) return early;

        return new ItemJudgement(Math.Round(reading.Score), grade, GetReason(reading, grade), GetJudgedStats(reading, known));
    }

    /// <summary>
    /// Says whether an item is one of the best a character of its level can wear. Only those are worth something, since everything else is on the ground.
    /// </summary>
    private ItemJudgement? JudgeForLeveling(WorthItem item)
    {
        if (item.RequiredLevel is < 1 or > LastLevelingLevel || item.ItemClass is "Jewels" or KnownStats.Tablets) return null;

        var level = (item.RequiredLevel + LevelStep - 1) / LevelStep * LevelStep;
        if (Read(item, level) is not { Score: >= GreatScore } reading) return null;

        var names = reading.Keys.Select(Describe).Distinct().Take(3).ToList();
        return new ItemJudgement(Math.Round(reading.Score), ItemGrade.Good, $"Great for level {item.RequiredLevel}: {Join(names)}. Players who level a new character can pay for that", GetJudgedStats(reading, GetStats(item.ItemClass, level)))
        {
            WearLevel = item.RequiredLevel,
        };
    }

    /// <summary>
    /// Finds out who wants an item the most.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="level">The level of the character it is for.</param>
    /// <returns>Null when nobody buys rare items of this class.</returns>
    internal WorthReading? Read(WorthItem item, int level = AnyLevel) => WantedItems.Uses
        .Where(x => x.Classes.Contains(item.ItemClass, StringComparer.OrdinalIgnoreCase))
        .Select(x => Read(item, x, level))
        .MaxBy(x => x.Score);

    /// <summary>
    /// Reads an item for one kind of buyer.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="use">The buyer.</param>
    /// <param name="level">The level of the character it is for.</param>
    internal WorthReading Read(WorthItem item, ItemUse use, int level = AnyLevel)
    {
        var parts = use.Wishes.Select(x => ReadPart(item, x, level)).OfType<WorthPart>().OrderByDescending(x => x.Points).ToList();
        var dream = use.Wishes.Select(x => x.Weight).OrderDescending().Take(use.Dream).Sum();
        var score = 100 * Math.Min(1, parts.Sum(x => x.Points) / dream);
        if (use.Must is { } must) score *= use.WithoutMust + ((1 - use.WithoutMust) * Math.Min(1, (parts.FirstOrDefault(x => x.Wish.Name == must)?.Quality ?? 0) / MustQuality));
        if (item.IsCorrupted) score *= CorruptedShare;
        if (!item.IsMagic && parts.Any(x => x.Wish.SellsAlone && x.Quality > AloneQuality)) score = Math.Max(score, GoodScore);

        // One great stat on a magic item is what crafters start with.
        if (item.IsMagic) score = level == AnyLevel && parts.FirstOrDefault(x => x.Wish.Weight >= 0.9 && x.Quality > 0.85) != null ? Math.Max(score, GoodScore) : score * 0.6;

        var best = parts.Count > 0 ? parts[0].Points : 0;
        return new WorthReading(item, use, score, parts, parts.Where(x => x.Quality > 0.15 && x.Points >= best * KeyShare).Take(MostKeys).ToList());
    }

    /// <summary>
    /// Gets what a class can have of a wish and how high it goes.
    /// </summary>
    /// <param name="itemClass">The class.</param>
    /// <param name="wish">The wish.</param>
    /// <param name="level">The level of the character it is for.</param>
    /// <returns>The best value and the numbers of the stats, or null when the class can't have it.</returns>
    internal (double Top, IReadOnlyList<long> Ids)? GetTop(string itemClass, BuyerWish wish, int level = AnyLevel)
    {
        var known = GetStats(itemClass, level);
        switch (wish.Sum)
        {
            case WishSum.AllDamage or WishSum.PhysicalDamage or WishSum.ElementalDamage:
                return GetTopDamage(itemClass, wish.Sum, level) is > 0 and var damage ? (damage, []) : null;
            case WishSum.Defences:
                return (1, []);
            default:
                var found = wish.Stats.Select(x => known.GetValueOrDefault(StatKey.Of(x))).OfType<ClassStat>().ToList();
                if (found.Count == 0) return null;

                // Nobody has the best of both levels, but one more than the best of one is around.
                return (found.Max(x => x.Top) + (wish.Sum == WishSum.Levels && level == AnyLevel ? 1 : 0), found.SelectMany(x => x.Ids).Distinct().ToList());
        }
    }

    /// <summary>
    /// Gets the armour, evasion and energy shield of the best items of a class.
    /// </summary>
    /// <param name="itemClass">The class.</param>
    /// <param name="level">The level of the character it is for.</param>
    internal (double Armour, double Evasion, double EnergyShield) GetTopDefences(string itemClass, int level = AnyLevel)
    {
        if (WantedItems.Limits.GetValueOrDefault(itemClass) is not { } limit) return default;

        var known = GetStats(itemClass, level);
        return (Get(limit.Armour, "armour"), Get(limit.Evasion, "evasion rating"), Get(limit.EnergyShield, "energy shield"));

        double Get(double best, string name)
        {
            if (best <= 0) return 0;

            var flat = (known.GetValueOrDefault($"# to {name}") ?? known.GetValueOrDefault($"# to maximum {name}"))?.Top ?? 0;
            var increased = known.Where(x => x.Key.StartsWith("#% increased ", StringComparison.Ordinal) && x.Key.Contains(name.Split(' ')[0], StringComparison.Ordinal) && !x.Key.Contains("recharge", StringComparison.Ordinal)).Select(x => x.Value.Top).DefaultIfEmpty(0).Max();
            return ((best * GetBaseShare(level)) + flat) * (1 + (increased * SecondModShare / 100)) * BestQuality;
        }
    }

    private WorthPart? ReadPart(WorthItem item, BuyerWish wish, int level)
    {
        if (GetTop(item.ItemClass, wish, level) is not { } limit) return null;

        switch (wish.Sum)
        {
            case WishSum.PhysicalDamage:
                return CreateDamage(item.PhysicalDps);
            case WishSum.ElementalDamage:
                return CreateDamage(item.ElementalDps);
            case WishSum.AllDamage:
                return CreateDamage(item.PhysicalDps + item.ElementalDps);
            case WishSum.Defences:
                var top = GetTopDefences(item.ItemClass, level);
                return Create(Math.Min(1, Share(item.Armour, top.Armour) + Share(item.Evasion, top.Evasion) + Share(item.EnergyShield, top.EnergyShield)), []);
        }

        var known = GetStats(item.ItemClass, level);
        var found = wish.Stats.Select((x, i) => (Order: i, Key: StatKey.Of(x)))
            .SelectMany(x => item.Lines.Where(y => y.Key == x.Key && y.Value != null).GroupBy(y => y.Key).Select(y => (x.Order, Value: y.Sum(z => z.Value!.Value), Lines: y.ToList(), Stat: known.GetValueOrDefault(x.Key))))
            .Where(x => x.Stat != null)
            .ToList();
        if (found.Count == 0) return null;

        if (wish.Sum == WishSum.Levels)
        {
            var all = found.Where(x => x.Order == 0).ToList();
            var special = found.Where(x => x.Order > 0).OrderByDescending(x => x.Value).Take(1).ToList();
            return Create(all.Concat(special).Sum(x => x.Value), all.Concat(special).SelectMany(x => x.Lines).ToList()) with { Ids = all.Concat(special).SelectMany(x => x.Stat!.Ids).ToList() };
        }

        // "Added fire damage" goes higher than "added physical damage", so each is compared with its own best.
        var best = found.MaxBy(x => x.Value / x.Stat!.Top);
        return new WorthPart(wish, best.Value, best.Stat!.Top, GetQuality(best.Value / best.Stat.Top)) { Lines = best.Lines, Ids = best.Stat.Ids };

        WorthPart Create(double value, IReadOnlyList<WorthLine> lines) => new(wish, value, limit.Top, GetQuality(value / limit.Top)) { Lines = lines };

        WorthPart CreateDamage(double value) => new(wish, value, limit.Top, GetQuality(value / limit.Top, CommonDamage, PerfectDamage));

        static double Share(double value, double top) => top > 0 ? value / top : 0;
    }

    private static double GetBaseShare(int level) => Math.Min(1, FirstBaseShare + ((1 - FirstBaseShare) * level / TopBaseLevel));

    private static double GetQuality(double roll, double common = CommonRoll, double perfect = PerfectRoll) => Math.Pow(Math.Clamp((roll - common) / (perfect - common), 0, 1), 1.2);

    private double GetTopDamage(string itemClass, WishSum kind, int level)
    {
        if (WantedItems.Limits.GetValueOrDefault(itemClass) is not { Damage: > 0 } limit) return 0;

        var known = GetStats(itemClass, level);
        var speed = limit.Speed * (1 + (Get("#% increased attack speed").Top / 100));
        var physical = ((limit.Damage * GetBaseShare(level)) + Get("adds # to # physical damage").Top) * (1 + (Get("#% increased physical damage").Highest / 100)) * BestQuality * speed;

        // Three great rolls of three elements are on no weapon anybody has seen.
        var elements = new[] { "fire", "cold", "lightning" }.Select(x => Get($"adds # to # {x} damage").Top).OrderDescending().ToList();
        var elemental = (elements[0] + elements[1] + (elements[2] / 2)) * speed;
        return kind switch
        {
            WishSum.PhysicalDamage => physical,
            WishSum.ElementalDamage => elemental,
            
            // Nobody has the best of both, but a bit of the other kind always helps.
            _ => Math.Max(physical, elemental) * 1.1,
        };

        ClassStat Get(string key) => known.GetValueOrDefault(key) ?? new ClassStat(key, [], 0, 0);
    }

    /// <summary>
    /// Gets everything items of a class can have.
    /// </summary>
    /// <param name="itemClass">The class.</param>
    /// <param name="level">The level of the character it is for.</param>
    /// <returns>The stats by their text without numbers, see <see cref="StatKey"/>.</returns>
    internal IReadOnlyDictionary<string, ClassStat> GetStats(string itemClass, int level = AnyLevel) => stats.GetOrAdd((itemClass.ToLowerInvariant(), level), _ =>
    {
        var name = itemClass;
        if (name == "Jewels")
        {
            return WantedItems.JewelMods.SelectMany(gameData.FindJewelStat)
                .Select(x => (Text: OpenExpression().Replace(x, "#"), Key: StatKey.Of(OpenExpression().Replace(x, "$2")), Top: OpenExpression().Match(x) is { Success: true } match ? double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : StatKey.GetValue(x) ?? 0))
                .GroupBy(x => x.Key)
                .Select(x => new ClassStat(x.First().Text, [], x.Max(y => y.Top), x.Max(y => y.Top)))
                .Concat(KnownStats.Get(name))
                .DistinctBy(x => StatKey.Of(x.Text))
                .ToDictionary(x => StatKey.Of(x.Text));
        }

        if (name == KnownStats.Tablets) return KnownStats.Get(name).ToDictionary(x => StatKey.Of(x.Text));

        return gameData.GetRareStats(name)
            .GroupBy(x => StatKey.Of(x.Value))
            .Select(x => (x.Key, Text: x.First().Value, Ids: x.Select(y => y.Key).ToList(), Range: gameData.GetStatRange(name, x.Select(y => y.Key), level)))
            .Where(x => x.Range != null)
            .ToDictionary(x => x.Key, x => new ClassStat(x.Text, x.Ids, x.Range!.Top, Math.Max(Math.Abs(x.Range.Highest), Math.Abs(x.Range.Lowest))));
    });

    private static ItemGrade GetGrade(WorthReading reading) => reading.Score switch
    {
        >= GreatScore => ItemGrade.Great,
        >= GoodScore => ItemGrade.Good,
        >= UsableScore => ItemGrade.Usable,
        _ => ItemGrade.Junk,
    };

    private List<JudgedStat> GetJudgedStats(WorthReading reading, IReadOnlyDictionary<string, ClassStat> known) => reading.Item.Lines
        .Select(line =>
        {
            var part = reading.Parts.FirstOrDefault(x => x.Lines.Contains(line));
            var roll = known.GetValueOrDefault(line.Key) is { Top: > 0 } stat && line.Value is { } value ? Math.Clamp(value / stat.Top, 0, 1) : 0;
            return new JudgedStat(line.Text, Math.Round(roll, 2), part == null ? 0 : Math.Round(Math.Min(1, part.Wish.Weight), 2), part != null && reading.Keys.Contains(part));
        })
        .OrderByDescending(x => x.IsKey)
        .ThenByDescending(x => x.Worth * x.Roll)
        .ToList();

    /// <summary>
    /// Says why, in the words of a player.
    /// </summary>
    private static string GetReason(WorthReading reading, ItemGrade grade)
    {
        var names = reading.Keys.Select(x => reading.Item.ItemClass == KnownStats.Tablets ? x.Wish.Name : Describe(x)).Distinct().Take(3).ToList();
        if (reading.Item.IsMagic && grade == ItemGrade.Good && names.Count > 0) return $"{Capitalize(names[0])} is a good start for crafters";
        if (grade == ItemGrade.Great) return $"{Capitalize(Join(names))}{(names.Count > 1 ? " together" : "")}, {reading.Use.Buyers} {(reading.Use.IsOne ? "pays" : "pay")} a lot for that";
        if (grade == ItemGrade.Good) return $"{Capitalize(Join(names))}, good for {reading.Use.Buyers}";

        // The first wish is what they look at first, so a low one explains the most.
        var must = reading.Use.Must == null ? null : reading.Use.Wishes.First(x => x.Name == reading.Use.Must);
        if (must != null && reading.Parts.FirstOrDefault(x => x.Wish == must) is { Quality: < 0.45, Value: > 0 } low) return $"Only {DescribeValue(low)}, the best have {DescribeTop(low)}";
        if (must != null && reading.Parts.All(x => x.Wish != must)) return $"No {must.Name}, and {reading.Use.Buyers} {(reading.Use.IsOne ? "looks" : "look")} for that first";
        if (names.Count == 0) return "Nothing on it that buyers look for";

        return grade == ItemGrade.Usable ? $"{Capitalize(Join(names))}, but the rest doesn't add much" : $"Only {Join(names)}, that is on many items";
    }

    private static string Describe(WorthPart part) => part.Wish.Sum switch
    {
        WishSum.PhysicalDamage or WishSum.ElementalDamage or WishSum.AllDamage => DescribeValue(part),
        WishSum.Defences => part.Quality > 0.6 ? "high defences" : "decent defences",
        _ when part.Wish.Name.EndsWith("levels", StringComparison.Ordinal) => DescribeValue(part),
        _ => part.Quality > 0.6 ? $"high {part.Wish.Name}" : part.Wish.Name,
    };

    private static string DescribeValue(WorthPart part) => part.Wish.Sum switch
    {
        WishSum.PhysicalDamage => string.Create(CultureInfo.InvariantCulture, $"{part.Value:0} physical dps"),
        WishSum.ElementalDamage => string.Create(CultureInfo.InvariantCulture, $"{part.Value:0} elemental dps"),
        WishSum.AllDamage => string.Create(CultureInfo.InvariantCulture, $"{part.Value:0} dps"),
        WishSum.Defences => "low defences",
        _ when part.Wish.Name.EndsWith("levels", StringComparison.Ordinal) => string.Create(CultureInfo.InvariantCulture, $"+{part.Value:0} to {GetSkills(part)}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{part.Value:0.#}% {part.Wish.Name}"),
    };

    private static string DescribeTop(WorthPart part) => part.Wish.Sum switch
    {
        WishSum.PhysicalDamage or WishSum.ElementalDamage or WishSum.AllDamage => string.Create(CultureInfo.InvariantCulture, $"about {Math.Round(part.Top * PerfectDamage / 50) * 50:0}"),
        WishSum.Defences => "a lot more",
        _ when part.Wish.Name.EndsWith("levels", StringComparison.Ordinal) => string.Create(CultureInfo.InvariantCulture, $"+{part.Top:0}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{part.Top:0.#}%"),
    };

    /// <summary>
    /// Gets which skills the levels are for, like "fire skills".
    /// </summary>
    private static string GetSkills(WorthPart part) => part.Lines.Select(x => x.Key).OrderBy(x => x.Contains("all spell", StringComparison.Ordinal)).FirstOrDefault(x => x.StartsWith(AnyLevels, StringComparison.Ordinal)) is { } key ? key[AnyLevels.Length..].Trim() : "skills";

    private static string Join(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "good stats",
        1 => names[0],
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };

    private static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    [GeneratedRegex(@"\((-?[\d.]+)-(-?[\d.]+)\)")]
    private static partial Regex OpenExpression();
}
