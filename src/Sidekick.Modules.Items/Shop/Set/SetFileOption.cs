using Sidekick.Builds.Engine;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Another choice for a slot in a file.
/// </summary>
/// <param name="Id">The id of the item.</param>
/// <param name="Numbers">The numbers of the character with it.</param>
/// <param name="Points">How much of what the guide wants it has.</param>
public sealed record SetFileOption(string Id, CharacterNumbers Numbers, double Points);
