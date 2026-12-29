using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Finds out what the passives, the skills and the guide need from the gear. An item with better stats is worth nothing when half of the passives stop working.
/// </summary>
internal sealed partial class GearNeedsAdvisor(IBuildGameData gameData)
{
    /// <summary>With fewer passives for a weapon or a defence, they were only on the way to something else.</summary>
    private const int EnoughPassives = 3;

    /// <summary>A passive for the defences of a worn item says more than one for all of them.</summary>
    private const int ItemPassiveWeight = 2;

    /// <summary>The words passives use for each class.</summary>
    private static readonly Dictionary<string, Regex> ClassWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bows"] = Word("Bows?"),
        ["Crossbows"] = Word("Crossbows?"),
        ["Claws"] = Word("Claws?"),
        ["Daggers"] = Word("Daggers?"),
        ["Flails"] = Word("Flails?"),
        ["Spears"] = Word("Spears?"),
        ["Quarterstaves"] = Word("Quarterstaff|Quarterstaves"),
        ["Staves"] = Word("Staff|Staves"),
        ["Wands"] = Word("Wands?"),
        ["Sceptres"] = Word("Sceptres?"),
        ["Talismans"] = Word("Talismans?"),
        ["Traps"] = Word("Traps?"),
        ["One Hand Axes"] = Word("Axes?"),
        ["Two Hand Axes"] = Word("Axes?"),
        ["One Hand Maces"] = Word("Maces?"),
        ["Two Hand Maces"] = Word("Maces?"),
        ["One Hand Swords"] = Word("Swords?"),
        ["Two Hand Swords"] = Word("Swords?"),
        ["Quivers"] = Word("Quivers?"),
        ["Foci"] = Word("Focus|Foci"),
        ["Tower Shields"] = Word("(?<!Energy )Shields?"),
        ["Crest Shields"] = Word("(?<!Energy )Shields?"),
        ["Targes"] = Word("(?<!Energy )Shields?"),
        ["Bucklers"] = Word("(?<!Energy )Shields?|Bucklers?"),
    };

    private static readonly HashSet<string> OneHanded = ["Claws", "Daggers", "Flails", "Spears", "One Hand Axes", "One Hand Maces", "One Hand Swords"];

    private static readonly HashSet<string> TwoHanded = ["Quarterstaves", "Two Hand Axes", "Two Hand Maces", "Two Hand Swords"];

    /// <summary>Nearly all bases of these classes grant the same skill, so it is no reason to choose one of them. A dagger that can parry is special.</summary>
    private static readonly HashSet<string> HasCommonSkill = ["Spears", "One Hand Swords", "Two Hand Swords", "Traps", "Tower Shields", "Crest Shields", "Targes", "Bucklers"];

    /// <summary>Works out what every slot needs.</summary>
    /// <param name="advice">The rest of the advice.</param>
    public IReadOnlyDictionary<GearSlot, GearNeed> GetNeeds(BuildAdvice advice) => GearSlots.All
        .Where(x => !x.IsFlaskOrCharm())
        .Select(x => GetNeed(advice, x, GetWish(advice, x)))
        .ToDictionary(x => x.Slot);

    /// <summary>Works out what a slot needs.</summary>
    /// <param name="advice">The rest of the advice.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="wish">What the guide wants there, or the choice of the player, or null.</param>
    public GearNeed GetNeed(BuildAdvice advice, GearSlot slot, StageItem? wish)
    {
        var nodes = GetPassives(advice, slot.GetWeaponSet());

        // Without a word of the guide, the worn weapon is what the character is built around.
        var isWorn = false;
        if (wish == null && slot.IsWeapon() && advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped is { IsUnidentified: false } worn && IsFitting(worn.ItemClass, nodes))
        {
            isWorn = true;
            wish = new StageItem { Slot = slot, ItemClass = worn.ItemClass, BaseType = worn.BaseType, UniqueName = worn.IsUnique ? worn.Name : null };
        }

        var need = GetSpirit(advice, slot) with { Attributes = GetAttributes(advice, slot) };
        if (slot.IsWeapon()) need = AddWeapon(need, advice, wish, nodes);
        else if (slot is GearSlot.Helmet or GearSlot.BodyArmour or GearSlot.Gloves or GearSlot.Boots) need = AddDefences(need, wish, advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped, nodes);

        // A unique brings its own stats instead of those of the base, and the guide chose it with that in mind.
        if (wish is not { UniqueName: null, BaseType: { } name } || gameData.FindBase(name) is not { } baseType) return need;

        var stats = baseType.Stats.Where(x => slot.IsWeapon() ? !HasCommonSkill.Contains(baseType.ItemClass) || !CommonSkillExpression().IsMatch(x) : !PlainStatExpression().IsMatch(x)).ToList();
        return stats.Count == 0 || !slot.IsWeapon() && need.Defences == Defences.None ? need : need with { BaseType = baseType.Name, BaseStats = stats, IsBaseWorn = isWorn, BaseFromLevel = baseType.Level > advice.Character.Level ? baseType.Level : null };
    }

    /// <summary>Whether a worn weapon can be the one the passives are for. While leveling, many wear whatever they find.</summary>
    private static bool IsFitting(string itemClass, IReadOnlyList<PassiveNode> nodes) => GetFavorite(nodes).Count < EnoughPassives || ClassWords.GetValueOrDefault(itemClass) is not { } word || nodes.Any(x => Mentions(x, word));

    private static (string Name, int Count) GetFavorite(IReadOnlyList<PassiveNode> nodes) => ClassWords.Select(x => (Name: x.Key, Count: nodes.Count(node => Mentions(node, x.Value)))).MaxBy(x => x.Count);

    private static StageItem? GetWish(BuildAdvice advice, GearSlot slot)
    {
        var wishes = advice.Stage.GetGear(slot).ToList();
        return wishes.FirstOrDefault(x => (x.FromLevel ?? 1) <= advice.Character.Level) ?? wishes.FirstOrDefault();
    }

    private GearNeed AddWeapon(GearNeed need, BuildAdvice advice, StageItem? wish, IReadOnlyList<PassiveNode> nodes)
    {
        var itemClass = wish?.ItemClass ?? gameData.FindUnique(wish?.UniqueName)?.ItemClass ?? gameData.FindBase(wish?.BaseType)?.ItemClass;

        // A guide without gear still says it with its passives.
        if (itemClass == null && need.Slot == GearSlot.Weapon1 && !advice.Stage.Gear.Any(x => x.Slot.IsWeapon()))
        {
            var (name, count) = GetFavorite(nodes);

            // An axe can be for one hand or for two, and shields go into the other hand.
            if (count >= EnoughPassives && !name.Contains("Hand", StringComparison.Ordinal) && !IsOffHand(name)) itemClass = name;
        }

        if (string.IsNullOrEmpty(itemClass)) return need;

        var words = new[]
            {
                ClassWords.GetValueOrDefault(itemClass),
                OneHanded.Contains(itemClass) ? OneHandExpression() : null,
                TwoHanded.Contains(itemClass) ? TwoHandExpression() : null,
            }.OfType<Regex>()
            .ToList();
        var set = need.Slot.GetWeaponSet();
        return need with
        {
            ItemClass = itemClass,
            Passives = nodes.Count(node => words.Any(word => Mentions(node, word))),
            Skills = advice.Skills.All
                .Where(x => x.Gem is { Weapons.Count: > 0 } gem && !gem.Weapons.Any(y => y.StartsWith("Any ", StringComparison.Ordinal)) && (x.Skill.WeaponSets == WeaponSets.None || x.Skill.WeaponSets.HasFlag(set)) && WeaponFit.Fits(gem, itemClass, null) == true)
                .Select(x => x.Skill.Name)
                .Distinct()
                .ToList(),
        };
    }

    private GearNeed AddDefences(GearNeed need, StageItem? wish, CopiedItem? worn, IReadOnlyList<PassiveNode> nodes)
    {
        var counts = new[] { (Kind: Defences.Armour, Word: "Armour"), (Kind: Defences.Evasion, Word: "Evasion"), (Kind: Defences.EnergyShield, Word: "Energy Shield") }
            .Select(x => (x.Kind, Nodes: nodes.Where(node => node.Stats.Any(stat => IsDefence(stat, x.Word))).ToList()))
            .Select(x => (x.Kind, x.Nodes.Count, Weight: x.Nodes.Sum(node => node.Stats.Any(stat => stat.Contains("from Equipped", StringComparison.Ordinal)) ? ItemPassiveWeight : 1)))
            .ToList();

        // The base of the guide says it best.
        if (wish is { UniqueName: null } && gameData.FindBase(wish.BaseType)?.Requirements is { IsZero: false } values)
        {
            var kinds = (values.Strength > 0 ? Defences.Armour : 0) | (values.Dexterity > 0 ? Defences.Evasion : 0) | (values.Intelligence > 0 ? Defences.EnergyShield : 0);
            return need with { Defences = kinds, NeedsAllDefences = true, DefencePassives = counts.Where(x => kinds.HasFlag(x.Kind)).Sum(x => x.Count) };
        }

        var most = counts.Max(x => x.Weight);
        if (most < EnoughPassives) return need;

        var chosen = counts.Where(x => x.Weight * 2 >= most).ToList();

        // Many mix two kinds, and what they wear shows it better than the passives. Who has all three wears anything.
        var all = chosen.Aggregate(GearNeed.GetDefences(worn), (sum, x) => sum | x.Kind);
        return all == (Defences.Armour | Defences.Evasion | Defences.EnergyShield) ? need : need with { Defences = all, DefencePassives = counts.Where(x => all.HasFlag(x.Kind)).Sum(x => x.Count) };
    }

    /// <summary>The spirit that only fits because of the worn item.</summary>
    private static GearNeed GetSpirit(BuildAdvice advice, GearSlot slot)
    {
        var need = new GearNeed { Slot = slot };
        var worn = advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped?.Numbers.Spirit ?? 0;
        var spirit = advice.Spirit;
        if (worn == 0) return need;

        var set = slot.GetWeaponSet() switch
        {
            WeaponSets.Set1 => 0,
            WeaponSets.Set2 => 1,
            WeaponSets.Set3 => 2,
            _ => -1,
        };
        var kept = Enumerable.Range(0, spirit.AvailablePerSet.Count)
            .Where(x => set < 0 || x == set)
            .Select(x => spirit.UsedPerSet[x] - (spirit.AvailablePerSet[x] - worn))
            .DefaultIfEmpty(0)
            .Max();
        return kept <= 0 ? need : need with { Spirit = Math.Min(kept, worn), SpiritSkills = spirit.Uses.Where(x => x is { Fits: true, Spirit: > 0 }).Select(x => x.Name).Distinct().ToList() };
    }

    /// <summary>The attributes that are only enough because of the worn item.</summary>
    private static AttributeValues GetAttributes(BuildAdvice advice, GearSlot slot)
    {
        // Only the first weapon set is in what the character has.
        if (advice.Attributes.Current is not { } current || slot.GetWeaponSet() is WeaponSets.Set2 or WeaponSets.Set3) return default;

        var worn = advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot)?.Equipped?.Numbers.Attributes ?? default;
        var needed = advice.Attributes.NeededNow;
        return new AttributeValues(Get(needed.Strength, current.Strength, worn.Strength), Get(needed.Dexterity, current.Dexterity, worn.Dexterity), Get(needed.Intelligence, current.Intelligence, worn.Intelligence));

        static int Get(int needed, int current, int worn) => Math.Clamp(needed - (current - worn), 0, Math.Max(0, worn));
    }

    /// <summary>The passives of the stage and those of the character that count for a weapon set.</summary>
    private List<PassiveNode> GetPassives(BuildAdvice advice, WeaponSets set)
    {
        var number = set switch
        {
            WeaponSets.Set1 => 1,
            WeaponSets.Set2 => 2,
            WeaponSets.Set3 => 3,
            _ => 0,
        };
        var taken = advice.Stage.Passives.Concat(advice.Stage.AscendancyPassives).Select(x => (Id: x.NodeId, Set: x.WeaponSet)).Concat(advice.Character.Passives.Select(x => (Id: x.Key, Set: x.Value)));

        return taken.Where(x => x.Set <= 0 || number == 0 || x.Set == number)
            .Select(x => x.Id)
            .Distinct()
            .Select(gameData.FindPassive)
            .Where(x => x is { CostsPoint: true })
            .Select(x => gameData.GetPassiveFor(x!, advice.Character.ClassName ?? advice.Guide.ClassName))
            .ToList();
    }

    private static bool Mentions(PassiveNode node, Regex word) => node.Stats.Any(x => word.IsMatch(x) && !AllowsExpression().IsMatch(x));

    private static bool IsDefence(string stat, string word) => DefenceExpression().Match(stat) is { Success: true } match && match.Groups[1].Value is var kinds && kinds.Contains(word, StringComparison.Ordinal) && !kinds.Contains("Armour, Evasion", StringComparison.Ordinal);

    private static bool IsOffHand(string itemClass) => itemClass is "Quivers" or "Foci" or "Tower Shields" or "Crest Shields" or "Targes" or "Bucklers";

    private static Regex Word(string words) => new($@"\b(?:{words})\b", RegexOptions.Compiled);

    /// <summary>"You can equip a Focus while wielding a Staff" allows something, it needs nothing.</summary>
    [GeneratedRegex(@"^You can |^Can |^Grants Skill|less bonuses|reduced bonuses")]
    private static partial Regex AllowsExpression();

    [GeneratedRegex(@"\bOne[ -]Handed\b")]
    private static partial Regex OneHandExpression();

    [GeneratedRegex(@"\bTwo[ -]Handed\b")]
    private static partial Regex TwoHandExpression();

    [GeneratedRegex(@"^\d+% (?:increased|more) (?:maximum )?((?:Armour|Evasion|Energy Shield)[A-Za-z, ]*)")]
    private static partial Regex DefenceExpression();

    [GeneratedRegex(@"^Grants Skill: (?!Level)")]
    private static partial Regex CommonSkillExpression();

    /// <summary>A bit of life or resistance from the base of an armour can come from anywhere.</summary>
    [GeneratedRegex(@"^[+(\d]")]
    private static partial Regex PlainStatExpression();
}
