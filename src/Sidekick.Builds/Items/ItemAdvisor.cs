using Sidekick.Builds.Advice;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// Compares copied items with a guide and with what the character wears.
/// </summary>
internal sealed class ItemAdvisor(BuildGameData gameData) : IItemAdvisor
{
    private const int PerfectScore = 80;

    private const int GoodScore = 50;

    private const int UsableScore = 25;

    /// <summary>Differences below this are just another roll.</summary>
    private const int ClearScoreDifference = 5;

    private const double ClearDamageDifference = 0.1;

    private const int MaximumDifferences = 5;

    /// <summary>What helps every character, for slots the guide says nothing about.</summary>
    private static readonly IReadOnlyList<WantedStat> UsualStats = [Want("Life"), Want("Fire Resistance"), Want("Cold Resistance"), Want("Lightning Resistance")];

    private static readonly IReadOnlyList<WantedStat> UsualBootStats = [Want("Movement Speed"), .. UsualStats];

    private readonly ItemTextParser parser = new(gameData);

    private readonly GemAdvisor gems = new(gameData);

    /// <inheritdoc/>
    public CopiedItem? Parse(string? itemText) => parser.Parse(itemText);

    /// <inheritdoc/>
    public IReadOnlyList<StatMatch> FindStats(IReadOnlyList<WantedStat> wanted, CopiedItem item) => ItemScore.Rate(wanted, item, item.RequiredLevel).Stats;

    /// <inheritdoc/>
    public IReadOnlyList<GearSlot> GetSlots(CopiedItem item, CharacterState? character = null) => ItemSlots.Get(item.ItemClass)
        .Where(x => !ItemSlots.IsSpecial(x) || character?.Equipment.ContainsKey(x) == true)
        .ToList();

    /// <inheritdoc/>
    public ItemVerdict Evaluate(string? itemText, BuildGuide guide, CharacterState character, BuildStage? stage = null, IReadOnlyDictionary<GearSlot, GearNeed>? needs = null)
    {
        if (Parse(itemText) is not { } item) return new ItemVerdict { Kind = VerdictKind.NotAnItem };

        stage ??= StagePicker.Pick(guide, character).Stage;
        var later = guide.Stages.SkipWhile(x => x.Id != stage.Id).Skip(1).ToList();
        if (gems.Evaluate(item, stage, later, character) is { } gemVerdict) return gemVerdict;

        if (item.ItemClass == "Jewels") return EvaluateJewel(item, stage, later, character);

        if (ItemSlots.Get(item.ItemClass).Count == 0) return EvaluateRune(item, stage, later);

        var slots = GetPossibleSlots(item, stage, character).Select(x => EvaluateSlot(item, x, stage, character)).OfType<SlotVerdict>()
            .Select(x => CheckNeed(x, item, needs?.GetValueOrDefault(x.Slot)))
            .OrderBy(x => x.Misfit != null)
            .ThenByDescending(x => x.Kind)
            .ThenByDescending(x => x.IsUpgrade == true)
            .ThenByDescending(x => x.Score - (x.EquippedScore ?? 0))
            .ToList();
        var verdict = new ItemVerdict
        {
            Kind = slots.Count > 0 ? slots[0].Kind : VerdictKind.NotForBuild,
            Item = item,
            Slots = slots,
            Problems = GetProblems(item, character, slots.FirstOrDefault(), needs),
            KeepForLater = FindLaterUse(item, slots.FirstOrDefault(), later, character),
        };
        return verdict with
        {
            Summary = GetSummary(item, verdict.Best, character, needs),
        };
    }

    private static WantedStat Want(string text) => new()
    {
        Text = text,
    };

    /// <summary>The slots of an item, with the special ones when the guide uses them.</summary>
    private static IEnumerable<GearSlot> GetPossibleSlots(CopiedItem item, BuildStage stage, CharacterState character) => ItemSlots.Get(item.ItemClass)
        .Where(x => !ItemSlots.IsSpecial(x) || character.Equipment.ContainsKey(x) || stage.GetGear(x).Any());

