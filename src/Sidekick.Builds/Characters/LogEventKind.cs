namespace Sidekick.Builds.Characters;

/// <summary>
/// What a line of the game's log says.
/// </summary>
internal enum LogEventKind
{
    /// <summary>A character reached a level. It can be someone else in the party.</summary>
    LevelUp,

    /// <summary>An area was made, with its id and level.</summary>
    Area,

    /// <summary>The name of the area that is shown, in the language of the game.</summary>
    AreaName,

    /// <summary>A passive was taken.</summary>
    PassiveTaken,

    /// <summary>A passive was given back.</summary>
    PassiveRefunded,

    /// <summary>Someone died.</summary>
    Death,

    /// <summary>Another player came or left, so that name isn't the player's own.</summary>
    OtherPlayer,

    /// <summary>The game talks to the login server: the player goes to the character list, or leaves it with maybe another character.</summary>
    Login,

    /// <summary>Another message of the game to the player, e.g. about a reward.</summary>
    Message,
}
