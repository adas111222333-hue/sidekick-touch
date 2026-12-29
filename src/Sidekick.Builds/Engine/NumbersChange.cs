namespace Sidekick.Builds.Engine;

/// <summary>
/// What something changes about a character.
/// </summary>
/// <param name="Before">What the character has now.</param>
/// <param name="After">What it would have.</param>
public sealed record NumbersChange(CharacterNumbers Before, CharacterNumbers After)
{
    /// <summary>
    /// Smaller changes are nothing a player notices.
    /// </summary>
    private const double SmallPercent = 0.5;

    /// <summary>
    /// Damage and toughness can't make up for each other without an end.
    /// </summary>
    private const double MostPercent = 100;

    /// <summary>
    /// How much more damage in percent, with the skills of both weapon sets. Null when the damage isn't known.
    /// </summary>
    public double? Damage => Before.Damage <= 0 ? null : OtherDamage is { } other ? 100 * ((Math.Pow(1 + (MainDamage!.Value / 100), CharacterNumbers.MainShare) * Math.Pow(1 + (other / 100), 1 - CharacterNumbers.MainShare)) - 1) : MainDamage;

    /// <summary>
    /// How much more damage the skill that counts does, in percent.
    /// </summary>
    public double? MainDamage => Before.Damage > 0 ? GetPercent(Before.Damage, After.Damage) : null;

    /// <summary>
    /// The same for the skill of the other weapon set. Null when only one set does damage.
    /// </summary>
    public double? OtherDamage => Before.OtherDamage is > 0 and var before && After.OtherDamage is { } after ? GetPercent(before, after) : null;

    /// <summary>How much more damage it takes to kill the character, in percent.</summary>
    public double Toughness => GetPercent(Before.HitPool, After.HitPool);

    /// <summary>True when nothing changes that a player would notice.</summary>
    public bool IsNothing => Math.Abs(Damage ?? 0) < SmallPercent && Math.Abs(Toughness) < SmallPercent && GetDetails().Count == 0;

    /// <summary>One number to compare changes: damage and toughness together, each as important as the other.</summary>
    public double Worth => Math.Min(Damage ?? 0, MostPercent) + Math.Min(Toughness, MostPercent);

    /// <summary>True when it is better all in all, false when it is worse, null when it makes no big difference.</summary>
    public bool? IsBetter => Worth switch
    {
        > 1 => true,
        < -1 => false,
        _ => null,
    };

    /// <summary>The two most important numbers in a few words, like "+12% damage, -3% toughness".</summary>
    public string Summary => Damage is { } damage ? $"{damage:+0;-0;+0}% damage, {Toughness:+0;-0;+0}% toughness" : $"{Toughness:+0;-0;+0}% toughness";

    /// <summary>
    /// Like <see cref="Summary"/>, but without what stays the same.
    /// </summary>
    public string ShortSummary => string.Join(", ", new[] { Damage is { } damage && Math.Abs(damage) >= 0.5 ? $"{damage:+0;-0}% damage" : null, Math.Abs(Toughness) >= 0.5 ? $"{Toughness:+0;-0}% toughness" : null }.OfType<string>());

    /// <summary>
    /// The other changes, the most important first, like "+94 life".
    /// </summary>
    public IReadOnlyList<(string Text, bool IsGood)> GetDetails()
    {
        var result = new List<(string, bool)>();
        Add(After.Life - Before.Life, 5, "life");
        Add(After.EnergyShield - Before.EnergyShield, 5, "energy shield");
        Add(After.Fire - Before.Fire, 1, "% fire res");
        Add(After.Cold - Before.Cold, 1, "% cold res");
        Add(After.Lightning - Before.Lightning, 1, "% lightning res");
        Add(After.Chaos - Before.Chaos, 1, "% chaos res");
        Add(100 * (After.Movement - Before.Movement), 1, "% speed");
        Add(After.Spirit - Before.Spirit, 1, "spirit");
        Add(After.Mana - Before.Mana, 15, "mana");
        return result;

        void Add(double change, double least, string name)
        {
            if (Math.Abs(change) >= least) result.Add(($"{change:+#,0;-#,0}{(name.StartsWith('%') ? "" : " ")}{name}", change > 0));
        }
    }

    /// <summary>
    /// What would stop working, like "Needs 12 more strength".
    /// </summary>
    public IReadOnlyList<string> GetProblems()
    {
        var result = new List<string>();
        Add(Before.Strength, After.Strength, "strength");
        Add(Before.Dexterity, After.Dexterity, "dexterity");
        Add(Before.Intelligence, After.Intelligence, "intelligence");
        if (After.FreeSpirit < 0 && After.FreeSpirit < Before.FreeSpirit) result.Add($"{-After.FreeSpirit:0} spirit too little for your skills");
        return result;

        void Add(double before, double after, string name)
        {
            if (after > before && after >= 1) result.Add($"Needs {after:0} more {name}");
        }
    }

    private static double GetPercent(double before, double after) => before <= 0 ? 0 : 100 * (after - before) / before;
}
