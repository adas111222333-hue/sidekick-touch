using Sidekick.Builds.Advice;
using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// Writes down everything a stage of a build wants that can be bought.
/// </summary>
/// <param name="gameData">The gems, bases and uniques of the game.</param>
public sealed class ShoppingListBuilder(IBuildGameData gameData)
{
    private const int HighestUncutGem = 20;

    /// <summary>
    /// Guides only say "Ire" for what the shop sells as "Diluted Liquid Ire".
    /// </summary>
    private static readonly string[] Emotions =
    [
        "Diluted Liquid Ire", "Diluted Liquid Guilt", "Diluted Liquid Greed", "Liquid Paranoia", "Liquid Envy", "Liquid Disgust", "Liquid Despair", "Concentrated Liquid Fear",
        "Concentrated Liquid Suffering", "Concentrated Liquid Isolation", "Potent Liquid Contempt", "Potent Liquid Ferocity", "Potent Liquid Melancholy",
    ];

    /// <summary>
    /// Writes the list, in the order of the author as far as there is one.
    /// </summary>
    /// <param name="advice">The advice for the stage.</param>
    /// <param name="level">The level of the character, which can be lower than the one the advice is for.</param>
    public IReadOnlyList<ShoppingItem> Create(BuildAdvice advice, int level)
    {
        var wanted = advice.WantedItems.OrderBy(x => x.Place).ToList();

        // Of several choices for a slot, one is enough: the first that can be worn, unless the character has another one of them.
        var chosen = wanted.GroupBy(x => x.Slot is { } slot ? slot.ToString() : x.Id)
            .Select(x => (Item: x.FirstOrDefault(y => y.IsOwned) ?? x.FirstOrDefault(y => y.RequiredLevel <= advice.Character.Level) ?? x.First(), All: x.ToList()))
            .ToList();
        return
        [
            .. chosen.OrderBy(x => x.All[0].Place).Select(x => GetWanted(x.Item, x.All, level)),
            .. GetRunes(chosen.Select(x => x.Item), advice),
            .. GetEmotions(chosen.Select(x => x.Item), advice),
            .. GetUncutGems(advice),
        ];
    }

    private ShoppingItem GetWanted(WantedItem item, List<WantedItem> all, int level) => new()
    {
        Key = item.Id,
        Kind = item.Kind switch
        {
            WantedKind.Gem => ShoppingKind.Lineage,
            WantedKind.Jewel => ShoppingKind.Jewel,
            WantedKind.Flask or WantedKind.Charm => ShoppingKind.Flask,
            _ => ShoppingKind.Gear,
        },
        Name = GetName(item),
        BaseType = item.BaseType ?? gameData.FindUnique(item.IsUnique ? item.Name : null)?.BaseType,
        ItemClass = item.ItemClass ?? item.Equipped?.ItemClass,
        IsUnique = item.IsUnique,
        Slot = item.Slot,
        Count = item.Count,
        Place = item.Kind switch
        {
            WantedKind.Gem => item.ForSkill == null ? "Skill gem" : $"in {item.ForSkill}",
            WantedKind.Jewel => "Passive tree",
            _ => item.Slot?.GetName() ?? "",
        },
        Stats = item.Stats.Select(x => x.Text).ToList(),
        Alternatives = all.Where(x => x != item).Select(GetName).Distinct().Where(x => x != GetName(item)).ToList(),
        Note = item.Note,
        IsOwned = item.IsOwned,
        Step = item.ToStep(),
        Worn = item.Equipped?.Name,
        WornScore = item.Score,
        HasAuthorsPlace = item.HasAuthorsPlace,
        FromLevel = item.RequiredLevel > level ? item.RequiredLevel : null,
    };

    /// <summary>
    /// The name of a slot says more than the name of a class when any base will do, except for weapons.
    /// </summary>
    private static string GetName(WantedItem item) => item is { IsUnique: false, BaseType: null, Kind: WantedKind.Gear, Slot: { } slot } && !slot.IsWeapon()
        ? $"Any rare {slot.GetName().TrimEnd('1', '2', '3', ' ').ToLowerInvariant()}"
        : item.Name;

    private static IEnumerable<ShoppingItem> GetRunes(IEnumerable<WantedItem> wanted, BuildAdvice advice) => wanted
        .Where(x => x.Slot != null)
        .SelectMany(x => x.Runes.Where(y => !string.IsNullOrWhiteSpace(y.Name)).Select(y => (Slot: x.Slot!.Value, Rune: y, IsDone: x.IsOwned && IsTicked(advice, $"runes:{x.Slot}:"))))
        .GroupBy(x => x.Rune.Name.Trim(), StringComparer.OrdinalIgnoreCase)
        .Select(x =>
        {
            // Those that are in the worn items don't have to be bought again.
            var left = x.Where(y => !y.IsDone).ToList();
            var shown = left.Count > 0 ? left : x.ToList();
            return new ShoppingItem
            {
                Key = $"rune:{x.Key}",
                Kind = ShoppingKind.Rune,
                Name = x.Key,
                Count = shown.Sum(y => y.Rune.Count),
                Place = string.Join(", ", shown.Select(y => y.Slot.GetName()).Distinct()),
                IsOwned = left.Count == 0,
            };
        });

    private static IEnumerable<ShoppingItem> GetEmotions(IEnumerable<WantedItem> wanted, BuildAdvice advice) => wanted
        .Where(x => x.Anointment != null)
        .SelectMany(x => x.Emotions.Where(y => !string.IsNullOrWhiteSpace(y)).Select(y => (Emotion: Emotions.FirstOrDefault(z => z.EndsWith($" {y.Trim()}", StringComparison.OrdinalIgnoreCase)) ?? y.Trim(), Notable: x.Anointment!)))
        .GroupBy(x => x.Emotion, StringComparer.OrdinalIgnoreCase)
        .Select(x => new ShoppingItem
        {
            Key = $"emotion:{x.Key}",
            Kind = ShoppingKind.Emotion,
            Name = x.Key,
            Count = x.Count(),
            Place = $"to anoint {string.Join(", ", x.Select(y => y.Notable).Distinct())}",
            IsOwned = x.All(y => IsTicked(advice, $"anoint:{new string(y.Notable.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant()}")),
        });

    private static bool IsTicked(BuildAdvice advice, string step) => advice.Character.DoneSteps.Any(x => x.StartsWith(step, StringComparison.Ordinal));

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
