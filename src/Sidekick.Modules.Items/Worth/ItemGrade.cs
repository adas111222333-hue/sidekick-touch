namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// How good an item is for selling it.
/// </summary>
public enum ItemGrade
{
    /// <summary>
    /// Nobody buys it.
    /// </summary>
    Junk = 0,

    /// <summary>
    /// Nothing special, but the price can be a surprise.
    /// </summary>
    Usable = 1,

    /// <summary>
    /// Worth a look at the price.
    /// </summary>
    Good = 2,

    /// <summary>
    /// What people pay a lot for.
    /// </summary>
    Great = 3,
}
