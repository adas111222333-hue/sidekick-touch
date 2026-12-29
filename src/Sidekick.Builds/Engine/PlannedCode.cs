using System.Xml.Linq;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A planned character the way the engine loads it.
/// </summary>
/// <param name="Root">The file of Path of Building, without the number of the class.</param>
/// <param name="ClassName">The class.</param>
/// <param name="Rewards">What quests gave.</param>
/// <param name="Shared">The passives that are taken for more than one weapon set, which the file can't say.</param>
internal sealed record PlannedCode(XElement Root, string ClassName, IReadOnlyList<PlannedReward> Rewards, IReadOnlyList<int> Shared);
