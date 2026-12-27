namespace Sidekick.Builds.Engine;

/// <summary>
/// Works out what an item does for the character's damage and life, with the calculations of Path of Building. It runs as a program of its own that only
/// starts when it is needed, and ends after a while without questions. Safe to use from any thread.
/// </summary>
public interface IDamageEngine
{
    /// <summary>Raised from a background thread after another skill was chosen or the character changed.</summary>
    event Action? Changed;

    /// <summary>True when this version of the app has the engine.</summary>
    bool IsAvailable { get; }

    /// <summary>True when the character was loaded in a way that says enough about it, which a Path of Building code does.</summary>
    bool HasCharacter { get; }

    /// <summary>Gets the numbers of the character.</summary>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The numbers, or null when they can't be worked out.</returns>
    Task<DamageProfile?> GetProfileAsync(CancellationToken cancellationToken = default);

    /// <summary>Tries items on the character.</summary>
    /// <param name="itemTexts">The items as the game copies them.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>For each item every place it fits in, the best first. Empty for things that aren't worn. Null when nothing can be worked out.</returns>
    Task<IReadOnlyList<IReadOnlyList<ItemEffect>>?> CompareAsync(IReadOnlyList<string> itemTexts, CancellationToken cancellationToken = default);

    /// <summary>Works out what orbs can add to an item. Without a character, it is only known what can come and not what it is good for.</summary>
    /// <param name="itemText">The item as the game copies it.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>What can be added, or null for something that can't be crafted.</returns>
    Task<CraftOptions?> GetCraftAsync(string itemText, CancellationToken cancellationToken = default);

    /// <summary>Tries everything that fits the empty sockets of an item. Needs a character.</summary>
    /// <param name="itemText">The item as the game copies it.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The runes, those that help the most first. Empty without an empty socket, null when nothing can be worked out.</returns>
    Task<IReadOnlyList<CraftAddition>?> GetRunesAsync(string itemText, CancellationToken cancellationToken = default);

    /// <summary>Tries the essences that turn a magic item into a rare one. Needs a character.</summary>
    /// <param name="itemText">The item as the game copies it.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The essences, those that help the most first, or null when nothing can be worked out.</returns>
    Task<IReadOnlyList<CraftAddition>?> GetEssencesAsync(string itemText, CancellationToken cancellationToken = default);

    /// <summary>Chooses the skill whose damage counts.</summary>
    /// <param name="name">Its name.</param>
    Task ChooseSkillAsync(string name);
}
