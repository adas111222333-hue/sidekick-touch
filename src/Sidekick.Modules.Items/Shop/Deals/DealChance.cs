namespace Sidekick.Modules.Items.Shop.Deals;

/// <summary>
/// How sure it is that an item sells for more.
/// </summary>
public enum DealChance
{
    /// <summary>
    /// Something speaks against it: few others to compare with, or many players have seen it already.
    /// </summary>
    Risky = 0,

    /// <summary>
    /// The numbers say yes.
    /// </summary>
    Fair = 1,

    /// <summary>
    /// The numbers say yes very clearly.
    /// </summary>
    Good = 2,
}
