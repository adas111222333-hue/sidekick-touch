namespace Sidekick.Builds.Engine;

/// <summary>
/// The answer after a planned character put on its gear.
/// </summary>
internal sealed record WearAnswer : EngineAnswer
{
    /// <summary>The numbers of the character.</summary>
    public CharacterNumbers Numbers { get; init; } = new();

    /// <summary>All skills with damage, or null when nobody asked for them.</summary>
    public IReadOnlyList<EngineSkill>? Skills { get; init; }

    /// <summary>The number of the skill that counts.</summary>
    public int Skill { get; init; }

    /// <summary>The weapon set it is used with.</summary>
    public int Set { get; init; }

    /// <summary>The number of the skill of the other weapon set, or 0.</summary>
    public int Other { get; init; }

    /// <summary>The slots whose item can't be worn.</summary>
    public IReadOnlyList<string> Left { get; init; } = [];
}
