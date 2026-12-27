using Sidekick.Builds.Advice;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// Writes down everything a stage of a build wants that can be bought.
/// </summary>
/// <param name="gameData">The gems, bases and uniques of the game.</param>
public sealed class ShoppingListBuilder(IBuildGameData gameData)
{
    /// <summary>
    /// From this score on, an item is good enough for now. The Gear page draws the line at the same place.
    /// </summary>
    private const int GoodEnough = 70;

    private const int HighestUncutGem = 20;

    /// <summary>
    /// Writes the list, the most important of each kind first.
    /// </summary>
    /// <param name="advice">The advice for the stage.</param>
    public IReadOnlyList<ShoppingItem> Create(BuildAdvice advice) =>
    [
        .. GetGear(advice),
        .. GetLineage(advice),
        .. GetJewels(advice),
        .. GetRunes(advice),
        .. GetUncutGems(advice),
    ];

    private IEnumerable<ShoppingItem> GetGear(BuildAdvice advice)
    {
        var priority = advice.Stage.GearPriority.ToList();
        var behind = advice.Gear.FurthestBehind.ToList();
        var slots = advice.Gear.Slots.Where(x => x.Wanted.Count > 0)
            .OrderBy(x => x.Slot.IsFlaskOrCharm())
            .ThenBy(x => GetPlace(priority, x.Slot))
            .ThenBy(x => GetPlace(behind, x.Slot))
            .ThenBy(x => x.Slot);
        foreach (var slot in slots)
        {
            var level = advice.Character.Level;
            var wanted = slot.Wanted.FirstOrDefault(x => (x.FromLevel ?? 1) <= level) ?? slot.Wanted[0];
            var unique = gameData.FindUnique(wanted.UniqueName);
            var baseItem = gameData.FindBase(wanted.BaseType ?? unique?.BaseType);
            var from = Math.Max(wanted.FromLevel ?? 1, unique?.Level ?? (wanted.UniqueName == null ? baseItem?.Level : null) ?? 1);
            yield return new ShoppingItem
            {
                Key = $"gear:{slot.Slot}:{wanted.GetTitle()}",
                Kind = slot.Slot.IsFlaskOrCharm() ? ShoppingKind.Flask : ShoppingKind.Gear,
                Name = wanted.UniqueName ?? wanted.BaseType ?? (slot.Slot.IsWeapon() && wanted.ItemClass != null ? wanted.ItemClass : $"Any rare {slot.Slot.GetName().TrimEnd('1', '2', '3', ' ').ToLowerInvariant()}"),
                BaseType = wanted.BaseType ?? unique?.BaseType,
                ItemClass = wanted.ItemClass ?? unique?.ItemClass ?? baseItem?.ItemClass ?? slot.Equipped?.ItemClass,
                IsUnique = wanted.UniqueName != null,
                Slot = slot.Slot,
                Place = slot.Slot.GetName(),
                Stats = wanted.Stats.Select(x => x.Text).ToList(),
                Alternatives = slot.Wanted.Where(x => x != wanted).Select(x => x.GetTitle()).Where(x => x != wanted.GetTitle()).Distinct().ToList(),
                IsOwned = slot.Score >= GoodEnough,
                Worn = slot.Equipped?.Name,
                WornScore = slot.Score,
                FromLevel = from > level ? from : null,
            };
        }
    }

    private static int GetPlace(List<GearSlot> order, GearSlot slot) => order.IndexOf(slot) is var place and >= 0 ? place : int.MaxValue;

    private static IEnumerable<ShoppingItem> GetLineage(BuildAdvice advice) => advice.Skills.All
        .SelectMany(skill => skill.Supports.Where(x => x.Gem?.IsLineage == true).Select(support => (Skill: skill, Support: support)))

        // A character can only use one of each.
        .GroupBy(x => x.Support.Gem!.Id)
        .Select(x => new ShoppingItem
        {
            Key = $"gem:{x.Key}",
            Kind = ShoppingKind.Lineage,
            Name = x.First().Support.Gem!.Name,
            ItemClass = "Support Gems",
            Place = $"in {string.Join(", ", x.Select(y => y.Skill.Skill.Name).Distinct())}",
            IsOwned = x.Any(y => y.Support.State == AdviceState.Done),
            FromLevel = x.Min(y => y.Support.FromLevel) is var from && from > advice.Character.Level ? from : null,
        });

