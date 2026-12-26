using Sidekick.Builds.Data;

namespace Sidekick.Builds.Advice;

/// <summary>
/// A passive the build uses, but which was taken with the wrong weapon set.
/// </summary>
/// <param name="Node">The passive in the tree.</param>
/// <param name="WeaponSet">The weapon set the character has it in.</param>
/// <param name="WantedSet">The weapon set the build has it in, 0 for a normal point that counts for all of them.</param>
public sealed record PassiveInWrongSet(PassiveNode Node, int WeaponSet, int WantedSet);
