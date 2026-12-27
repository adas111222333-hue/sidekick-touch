namespace Sidekick.Modules.Items.Shop.Sell;

/// <summary>
/// What is known about the price of an item on the sell pile.
/// </summary>
public enum SellState
{
    /// <summary>
    /// Only a search on the trade site can say it.
    /// </summary>
    Open,

    /// <summary>
    /// The price is the usual one from poe.ninja.
    /// </summary>
    Usual,

    /// <summary>
    /// A search found items like it.
    /// </summary>
    Found,

    /// <summary>
    /// Its stats are nothing buyers look for, so a search would be a waste.
    /// </summary>
    Junk,

    /// <summary>
    /// Nobody knows.
    /// </summary>
    Unknown,
}