    private SlotVerdict? EvaluateSlot(CopiedItem item, GearSlot slot, BuildStage stage, CharacterState character)
    {
        var wishes = GetWishes(slot, stage, character);
        if (slot.IsWeapon())
        {
            // A weapon only fits when the build uses its kind: a crossbow is no help for a bow build, however good it is.
            var fitting = wishes.Where(x => GetItemClass(x) is not { } itemClass || itemClass == item.ItemClass).ToList();
            var isUnknown = !stage.Gear.Any(x => x.Slot.IsWeapon()) && slot is GearSlot.Weapon1 or GearSlot.Offhand1;
            if (fitting.Count == 0 && !isUnknown) return null;

            wishes = fitting;
        }

        var worn = character.Equipment.TryGetValue(slot, out var text) ? Parse(text) : null;
        var ratings = wishes.Select(x => Rate(item, x, slot, character.Level)).ToList();
        var best = ratings.Count > 0 ? ratings.OrderByDescending(x => x.IsUnique).ThenByDescending(x => x.Score).First() : Rate(item, null, slot, character.Level);
        var wornRating = worn == null ? null : (Rating?)Rate(worn, best.Wish, slot, character.Level);
        var isUpgrade = worn == null || wornRating == null || worn.Text == item.Text ? null : IsBetter(item, best, worn, wornRating.Value);
        return new SlotVerdict
        {
            Slot = slot,
            Kind = GetKind(best, isUpgrade),
            Score = best.Score,
            Wanted = best.Wish,
            IsBuildUnique = best.IsUnique,
            IsBuildBase = best.Wish?.BaseType is { } baseType ? NameKey.Of(baseType) == NameKey.Of(item.BaseType) : null,
            Stats = best.Stats,
            Equipped = worn,
            EquippedScore = wornRating?.Score,
            IsUpgrade = isUpgrade,
            Differences = worn == null || worn.Text == item.Text ? [] : GetDifferences(item.Numbers, worn.Numbers),
        };
    }

    /// <summary>An item that breaks the build is no upgrade. The unique of the guide is what the build is made for, but it can still cost spirit.</summary>
    private static SlotVerdict CheckNeed(SlotVerdict verdict, CopiedItem item, GearNeed? need)
    {
        if (need == null || verdict.Equipped?.Text == item.Text || item.IsUnidentified) return verdict;

        // Several choices of the guide can be for different classes, and all of them were compared already.
        if (need.GetMisfit(item with { ItemClass = need.ItemClass ?? item.ItemClass }, verdict.IsBuildUnique || verdict.IsBuildBase == true ? [GearNeedKind.Base, GearNeedKind.Defence] : verdict.Wanted is { BaseType: null } ? [GearNeedKind.Base] : null) is not { } misfit) return verdict;

        return verdict with
        {
            Misfit = misfit,
            Kind = VerdictKind.Weak,
            IsUpgrade = false,
        };
    }

    /// <summary>What the guide wants in a slot, as far as the character is ready for it.</summary>
    private static List<StageItem> GetWishes(GearSlot slot, BuildStage stage, CharacterState character)
    {
        var wishes = stage.GetGear(slot).ToList();

        // Guides often describe only one ring or one charm and mean all of them.
        if (wishes.Count == 0 && slot is GearSlot.Ring2 or GearSlot.Ring3) wishes = stage.GetGear(GearSlot.Ring1).Where(x => x.UniqueName == null).ToList();

        var ready = wishes.Where(x => x.FromLevel == null || x.FromLevel <= character.Level).ToList();
        return ready.Count > 0 ? ready : wishes;
    }

    private string? GetItemClass(StageItem wish) => wish.ItemClass ?? gameData.FindUnique(wish.UniqueName)?.ItemClass ?? gameData.FindBase(wish.BaseType)?.ItemClass;

