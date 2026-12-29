namespace Sidekick.Modules.Items.QuickPrice;

/// <summary>
/// Where a price comes from.
/// </summary>
public enum PriceSource
{
    /// <summary>
    /// The items on sale at the trade site.
    /// </summary>
    Trade = 0,

    /// <summary>
    /// The usual price on poe.ninja, which needs no search.
    /// </summary>
    Usual = 1,
}
