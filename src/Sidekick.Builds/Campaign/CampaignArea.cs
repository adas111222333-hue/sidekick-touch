namespace Sidekick.Builds.Campaign;

/// <summary>
/// An area of the game.
/// </summary>
/// <param name="Id">The id in the game's log, e.g. "G1_4".</param>
/// <param name="Name">The English name.</param>
/// <param name="Act">The act, or 0 for the endgame.</param>
/// <param name="Level">The area level, 0 when unknown.</param>
/// <param name="IsTown">True for towns and hideouts.</param>
public sealed record CampaignArea(string Id, string Name, int Act, int Level, bool IsTown);
