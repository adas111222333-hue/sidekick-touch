namespace Sidekick.Builds.Engine;

/// <summary>
/// The answer after a character was loaded or another skill was chosen.
/// </summary>
internal sealed record LoadAnswer : EngineAnswer
{
    /// <summary>The numbers of the character.</summary>
    public CharacterNumbers Numbers { get; init; } = new();

    /// <summary>All skills with damage.</summary>
    public IReadOnlyList<EngineSkill>? Skills { get; init; }

    /// <summary>The number of the skill that counts.</summary>
    public int Skill { get; init; }

    /// <summary>The weapon set it is used with.</summary>
    public int Set { get; init; }

    /// <summary>The number of the skill of the other weapon set, or 0.</summary>
    public int Other { get; init; }

    /// <summary>True when the passive tree of the code is from an older version of the game.</summary>
    public bool IsOutdated { get; init; }
}
