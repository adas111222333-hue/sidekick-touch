namespace Sidekick.Modules.Items.Shop.Saved;

/// <summary>
/// What the player keeps an eye on.
/// </summary>
public enum SavedKind
{
    /// <summary>
    /// One item of one seller.
    /// </summary>
    Offer,

    /// <summary>
    /// A search on the trade site.
    /// </summary>
    Search,

    /// <summary>
    /// The usual price of something, which needs no search.
    /// </summary>
    Price,
}
