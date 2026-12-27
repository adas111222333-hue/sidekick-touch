namespace Sidekick.Builds.Engine;

/// <summary>
/// A skill of the character that does damage.
/// </summary>
/// <param name="Index">Its number in Path of Building.</param>
/// <param name="Name">The name.</param>
/// <param name="Damage">Its damage per second.</param>
public sealed record EngineSkill(int Index, string Name, double Damage);