    private static Rating Rate(CopiedItem item, StageItem? wish, GearSlot slot, int level)
    {
        if (wish?.UniqueName != null && item.IsUnique && NameKey.Of(wish.UniqueName) == NameKey.Of(item.Name)) return new Rating(wish, 100, ItemScore.Rate(wish.Stats, item, level).Stats, true, true);

        var isBase = wish?.BaseType != null && NameKey.Of(wish.BaseType) == NameKey.Of(item.BaseType);
        if (slot.IsFlaskOrCharm())
        {
            // What a charm does comes from its base, the stats matter little.
            var rated = ItemScore.Rate(wish?.Stats ?? [], item, level);
            return new Rating(wish, isBase ? Math.Max(PerfectScore, rated.Score) : rated.Score, rated.Stats, false, wish != null);
        }

        var hasStats = wish?.Stats.Count > 0;
        var wanted = hasStats ? wish!.Stats : slot switch
        {
            GearSlot.Boots => UsualBootStats,
            _ when slot.IsWeapon() => [],
            _ => UsualStats,
        };
        var (score, stats) = ItemScore.Rate(wanted, item, level);
        return new Rating(wish, score, stats, false, hasStats);
    }

    private static VerdictKind GetKind(Rating rating, bool? isUpgrade)
    {
        if (rating.IsUnique) return VerdictKind.Perfect;

        // Without a wish of the guide it can only be said if it is better than before.
        if (!rating.IsFromGuide) return isUpgrade == true || (isUpgrade == null && rating.Score >= UsableScore) ? VerdictKind.Usable : VerdictKind.Weak;

        if (isUpgrade == false) return VerdictKind.Weak;

        return rating.Score switch
        {
            >= PerfectScore => VerdictKind.Perfect,
            >= GoodScore => VerdictKind.Good,
            >= UsableScore => VerdictKind.Usable,
            _ => isUpgrade == true ? VerdictKind.Usable : VerdictKind.Weak,
        };
    }

    private bool? IsBetter(CopiedItem item, Rating rating, CopiedItem worn, Rating wornRating)
    {
        if (rating.IsUnique != wornRating.IsUnique) return rating.IsUnique;

        // The damage of a weapon matters more than all of its other stats.
        if (item.Numbers.DamagePerSecond > 0 && worn.Numbers.DamagePerSecond > 0)
        {
            var ratio = item.Numbers.DamagePerSecond / worn.Numbers.DamagePerSecond;
            if (Math.Abs(ratio - 1) > ClearDamageDifference) return ratio > 1;
        }

        if (Math.Abs(rating.Score - wornRating.Score) > ClearScoreDifference) return rating.Score > wornRating.Score;

        // Flasks and bases of a higher level are better, all else being equal.
        var level = gameData.FindBase(item.BaseType)?.Level ?? 0;
        var wornLevel = gameData.FindBase(worn.BaseType)?.Level ?? 0;
        return item.ItemClass is "Life Flasks" or "Mana Flasks" && level != wornLevel ? level > wornLevel : null;
    }

    private static List<string> GetDifferences(ItemNumbers item, ItemNumbers worn)
    {
        var differences = new (int Value, string Unit, int Weight)[]
        {
            (item.DamagePerSecond > 0 && worn.DamagePerSecond > 0 ? (int)Math.Round(item.DamagePerSecond - worn.DamagePerSecond) : 0, " damage per second", 3),
            (item.Life - worn.Life, " life", 1),
            (item.Spirit - worn.Spirit, " spirit", 3),
            (item.MovementSpeed - worn.MovementSpeed, "% movement speed", 4),
            (item.FireResistance - worn.FireResistance, "% fire resistance", 2),
            (item.ColdResistance - worn.ColdResistance, "% cold resistance", 2),
            (item.LightningResistance - worn.LightningResistance, "% lightning resistance", 2),
            (item.ChaosResistance - worn.ChaosResistance, "% chaos resistance", 2),
            (item.Attributes.Strength - worn.Attributes.Strength, " strength", 1),
            (item.Attributes.Dexterity - worn.Attributes.Dexterity, " dexterity", 1),
            (item.Attributes.Intelligence - worn.Attributes.Intelligence, " intelligence", 1),
            (item.Mana - worn.Mana, " mana", 1),
        };
        return differences.Where(x => x.Value != 0)
            .OrderByDescending(x => Math.Abs(x.Value) * x.Weight)
            .Take(MaximumDifferences)
            .Select(x => $"{(x.Value > 0 ? "+" : "")}{x.Value}{x.Unit}")
            .ToList();
    }

