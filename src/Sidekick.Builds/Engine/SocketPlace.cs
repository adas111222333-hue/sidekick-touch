using Sidekick.Builds.Models;

namespace Sidekick.Builds.Engine;

/// <summary>
/// A worn item with empty sockets, and what each rune would do in one of them.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Empty">How many sockets are empty.</param>
/// <param name="Numbers">The numbers of the character as it is.</param>
/// <param name="Runes">The runes and soul cores that fit.</param>
public sealed record SocketPlace(GearSlot Slot, int Empty, CharacterNumbers Numbers, IReadOnlyList<ItemExtra> Runes);
