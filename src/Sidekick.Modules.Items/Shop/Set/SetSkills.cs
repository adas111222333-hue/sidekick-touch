namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// The skills the player wants the full set for.
/// </summary>
/// <param name="GuideId">The guide they belong to. Another one has other skills.</param>
/// <param name="Main">The skill that counts, or null for the one the guide is about.</param>
/// <param name="Other">The skill of the other weapon set that counts as well. Empty for none, null for the best one.</param>
public sealed record SetSkills(string GuideId, string? Main, string? Other);
