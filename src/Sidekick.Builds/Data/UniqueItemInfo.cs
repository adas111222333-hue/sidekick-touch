namespace Sidekick.Builds.Data;

/// <summary>
/// A unique item.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="BaseType">Its base type.</param>
/// <param name="ItemClass">The item class as in the game's item text, e.g. "Wands".</param>
/// <param name="Level">Character level needed to use it.</param>
public sealed record UniqueItemInfo(string Name, string BaseType, string ItemClass, int Level);
