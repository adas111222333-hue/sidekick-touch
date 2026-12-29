namespace Sidekick.Common.Notices;

/// <summary>
/// What a notice is about. It decides how it looks and whether the player wants to see such ones.
/// </summary>
public enum NoticeKind
{
    /// <summary>
    /// What to do next for the build, for example after a new level.
    /// </summary>
    Build = 0,

    /// <summary>
    /// Something in the area the player just entered.
    /// </summary>
    Area = 1,

    /// <summary>
    /// Money: a deal was found, or a buyer wrote.
    /// </summary>
    Money = 2,

    /// <summary>
    /// Something the player asked for is done.
    /// </summary>
    Done = 3,
}
