using Sidekick.Builds.Data;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A gem of a planned character.
/// </summary>
/// <param name="Info">The gem, or null when the app doesn't know it.</param>
/// <param name="Name">The name.</param>
/// <param name="Level">The level of the gem.</param>
internal sealed record PlannedGem(GemInfo? Info, string Name, int Level);
