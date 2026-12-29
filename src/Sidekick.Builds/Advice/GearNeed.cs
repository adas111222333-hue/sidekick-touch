using System.Text.RegularExpressions;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// What an item for a slot must have, or a part of the build stops working. Good stats can't make up for it.
/// </summary>
public sealed partial record GearNeed
{
    /// <summary>The slot.</summary>
    public required GearSlot Slot { get; init; }

    /// <summary>The item class, e.g. "Daggers". Null when any will do or it isn't known.</summary>
    public string? ItemClass { get; init; }

    /// <summary>How many passives of the build only work with this class.</summary>
    public int Passives { get; init; }

    /// <summary>The skills of the build that only work with this class.</summary>
    public IReadOnlyList<string> Skills { get; init; } = [];

    /// <summary>The base type of the guide, when it has something other bases of the class don't have.</summary>
    public string? BaseType { get; init; }

    /// <summary>The level of <see cref="BaseType"/> when the character can't wear it yet, or null.</summary>
    public int? BaseFromLevel { get; init; }

    /// <summary>The stats that come with the base type, e.g. "Ambushing Strikes are Lunaris Boosted". Other bases can have them as well.</summary>
    public IReadOnlyList<string> BaseStats { get; init; } = [];

    /// <summary>True when the guide says nothing and <see cref="BaseType"/> is what the character wears.</summary>
    public bool IsBaseWorn { get; init; }

    /// <summary>What the armour must protect with.</summary>
    public Defences Defences { get; init; }

    /// <summary>True when it must have all of <see cref="Defences"/>, because the guide names such a base. Else one of them is enough.</summary>
    public bool NeedsAllDefences { get; init; }

    /// <summary>How many passives make these defences better.</summary>
    public int DefencePassives { get; init; }

    /// <summary>The spirit the item must have, because the worn one gives it and skills use it.</summary>
    public int Spirit { get; init; }

    /// <summary>The persistent skills that share the spirit.</summary>
    public IReadOnlyList<string> SpiritSkills { get; init; } = [];

    /// <summary>The attributes the item must have, because the worn one gives them and gems or gear need them.</summary>
    public AttributeValues Attributes { get; init; }

    /// <summary>Whether there is anything to look for besides the class.</summary>
    /// <param name="kind">What.</param>
    public bool Has(GearNeedKind kind) => kind switch
    {
        GearNeedKind.Base => BaseStats.Count > 0,
        GearNeedKind.Defence => Defences != Defences.None,
        GearNeedKind.Spirit => Spirit > 0,
        _ => false,
    };

    /// <summary>What has to be there, short enough for a button.</summary>
    /// <param name="kind">What.</param>
    public string GetText(GearNeedKind kind) => kind switch
    {
        GearNeedKind.Base => string.Join(", ", BaseStats.Select(x => LevelExpression().Replace(x, "Grants Skill: "))),
        GearNeedKind.Defence => GetDefences(Defences, NeedsAllDefences ? " and " : " or "),
        GearNeedKind.Spirit => $"{Spirit}+ spirit",
        _ => "",
    };

    /// <summary>Why it has to be there, or null.</summary>
    /// <param name="kind">What.</param>
    public string? GetReason(GearNeedKind kind) => kind switch
    {
        GearNeedKind.Base => IsBaseWorn ? $"your {BaseType} has it" : $"it comes with the {BaseType} of your build{(BaseFromLevel is { } level ? $", from level {level}" : "")}",
        GearNeedKind.Defence when DefencePassives > 0 => $"{DefencePassives} passives make it better",
        GearNeedKind.Defence => "the guide wears it",
        GearNeedKind.Spirit => $"for {Shorten(SpiritSkills)}",
        _ => null,
    };

    /// <summary>What only works with the class, e.g. "14 passives and Blade Vortex", or null.</summary>
    public string? ClassReason => (Passives, Skills.Count) switch
    {
        (0, 0) => null,
        (0, _) => Shorten(Skills),
        (_, 0) => Count(Passives),
        _ => $"{Count(Passives)} and {Shorten(Skills)}",
    };

