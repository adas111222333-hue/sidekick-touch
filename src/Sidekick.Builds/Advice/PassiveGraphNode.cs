using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// A passive in a <see cref="PassiveGraph"/>.
/// </summary>
/// <param name="Node">The passive with its position, name and stats.</param>
/// <param name="State">Where it stands.</param>
/// <param name="WeaponSet">0 for both weapon sets, or the weapon set.</param>
/// <param name="Attribute">The attribute to pick on a travel node, when the guide says so.</param>
/// <param name="Order">1 for the next passive to take, 2 for the one after it. Null when it isn't one of the next ones.</param>
public sealed record PassiveGraphNode(PassiveNode Node, AdviceState State, int WeaponSet, GameAttribute? Attribute, int? Order);
