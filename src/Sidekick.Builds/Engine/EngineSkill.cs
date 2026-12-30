namespace Sidekick.Builds.Engine;

/// <summary>
/// A skill of the character that does damage.
/// </summary>
/// <param name="Index">Its number in Path of Building.</param>
/// <param name="Name">The name.</param>
/// <param name="Damage">Its damage per second, with the weapons and the passives of its weapon set.</param>
/// <param name="Set">The weapon set it is used with, 1 or 2. 0 when it does the same with every set.</param>
public sealed record EngineSkill(int Index, string Name, double Damage, int Set = 0)
{
    /// <summary>
    /// Gets a value indicating whether nobody would choose it: the plain attack of a weapon, or what an item does by itself.
    /// </summary>
    public bool IsGranted { get; init; }
}
