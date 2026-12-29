using System.Globalization;
using Blazicons;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Builds;

/// <summary>
/// The icons and colors that mean the same thing everywhere on the build pages.
/// </summary>
public static class BuildStyles
{
    /// <summary>
    /// Gets the icon and the color classes of a kind of step.
    /// </summary>
    public static (SvgIcon Icon, string Color) GetStep(StepKind kind) => kind switch
    {
        StepKind.SkillGem => (Lucide.Gem, "bg-sky-900 text-sky-200"),
        StepKind.GemUpgrade => (Lucide.CircleArrowUp, "bg-sky-900 text-sky-200"),
        StepKind.SupportGem => (Lucide.Link, "bg-cyan-900 text-cyan-200"),
        StepKind.SpiritGem or StepKind.Spirit => (Lucide.Flame, "bg-violet-900 text-violet-200"),
        StepKind.Passive => (Lucide.Sparkles, "bg-amber-900 text-amber-200"),
        StepKind.WeaponSetPassive => (Lucide.Swords, "bg-orange-900 text-orange-200"),
        StepKind.AscendancyPassive or StepKind.AscendancyTrial => (Lucide.Crown, "bg-yellow-800 text-yellow-100"),
        StepKind.CampaignReward => (Lucide.Gift, "bg-emerald-900 text-emerald-200"),
        StepKind.Attributes => (Lucide.Dumbbell, "bg-rose-900 text-rose-200"),
        StepKind.Gear => (Lucide.Shirt, "bg-stone-700 text-stone-100"),
        StepKind.Resistance => (Lucide.Shield, "bg-red-900 text-red-200"),
        StepKind.Runes => (Lucide.Hexagon, "bg-indigo-900 text-indigo-200"),
        StepKind.Anoint => (Lucide.Droplets, "bg-amber-900 text-amber-200"),
        StepKind.Stage => (Lucide.Flag, "bg-fuchsia-900 text-fuchsia-200"),
        StepKind.WrongSet => (Lucide.TriangleExclamationPoint, "bg-red-900 text-red-200"),
        StepKind.SkillSets => (Lucide.Swords, "bg-orange-900 text-orange-200"),
        StepKind.AreaLevel => (Lucide.MapPin, "bg-lime-900 text-lime-200"),
        _ => (Lucide.Lightbulb, "bg-stone-700 text-stone-100"),
    };

    /// <summary>
    /// Gets the tab that shows more about a kind of step.
    /// </summary>
    public static string GetTab(StepKind kind) => kind switch
    {
        StepKind.SkillGem or StepKind.GemUpgrade or StepKind.SupportGem or StepKind.SpiritGem or StepKind.Spirit or StepKind.Attributes or StepKind.SkillSets => "gems",
        StepKind.Passive or StepKind.WeaponSetPassive or StepKind.AscendancyPassive or StepKind.WrongSet => "tree",
        StepKind.Gear or StepKind.Resistance or StepKind.Runes or StepKind.Anoint => "gear",
        StepKind.Stage => "guide",
        StepKind.CampaignReward or StepKind.AscendancyTrial or StepKind.AreaLevel => "campaign",
        _ => "next",
    };

    /// <summary>
    /// Gets the address of the page that shows more about a step, at the passive, gem or slot it is about.
    /// </summary>
    public static string GetPage(NextStep step)
    {
        var target = GetTab(step.Kind) switch
        {
            "tree" when step.NodeIds.Count > 0 => step.NodeIds[^1].ToString(CultureInfo.InvariantCulture),
            "gems" when step.GemId != null => step.Id,
            "gear" when step.Slot != null => step.Slot.ToString(),
            "guide" => step.StageId,
            _ => null,
        };
        return GetTab(step.Kind) switch
        {
            "next" => "/now",
            "gear" => target == null ? "/gear" : $"/gear/wear/{target}",
            var tab => $"/build/{tab}{(target == null ? string.Empty : $"/{Uri.EscapeDataString(target)}")}",
        };
    }

    /// <summary>
    /// Gets the color classes of a verdict about an item.
    /// </summary>
    public static string GetVerdict(VerdictKind kind) => kind switch
    {
        VerdictKind.Perfect => "bg-emerald-800 border-emerald-500 text-white",
        VerdictKind.Good => "bg-emerald-950 border-emerald-700 text-emerald-100",
        VerdictKind.Usable => "bg-amber-950 border-amber-700 text-amber-100",
        _ => "bg-stone-800 border-stone-600 text-stone-300",
    };

    /// <summary>
    /// Gets the short name of weapon sets, or null when a skill works with all of them.
    /// </summary>
    public static string? GetSetName(WeaponSets sets) => sets switch
    {
        WeaponSets.Set1 => "Set I",
        WeaponSets.Set2 => "Set II",
        WeaponSets.Set3 => "Set III",
        WeaponSets.Both => "Both sets",
        _ => null,
    };

    /// <summary>
    /// Gets the weapon set of a passive, which has 0 when it counts for all of them.
    /// </summary>
    public static WeaponSets GetSets(int weaponSet) => weaponSet switch
    {
        1 => WeaponSets.Set1,
        2 => WeaponSets.Set2,
        3 => WeaponSets.Set3,
        _ => WeaponSets.None,
    };

    /// <summary>
    /// Gets the icon of a gear slot, for items without a picture.
    /// </summary>
    public static SvgIcon GetSlotIcon(GearSlot slot) => slot switch
    {
        GearSlot.Weapon1 or GearSlot.Weapon2 or GearSlot.Weapon3 => Lucide.Sword,
        GearSlot.Offhand1 or GearSlot.Offhand2 or GearSlot.Offhand3 => Lucide.Shield,
        GearSlot.Helmet => Lucide.HardHat,
        GearSlot.Gloves => Lucide.Hand,
        GearSlot.Boots => Lucide.Footprints,
        GearSlot.Ring1 or GearSlot.Ring2 or GearSlot.Ring3 or GearSlot.Amulet => Lucide.Gem,
        GearSlot.LifeFlask or GearSlot.ManaFlask => Lucide.FlaskRound,
        _ => Lucide.Shirt,
    };

    /// <summary>
    /// Gets the color classes of a weapon set. The tree uses the same colors.
    /// </summary>
    public static string GetSetColor(WeaponSets sets) => sets switch
    {
        WeaponSets.Set1 => "bg-red-900 text-red-100",
        WeaponSets.Set2 => "bg-emerald-900 text-emerald-100",
        WeaponSets.Set3 => "bg-blue-900 text-blue-100",
        _ => "bg-stone-700 text-stone-200",
    };
}
