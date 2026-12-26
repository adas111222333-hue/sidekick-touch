namespace Sidekick.Builds.Characters;

/// <summary>
/// What made a character change. More than one can be set.
/// </summary>
[Flags]
public enum CharacterChange
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>Another character is played now.</summary>
    Selected = 1,

    /// <summary>The level went up, or was set by hand.</summary>
    Level = 2,

    /// <summary>It entered another area.</summary>
    Area = 4,

    /// <summary>Passives were taken or given back.</summary>
    Passives = 8,

    /// <summary>A campaign reward was received or ticked.</summary>
    Rewards = 16,

    /// <summary>It died.</summary>
    Death = 32,

    /// <summary>Gear, ticks, the guide or anything else the player set.</summary>
    Other = 64,
}
