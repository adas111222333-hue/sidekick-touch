namespace Sidekick.Modules.Items.Search;

/// <summary>
/// A search with a name.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Kind">What it searches in.</param>
/// <param name="Choices">What was picked. The expression is made from it, so it stays right when the game changes its texts.</param>
public sealed record SavedSearch(string Name, SearchKind Kind, SearchChoices Choices);