    private static List<string> GetProblems(CopiedItem item, CharacterState character, SlotVerdict? best, IReadOnlyDictionary<GearSlot, GearNeed>? needs)
    {
        var problems = new List<string>();
        if (item.RequiredLevel > character.Level) problems.Add($"Needs level {item.RequiredLevel}, you are {character.Level}");

        if (character.Attributes is { } attributes && attributes.MissingFor(item.RequiredAttributes) is { IsZero: false } missing) problems.Add($"You need {missing} more for it");

        var isWorn = character.Equipment.Any(x => x.Value.Trim() == item.Text);
        if (!isWorn && best != null && needs?.GetValueOrDefault(best.Slot)?.GetWarning(item) is { } warning) problems.Add(warning);

        return problems;
    }

    private string? FindLaterUse(CopiedItem item, SlotVerdict? best, IReadOnlyList<BuildStage> later, CharacterState character)
    {
        if (best?.IsBuildUnique == true) return null;

        foreach (var stage in later)
        {
            // Judged for the level at which that stage starts, not for now.
            var then = character with { Level = Math.Max(character.Level, stage.MinLevel), Equipment = new Dictionary<GearSlot, string>() };
            var slots = GetPossibleSlots(item, stage, then).Select(x => EvaluateSlot(item, x, stage, then)).OfType<SlotVerdict>().ToList();
            if (slots.Any(x => x.IsBuildUnique)) return $"Keep it for {stage.Name}: it is the build's unique";

            if ((best == null || best.Kind < VerdictKind.Usable) && slots.Any(x => x is { Kind: >= VerdictKind.Good and not VerdictKind.NotAnItem, Wanted: not null })) return $"Keep it for {stage.Name}, it is good there";
        }

        return null;
    }

    private static string GetSummary(CopiedItem item, SlotVerdict? best, CharacterState character, IReadOnlyDictionary<GearSlot, GearNeed>? needs)
    {
        if (best == null)
        {
            // The weapon with the most passives says best why.
            var need = needs?.Values.Where(x => x is { ItemClass: not null, ClassReason: not null }).Where(x => x.Slot.IsMainHand() != item.ItemClass is "Quivers" or "Foci" or "Tower Shields" or "Crest Shields" or "Targes" or "Bucklers").MaxBy(x => x.Passives + x.Skills.Count);
            return $"Your build doesn't use {item.ItemClass.ToLowerInvariant()}{(need == null ? "" : $", it needs {need.ItemClass!.ToLowerInvariant()} for {need.ClassReason}")}";
        }

        var slot = best.Slot.GetName().ToLowerInvariant();
        if (character.Equipment.Any(x => x.Value.Trim() == item.Text)) return $"You wear this ({slot})";

        if (best.Misfit != null) return best.Misfit;

        if (item.IsUnidentified) return best.IsBuildUnique ? $"The unique of your build ({slot})" : $"Identify it first, it could go in {slot}";

        if (best.IsBuildUnique) return $"The unique of your build ({slot})";

        var wanted = best.Stats.Count;
        var found = best.Stats.Count(x => x.IsMatch);
        var count = best.Wanted?.Stats.Count > 0 ? $": {found} of {wanted} stats" : "";
        return best.Kind switch
        {
            VerdictKind.Perfect => $"Great for {slot}{count}",
            VerdictKind.Good => $"Good for {slot}{count}",
            VerdictKind.Usable => best.IsUpgrade == true ? $"Better than what you wear ({slot}){count}" : $"Okay for {slot} for now{count}",
            _ when best.IsUpgrade == false => $"Yours is better ({slot})",
            _ => $"Not much use for {slot}{count}",
        };
    }

