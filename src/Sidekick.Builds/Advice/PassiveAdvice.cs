using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Advice;

/// <summary>
/// A passive with where it stands.
/// </summary>
/// <param name="Node">The passive in the tree.</param>
/// <param name="Passive">The passive in the guide. For passives the guide doesn't have, only the number is set.</param>
/// <param name="State">Where it stands.</param>
/// <param name="Goal">The notable, keystone or jewel socket this passive leads to, or null when it is one itself.</param>
public sealed record PassiveAdvice(PassiveNode Node, StagePassive Passive, AdviceState State, PassiveNode? Goal);
