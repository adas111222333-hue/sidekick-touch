using System.Text.Json.Serialization;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A character with its numbers.
/// </summary>
/// <param name="Numbers">What it has.</param>
/// <param name="Skills">The skills with damage, the strongest first.</param>
/// <param name="Skill">The one whose damage counts, or null when there is none.</param>
/// <param name="IsOutdated">True when its passive tree is from an older version of the game, so the numbers are only rough.</param>
/// <param name="Other">The strongest skill of the other weapon set, which counts as well. Null when only one set does damage.</param>
public sealed record DamageProfile(CharacterNumbers Numbers, IReadOnlyList<EngineSkill> Skills, EngineSkill? Skill, bool IsOutdated, EngineSkill? Other = null)
{
    /// <summary>
    /// Says in one line what the damage is made of, like "Viper Strike in set II counts two thirds, Whirling Blades in set I one third". Null when only
    /// one skill counts.
    /// </summary>
    [JsonIgnore]
    public string? Shares => Skill == null || Other == null ? null : $"{Skill.Name} in set {GetSetName(Skill.Set)} counts two thirds, {Other.Name} in set {GetSetName(Other.Set)} one third.";

    /// <summary>
    /// Gets the number of a weapon set the way the game writes it.
    /// </summary>
    /// <param name="set">The set.</param>
    public static string GetSetName(int set) => set switch { 2 => "II", 3 => "III", _ => "I" };
}
