using Sidekick.Builds.Import;

namespace Sidekick.Modules.Builds;

/// <summary>
/// What the player picked in the in-app browser. Only one of the two is set.
/// </summary>
/// <param name="Guide">A build to follow.</param>
/// <param name="Character">The player's own character.</param>
public sealed record BrowsedPage(GuideImportResult? Guide, CharacterImportResult? Character);
