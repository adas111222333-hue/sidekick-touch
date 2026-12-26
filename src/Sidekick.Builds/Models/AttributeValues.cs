namespace Sidekick.Builds.Models;

/// <summary>
/// An amount of strength, dexterity and intelligence: a requirement, or what the character has.
/// </summary>
/// <param name="Strength">Strength.</param>
/// <param name="Dexterity">Dexterity.</param>
/// <param name="Intelligence">Intelligence.</param>
public readonly record struct AttributeValues(int Strength, int Dexterity, int Intelligence)
{
    /// <summary>True when all three are zero.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsZero => Strength == 0 && Dexterity == 0 && Intelligence == 0;

    /// <summary>The higher value of both for each attribute. Requirements don't add up, the highest one counts.</summary>
    /// <param name="other">The other values.</param>
    public AttributeValues Max(AttributeValues other) => new(Math.Max(Strength, other.Strength), Math.Max(Dexterity, other.Dexterity), Math.Max(Intelligence, other.Intelligence));

    /// <summary>Both added up.</summary>
    /// <param name="other">The other values.</param>
    public AttributeValues Add(AttributeValues other) => new(Strength + other.Strength, Dexterity + other.Dexterity, Intelligence + other.Intelligence);

    /// <summary>What is still missing to reach the needed values, never below zero.</summary>
    /// <param name="needed">The needed values.</param>
    public AttributeValues MissingFor(AttributeValues needed) => new(Math.Max(0, needed.Strength - Strength), Math.Max(0, needed.Dexterity - Dexterity), Math.Max(0, needed.Intelligence - Intelligence));

    /// <summary>Text such as "45 Str, 12 Int", without the zeros.</summary>
    public override string ToString() => string.Join(", ", new[] { (Strength, "Str"), (Dexterity, "Dex"), (Intelligence, "Int") }.Where(x => x.Item1 != 0).Select(x => $"{x.Item1} {x.Item2}"));
}