    private static ItemVerdict EvaluateJewel(CopiedItem item, BuildStage stage, IReadOnlyList<BuildStage> later, CharacterState character)
    {
        var (kind, stats) = Rate(stage);
        var laterStage = kind < VerdictKind.Usable ? later.FirstOrDefault(x => Rate(x).Kind is VerdictKind.Good or VerdictKind.Perfect) : null;
        return new ItemVerdict
        {
            Kind = kind,
            Item = item,
            Summary = kind switch
            {
                VerdictKind.Perfect when item.IsUnique => "The unique jewel of your build",
                VerdictKind.Perfect or VerdictKind.Good => $"Good jewel for your build: {string.Join(", ", stats)}",
                VerdictKind.Usable => $"This jewel helps a bit: {string.Join(", ", stats)}",
                _ => "Your build wants other stats on jewels",
            },
            KeepForLater = laterStage == null ? null : $"Keep it for {laterStage.Name}, it is good there",
        };

        (VerdictKind Kind, IReadOnlyList<string> Stats) Rate(BuildStage target)
        {
            if (item.IsUnique && target.Jewels.Any(x => NameKey.Of(x.UniqueName) == NameKey.Of(item.Name))) return (VerdictKind.Perfect, []);

            // Guides give a list for each socket, but the same jewel fits in all of them.
            var best = target.Jewels.Where(x => x.UniqueName == null && x.Stats.Count > 0).Select(x => ItemScore.Rate(x.Stats, item, character.Level)).OrderByDescending(x => x.Score).FirstOrDefault();
            var found = best.Stats?.Where(x => x.IsMatch).Select(x => x.ItemText!).ToList() ?? [];

            // A jewel only has up to four stats, so the count says more than the share of the guide's list.
            return (found.Count switch
            {
                >= 3 => VerdictKind.Perfect,
                2 => VerdictKind.Good,
                1 => VerdictKind.Usable,
                _ => VerdictKind.NotForBuild,
            }, found);
        }
    }

    /// <summary>Runes and soul cores the guide names. Everything else that can't be worn is no matter for a guide.</summary>
    private static ItemVerdict EvaluateRune(CopiedItem item, BuildStage stage, IReadOnlyList<BuildStage> later)
    {
        var name = NameKey.Of(item.Name);
        var slots = GetSlots(stage);
        var laterStage = slots.Count > 0 ? null : later.FirstOrDefault(x => GetSlots(x).Count > 0);
        if (slots.Count == 0 && laterStage == null) return new ItemVerdict { Kind = VerdictKind.NotAnItem, Item = item };

        return new ItemVerdict
        {
            Kind = slots.Count > 0 ? VerdictKind.Good : VerdictKind.Usable,
            Item = item,
            Summary = slots.Count > 0 ? $"Your build puts it in: {string.Join(", ", slots)}" : "Your build needs it later",
            KeepForLater = laterStage == null ? null : $"Keep it for {laterStage.Name}: {string.Join(", ", GetSlots(laterStage))}",
        };

        List<string> GetSlots(BuildStage target) => target.Gear.Where(x => x.Runes.Any(rune => NameKey.Of(rune) == name)).Select(x => x.Slot.GetName().ToLowerInvariant()).Distinct().ToList();
    }

    /// <summary>An item compared with one wish of the guide.</summary>
    /// <param name="Wish">The wish, or null when the guide has none.</param>
    /// <param name="Score">Points from 0 to 100.</param>
    /// <param name="Stats">The wanted stats.</param>
    /// <param name="IsUnique">True when it is the unique the guide names.</param>
    /// <param name="IsFromGuide">False when the stats are only those every character looks for.</param>
    private readonly record struct Rating(StageItem? Wish, int Score, IReadOnlyList<StatMatch> Stats, bool IsUnique, bool IsFromGuide);
}
