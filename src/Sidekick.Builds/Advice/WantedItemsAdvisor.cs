using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Lists everything a stage wants that comes from drops or shops, in the order to get it.
/// </summary>
internal sealed class WantedItemsAdvisor(IBuildGameData gameData)
{
    /// <summary>The usual order for guides without one: the weapon is most of the damage, and armour comes before what only helps a bit.</summary>
    private static readonly GearSlot[] UsualOrder =
    [
        GearSlot.Weapon1, GearSlot.Offhand1, GearSlot.Weapon2, GearSlot.Offhand2, GearSlot.Weapon3, GearSlot.Offhand3, GearSlot.BodyArmour, GearSlot.Boots, GearSlot.Helmet,
        GearSlot.Gloves, GearSlot.Amulet, GearSlot.Ring1, GearSlot.Ring2, GearSlot.Ring3, GearSlot.Belt, GearSlot.LifeFlask, GearSlot.ManaFlask, GearSlot.Charm1, GearSlot.Charm2, GearSlot.Charm3,
    ];

    /// <summary>Makes the list.</summary>
    /// <param name="facts">The character, with the stage.</param>
    /// <param name="skills">The skills of the stage.</param>
    public IReadOnlyList<WantedItem> GetItems(CharacterFacts facts, SkillsAdvice skills)
    {
        var stage = facts.Stage;
        var gear = stage.GearPriority.Concat(UsualOrder).Distinct().SelectMany(slot => stage.GetGear(slot).Select((x, index) => GetGear(x, index, facts))).ToList();

        // Flasks, charms, jewels and gems are cheap next to gear, so they only come first when the author says so.
        List<WantedItem> all =
        [
            .. gear.Where(x => x.HasAuthorsPlace || x.Kind == WantedKind.Gear),
            .. GetJewels(facts).OrderByDescending(x => x.IsUnique),
            .. GetGems(skills),
            .. gear.Where(x => !x.HasAuthorsPlace && x.Kind != WantedKind.Gear),
        ];
        return all.DistinctBy(x => x.Id).Select((x, index) => x with
        {
            Place = index + 1,
        }).ToList();
    }

    private WantedItem GetGear(StageItem wanted, int index, CharacterFacts facts)
    {
        var name = wanted.GetTitle();
        var id = StepIds.Item(wanted.Slot.ToString(), name);
        var worn = facts.Items.GetValueOrDefault(wanted.Slot);
        var (score, missing, _) = worn == null ? (null, wanted.Stats.Select(x => x.Text).ToList(), "") : GearAdvisor.Rate(wanted, worn, facts.Level);
        var unique = gameData.FindUnique(wanted.UniqueName);
        return new WantedItem
        {
            Id = id,
            HasAuthorsPlace = facts.Stage.GearPriority.Contains(wanted.Slot),
            Kind = wanted.Slot switch
            {
                GearSlot.LifeFlask or GearSlot.ManaFlask => WantedKind.Flask,
                GearSlot.Charm1 or GearSlot.Charm2 or GearSlot.Charm3 => WantedKind.Charm,
                _ => WantedKind.Gear,
            },
            Slot = wanted.Slot,
            Name = name,
            IsUnique = wanted.UniqueName != null,
            BaseType = wanted.BaseType,
            ItemClass = wanted.ItemClass ?? unique?.ItemClass ?? gameData.FindBase(wanted.BaseType)?.ItemClass,
            Stats = wanted.Stats,
            UniqueStats = wanted.UniqueStats,
            Runes = CountRunes(wanted.Runes),
            Anointment = wanted.Anointment,
            Emotions = wanted.Emotions,
            IsAlternative = index > 0,
            RequiredLevel = Math.Max(wanted.FromLevel ?? 1, unique?.Level ?? gameData.FindBase(wanted.BaseType)?.Level ?? 1),
            Note = wanted.Note,
            TradeUrl = wanted.TradeUrl,
            Equipped = worn,
            Score = score,
            Missing = missing,
            IsOwned = score >= GearAdvisor.GoodScore || facts.Character.DoneSteps.Contains(id),
        };
    }

    /// <summary>The same rune several times is one entry.</summary>
    /// <param name="runes">The names.</param>
    internal static IReadOnlyList<WantedRune> CountRunes(IReadOnlyList<string> runes) => runes.GroupBy(x => x).Select(x => new WantedRune(x.Key, x.Count())).ToList();

    private static IEnumerable<WantedItem> GetJewels(CharacterFacts facts)
    {
        var names = new Dictionary<string, int>();
        foreach (var same in facts.Stage.Jewels.GroupBy(x => (x.UniqueName, x.BaseType, Stats: string.Join('\n', x.Stats.Select(stat => stat.Text)))))
        {
            var jewel = same.First();
            var name = jewel.UniqueName ?? jewel.BaseType ?? "Jewel";

            // Two rubies with other stats need their own ids.
            var number = names[name] = names.GetValueOrDefault(name) + 1;
            var id = StepIds.Item(number == 1 ? "jewel" : $"jewel{number}", name);
            yield return new WantedItem
            {
                Id = id,
                Kind = WantedKind.Jewel,
                Name = name,
                IsUnique = jewel.UniqueName != null,
                BaseType = jewel.BaseType,
                ItemClass = "Jewels",
                Stats = jewel.Stats,
                Count = same.Count(),
                NodeId = same.Select(x => x.NodeId).FirstOrDefault(x => x != null),
                Note = same.Select(x => x.Note).FirstOrDefault(x => x != null),
                Missing = jewel.Stats.Select(x => x.Text).ToList(),
                IsOwned = facts.Character.DoneSteps.Contains(id),
            };
        }
    }

    private static IEnumerable<WantedItem> GetGems(SkillsAdvice skills)
    {
        foreach (var skill in skills.All)
        {
            var id = skill.Skill.GemId ?? skill.Skill.Name;
            if (skill.Gem != null && CanOnlyDrop(skill.Gem)) yield return Create(skill.Gem, StepIds.Gem(id), null, skill.State, skill.FromLevel, skill.Skill.Note);

            foreach (var support in skill.Supports.Where(x => x.Gem != null && CanOnlyDrop(x.Gem))) yield return Create(support.Gem!, StepIds.Support(id, support.Support.GemId ?? support.Support.Name), skill.Skill.Name, support.State, support.FromLevel, support.Support.Note);
        }

        static WantedItem Create(GemInfo gem, string id, string? skill, AdviceState state, int level, string? note) => new()
        {
            Id = id,
            Kind = WantedKind.Gem,
            Name = gem.Name,
            GemId = gem.Id,
            ItemClass = gem.Kind == GemKind.Support ? "Support Gems" : "Skill Gems",
            ForSkill = skill,
            RequiredLevel = level,
            Note = note,
            IsOwned = state == AdviceState.Done,
        };
    }

    /// <summary>Gems that an item or a passive grants can't be bought on their own.</summary>
    private static bool CanOnlyDrop(GemInfo gem) => gem is { UncutLevel: 0, Kind: not GemKind.Granted };
}