    private static IEnumerable<ShoppingItem> GetJewels(BuildAdvice advice) => advice.Stage.Jewels
        .GroupBy(x => $"{x.UniqueName ?? x.BaseType ?? "Jewel"}|{(x.UniqueName == null ? string.Join('|', x.Stats.Select(y => y.Text)) : null)}")
        .Select(x =>
        {
            var jewel = x.First();
            return new ShoppingItem
            {
                Key = $"jewel:{x.Key}",
                Kind = ShoppingKind.Jewel,
                Name = jewel.UniqueName ?? jewel.BaseType ?? "Jewel",
                BaseType = jewel.BaseType,
                ItemClass = "Jewels",
                IsUnique = jewel.UniqueName != null,
                Count = x.Count(),
                Place = "Passive tree",
                Stats = jewel.Stats.Select(y => y.Text).ToList(),
            };
        });

    private static IEnumerable<ShoppingItem> GetRunes(BuildAdvice advice) => advice.Gear.Slots
        .Where(x => x.Wanted.Count > 0)
        .Select(x => (x.Slot, Wanted: x.Wanted.FirstOrDefault(y => (y.FromLevel ?? 1) <= advice.Character.Level) ?? x.Wanted[0]))
        .SelectMany(x => x.Wanted.Runes.Where(y => !string.IsNullOrWhiteSpace(y)).Select(rune => (x.Slot, Rune: rune.Trim())))
        .GroupBy(x => x.Rune, StringComparer.OrdinalIgnoreCase)
        .Select(x => new ShoppingItem
        {
            Key = $"rune:{x.Key}",
            Kind = ShoppingKind.Rune,
            Name = x.Key,
            Count = x.Count(),
            Place = string.Join(", ", x.Select(y => y.Slot.GetName()).Distinct()),
        });

    /// <summary>
    /// The uncut gems for all skills and supports that are missing, or that could have a higher level by now. The same ones are counted together.
    /// </summary>
    private static IEnumerable<ShoppingItem> GetUncutGems(BuildAdvice advice)
    {
        var needs = new List<(string Name, int Level, string For)>();
        foreach (var skill in advice.Skills.All.Where(x => x.Gem != null))
        {
            var gem = skill.Gem!;
            if (gem.UncutGem is UncutGemKind.Skill or UncutGemKind.Spirit)
            {
                var level = Math.Clamp(Math.Max(skill.UsableGemLevel, gem.UncutLevel), 1, HighestUncutGem);
                if (skill.State != AdviceState.Done || skill.GemLevel < level && skill.UsableGemLevel >= level)
                {
                    needs.Add((gem.UncutGem == UncutGemKind.Skill ? "Uncut Skill Gem" : "Uncut Spirit Gem", level, gem.Name));
                }
            }

            needs.AddRange(skill.Supports
                .Where(x => x is { Gem: { UncutGem: UncutGemKind.Support, IsLineage: false }, State: not AdviceState.Done })
                .Select(x => ("Uncut Support Gem", Math.Max(1, x.Gem!.UncutLevel), x.Gem.Name)));
        }

        return needs.GroupBy(x => (x.Name, x.Level)).OrderBy(x => x.Key.Name).ThenByDescending(x => x.Key.Level).Select(x => new ShoppingItem
        {
            // How many of them are missing changes with every gem, so this one can't be ticked for good.
            Key = $"uncut:{x.Key.Name}:{x.Key.Level}:{x.Count()}",
            Kind = ShoppingKind.Uncut,
            Name = $"{x.Key.Name} (Level {x.Key.Level})",
            Count = x.Count(),
            Place = $"for {string.Join(", ", x.Select(y => y.For).Distinct().Take(4))}{(x.Select(y => y.For).Distinct().Count() > 4 ? " and more" : "")}",
        });
    }
}