    /// <summary>Why an item breaks the build, or null when it doesn't.</summary>
    /// <param name="item">The item.</param>
    /// <param name="ignored">What the player can do without.</param>
    public string? GetMisfit(CopiedItem item, IReadOnlyCollection<GearNeedKind>? ignored = null)
    {
        if (ItemClass != null && !string.Equals(ItemClass, item.ItemClass, StringComparison.OrdinalIgnoreCase))
        {
            return $"Your build needs {ItemClass.ToLowerInvariant()} here{(ClassReason is { } reason ? $", for {reason}" : "")}";
        }

        if (IsWanted(GearNeedKind.Base) && !HasBaseStats(item)) return $"It lacks \"{GetText(GearNeedKind.Base)}\", {GetReason(GearNeedKind.Base)}";
        if (IsWanted(GearNeedKind.Defence) && !HasDefences(item)) return $"Your build needs {GetText(GearNeedKind.Defence)} here, {GetReason(GearNeedKind.Defence)}";
        if (IsWanted(GearNeedKind.Spirit) && item.Numbers.Spirit < Spirit) return $"You need {Spirit} spirit from this slot {GetReason(GearNeedKind.Spirit)}, this has {(item.Numbers.Spirit == 0 ? "none" : item.Numbers.Spirit)}";

        return null;

        bool IsWanted(GearNeedKind kind) => Has(kind) && ignored?.Contains(kind) != true;
    }

    /// <summary>What to get somewhere else first, or null. Attributes are on many items, so this alone doesn't make an item bad.</summary>
    /// <param name="item">The item.</param>
    public string? GetWarning(CopiedItem item) => item.Numbers.Attributes.MissingFor(Attributes) is { IsZero: false } missing ? $"You would be {missing} short for your gems or gear" : null;

    /// <summary>The name of some defences.</summary>
    /// <param name="defences">The defences.</param>
    /// <param name="separator">What is between them.</param>
    public static string GetDefences(Defences defences, string separator) => string.Join(separator, new[] { (Defences.Armour, "armour"), (Defences.Evasion, "evasion"), (Defences.EnergyShield, "energy shield") }.Where(x => defences.HasFlag(x.Item1)).Select(x => x.Item2));

    /// <summary>What an item protects with.</summary>
    /// <param name="item">The item, or null.</param>
    public static Defences GetDefences(CopiedItem? item) => item?.Numbers is not { } numbers
        ? Defences.None
        : (numbers.Armour > 0 ? Defences.Armour : 0) | (numbers.Evasion > 0 ? Defences.Evasion : 0) | (numbers.EnergyShield > 0 ? Defences.EnergyShield : 0);

    private bool HasBaseStats(CopiedItem item)
    {
        var lines = item.Stats.Select(Open).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // The skill of a weapon isn't one of its stats for the reader.
        foreach (var line in item.Text.Split('\n').Where(x => x.StartsWith("Grants Skill", StringComparison.Ordinal))) lines.Add(Open(line));

        return NameKey.Of(item.BaseType) == NameKey.Of(BaseType) || BaseStats.All(x => lines.Contains(Open(x)));
    }

    private bool HasDefences(CopiedItem item)
    {
        var own = GetDefences(item);

        // Without any of them the text was cut short, or it is one of the few bases without defences.
        return own == Defences.None || (NeedsAllDefences ? (own & Defences) == Defences : (own & Defences) != Defences.None);
    }

    private static string Open(string text) => ItemTextExpression().Replace(NumberExpression().Replace(text, "#"), "").Trim();

    private static string Count(int passives) => passives == 1 ? "1 passive" : $"{passives} passives";

    private static string Shorten(IReadOnlyList<string> names) => names.Count > 2 ? $"{names[0]} and {names.Count - 1} more skills" : string.Join(" and ", names);

    [GeneratedRegex(@"^Grants Skill: Level (\([\d-]+\)|\d+) ")]
    private static partial Regex LevelExpression();

    [GeneratedRegex(@"[+-]?(\([\d.]+\s*[-–]\s*[\d.]+\)|\d+(\.\d+)?)")]
    private static partial Regex NumberExpression();

    [GeneratedRegex(@"\s*\((implicit|rune|enchant)\)\s*$")]
    private static partial Regex ItemTextExpression();
}
