using System.Xml.Linq;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A planned character the way the engine loads it.
/// </summary>
/// <param name="Root">The file of Path of Building, without the number of the class.</param>
/// <param name="ClassName">The class.</param>
/// <param name="Rewards">What quests gave.</param>
/// <param name="Shared">All passives of weapon sets when some are in more than one, which the file can't say. Else empty.</param>
internal sealed record PlannedCode(XElement Root, string ClassName, IReadOnlyList<PlannedReward> Rewards, IReadOnlyList<PlannedPassive> Shared);
