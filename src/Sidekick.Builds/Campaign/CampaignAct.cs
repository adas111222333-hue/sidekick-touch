namespace Sidekick.Builds.Campaign;

/// <summary>
/// An act with the area levels it covers, which is close to the level a character has there.
/// </summary>
/// <param name="Number">The act number.</param>
/// <param name="Name">The name, e.g. "Act 1".</param>
/// <param name="MinLevel">Lowest area level.</param>
/// <param name="MaxLevel">Highest area level.</param>
public sealed record CampaignAct(int Number, string Name, int MinLevel, int MaxLevel);
