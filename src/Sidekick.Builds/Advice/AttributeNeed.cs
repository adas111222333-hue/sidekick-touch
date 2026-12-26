using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// Something that needs attributes.
/// </summary>
/// <param name="Name">What it is, e.g. "Earthquake (gem level 7)".</param>
/// <param name="Values">What it needs.</param>
/// <param name="Level">Character level from which it is needed.</param>
public sealed record AttributeNeed(string Name, AttributeValues Values, int Level);
