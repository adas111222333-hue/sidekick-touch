using System.Globalization;
using System.Text.RegularExpressions;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Items;

/// <summary>
/// Says what a gem is good for: a cut one, or an uncut one that can become many.
/// </summary>
internal sealed partial class GemAdvisor(BuildGameData gameData)
{
    private const int MaximumNames = 3;

    /// <summary>Judges a gem.</summary>
    /// <param name="item">The item.</param>
    /// <param name="stage">The current stage.</param>
    /// <param name="later">The stages after it.</param>
    /// <param name="character">The character.</param>
    /// <returns>The verdict, or null when the item is no gem.</returns>
    public ItemVerdict? Evaluate(CopiedItem item, BuildStage stage, IReadOnlyList<BuildStage> later, CharacterState character)
    {
        var uncut = item.ItemClass switch
        {
            "Uncut Skill Gems" => UncutGemKind.Skill,
            "Uncut Spirit Gems" => UncutGemKind.Spirit,
            "Uncut Support Gems" => UncutGemKind.Support,
            _ => UncutGemKind.None,
        };
        if (uncut != UncutGemKind.None) return EvaluateUncut(item, uncut, stage, later, character);

        return item.Rarity == "Gem" ? EvaluateCut(item, stage, later) : null;
    }

    private ItemVerdict EvaluateCut(CopiedItem item, BuildStage stage, IReadOnlyList<BuildStage> later)
    {
        if (GetUse(item.Name, stage) is { } use)
        {
            return new ItemVerdict
            {
                Kind = VerdictKind.Perfect,
                Item = item,
                Summary = use,
            };
        }

        var laterStage = later.FirstOrDefault(x => GetUse(item.Name, x) != null);
        return new ItemVerdict
        {
            Kind = laterStage != null ? VerdictKind.Usable : VerdictKind.NotForBuild,
            Item = item,
            Summary = laterStage != null ? "Not now, but your build needs it later" : $"{item.Name} isn't in your build",
            KeepForLater = laterStage == null ? null : $"{laterStage.Name}: {GetUse(item.Name, laterStage)}",
        };
    }

    private string? GetUse(string name, BuildStage stage)
    {
        var key = NameKey.Of(name);
        if (stage.Skills.FirstOrDefault(x => NameKey.Of(x.Name) == key) is { } skill)
        {
            return skill.WeaponSets switch
            {
                WeaponSets.Set1 => $"{skill.Name} is in your build, for weapon set I",
                WeaponSets.Set2 => $"{skill.Name} is in your build, for weapon set II",
                WeaponSets.Set3 => $"{skill.Name} is in your build, for weapon set III",
                _ => $"{skill.Name} is in your build",
            };
        }

        var supported = stage.Skills.Where(x => x.Supports.Any(support => NameKey.Of(support.Name) == key)).Select(x => x.Name).Distinct().ToList();
        if (supported.Count > 0) return $"Put it into {string.Join(" or ", supported)}";

        // Many supports come in versions, like "Pierce I" and "Pierce II". Another one than the guide's helps too.
        if (gameData.FindGem(name) is not { Kind: GemKind.Support, Family: { } family }) return null;

        foreach (var other in stage.Skills)
        {
            if (other.Supports.Select(x => gameData.FindGem(x.GemId ?? x.Name)).FirstOrDefault(x => x?.Family == family) is { } wanted) return $"Put it into {other.Name}, it is another version of {wanted.Name}";
        }

        return null;
    }

    private ItemVerdict EvaluateUncut(CopiedItem item, UncutGemKind kind, BuildStage stage, IReadOnlyList<BuildStage> later, CharacterState character)
    {
        var level = NumberExpression().Match(item.Name) is { Success: true } match ? int.Parse(match.Value, CultureInfo.InvariantCulture) : 0;
        var missing = GetGems(stage).Where(CanCut).Where(x => !character.Gems.ContainsKey(x.Id)).ToList();
        var ready = missing.Where(x => gameData.GetFirstLevel(x) <= character.Level).ToList();
        if (ready.Count > 0) return Create(VerdictKind.Perfect, $"Cut {GetNames(ready)} from it");

        // Supports have no level to raise, so there is nothing else to do with their uncut gems.
        if (kind != UncutGemKind.Support && FindUpgrade() is { } upgrade)
        {
            var usable = gameData.GetUsableGemLevel(upgrade.Gem, character.Level);
            var verdict = Create(VerdictKind.Good, upgrade.Level > 0 ? $"Raise {upgrade.Gem.Name} from level {upgrade.Level} to {level} with it" : $"Raise {upgrade.Gem.Name} to level {level} with it");
            return usable >= level ? verdict : verdict with
            {
                Kind = VerdictKind.Usable,
                Problems = [$"You can use gem level {level} from character level {gameData.GetRequiredLevel(upgrade.Gem, level)}"],
            };
        }

        if (missing.Count > 0) return Create(VerdictKind.Usable, "Keep it for a gem you need soon") with { KeepForLater = $"{missing[0].Name} from level {gameData.GetFirstLevel(missing[0])}" };

        var laterStage = later.FirstOrDefault(x => GetGems(x).Any(gem => CanCut(gem) && !character.Gems.ContainsKey(gem.Id)));
        return laterStage == null
            ? Create(VerdictKind.NotForBuild, "You have all gems of your build that can be cut from it")
            : Create(VerdictKind.Usable, "Keep it for later") with { KeepForLater = $"{laterStage.Name}: {GetNames(GetGems(laterStage).Where(x => CanCut(x) && !character.Gems.ContainsKey(x.Id)).ToList())}" };

        bool CanCut(GemInfo gem) => gem.UncutGem == kind && gem.UncutLevel <= level;

        ItemVerdict Create(VerdictKind verdictKind, string summary) => new()
        {
            Kind = verdictKind,
            Item = item,
            Summary = summary,
        };

        // The most important skill whose gem has a lower level than this one.
        (GemInfo Gem, int Level)? FindUpgrade() => GetGems(stage).Where(x => CanCut(x) && character.Gems.TryGetValue(x.Id, out var owned) && owned < level).Select(x => ((GemInfo, int)?)(x, character.Gems[x.Id])).FirstOrDefault();
    }

    /// <summary>All gems of a stage, a skill first and then its supports.</summary>
    private IEnumerable<GemInfo> GetGems(BuildStage stage) => stage.Skills
        .SelectMany(x => x.Supports.Select(support => support.GemId ?? support.Name).Prepend(x.GemId ?? x.Name))
        .Select(gameData.FindGem)
        .OfType<GemInfo>()
        .DistinctBy(x => x.Id);

    private static string GetNames(IReadOnlyList<GemInfo> gems) => string.Join(" or ", gems.Take(MaximumNames).Select(x => x.Name));

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberExpression();
}
