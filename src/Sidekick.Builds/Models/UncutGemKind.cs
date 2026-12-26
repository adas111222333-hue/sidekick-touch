namespace Sidekick.Builds.Models;

/// <summary>
/// The uncut gem a gem is made from.
/// </summary>
public enum UncutGemKind
{
    /// <summary>It can't be cut: it comes with an item or an ascendancy, or drops as it is (lineage supports).</summary>
    None,

    /// <summary>Uncut Skill Gem.</summary>
    Skill,

    /// <summary>Uncut Support Gem.</summary>
    Support,

    /// <summary>Uncut Spirit Gem.</summary>
    Spirit,
}
