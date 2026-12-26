namespace Sidekick.Builds.Items;

/// <summary>
/// The short answer about an item, for a colour.
/// </summary>
public enum VerdictKind
{
    /// <summary>The guide has nothing for this kind of item.</summary>
    NotForBuild,

    /// <summary>It fits a slot, but is not better than what is worn.</summary>
    Weak,

    /// <summary>It helps for now.</summary>
    Usable,

    /// <summary>It has most of what the guide wants.</summary>
    Good,

    /// <summary>It is the unique or has nearly everything the guide wants.</summary>
    Perfect,

    /// <summary>It could not be read as an item, or it is one no guide says anything about, e.g. currency.</summary>
    NotAnItem,
}
