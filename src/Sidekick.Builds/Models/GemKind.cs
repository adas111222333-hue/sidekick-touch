namespace Sidekick.Builds.Models;

/// <summary>
/// What a gem is, seen from what the player has to do with it.
/// </summary>
public enum GemKind
{
    /// <summary>A skill that is used, cut from an Uncut Skill Gem.</summary>
    Active,

    /// <summary>A support gem, cut from an Uncut Support Gem.</summary>
    Support,

    /// <summary>A persistent skill that reserves spirit. Most are cut from an Uncut Spirit Gem, persistent minions from an Uncut Skill Gem.</summary>
    Spirit,

    /// <summary>A meta gem that holds other skill gems (e.g. Cast on Critical). Most of them also reserve spirit.</summary>
    Meta,

    /// <summary>A skill that comes with an item, an ascendancy or a weapon, so there is no gem to cut.</summary>
    Granted,

    /// <summary>Not found in the game data.</summary>
    Unknown,
}
