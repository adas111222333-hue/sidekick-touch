using Sidekick.Builds.Models;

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

    /// <summary>Works out a character that only exists as a plan. It works without a character of the player.</summary>
    /// <param name="character">The character.</param>
    /// <param name="gear">
    /// Everything it wears, as the game copies it. All other slots are empty. What can't be worn, like an off hand next to a two-handed weapon, is left out.
    /// </param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The numbers, or null when they can't be worked out.</returns>
    Task<DamageProfile?> PlanAsync(PlannedCharacter character, IReadOnlyDictionary<GearSlot, string> gear, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tries items in one slot of a planned character. The numbers are the same as those of <see cref="PlanAsync"/> with the item in the gear, as long as
    /// the character has a <see cref="PlannedCharacter.MainSkill"/>. Without one, the strongest skill with the given gear counts for every item.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <param name="gear">What it wears besides.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="items">The items as the game copies them. An empty text means that the slot is empty.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The numbers for each item, null for one that doesn't fit. Null when nothing can be worked out.</returns>
    Task<IReadOnlyList<CharacterNumbers?>?> TryInPlaceAsync(PlannedCharacter character, IReadOnlyDictionary<GearSlot, string> gear, GearSlot slot, IReadOnlyList<string> items, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tries runes and soul cores in the empty sockets of everything that is worn, one at a time.
    /// </summary>
    /// <param name="outfit">A planned character, or null for the one that is played.</param>
    /// <param name="names">Only these are tried, or null for all of them.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The items with empty sockets, or null when nothing can be worked out.</returns>
    Task<IReadOnlyList<SocketPlace>?> GetSocketsAsync(Outfit? outfit, IReadOnlyList<string>? names, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets everything the worn amulet can be anointed with, without trying it.
    /// </summary>
    /// <param name="outfit">A planned character, or null for the one that is played.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The choices, or null without an amulet.</returns>
    Task<AnointChoices?> ListAnointsAsync(Outfit? outfit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tries passives on the worn amulet.
    /// </summary>
    /// <param name="outfit">A planned character, or null for the one that is played.</param>
    /// <param name="names">The passives. Each takes some milliseconds.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The passives with the numbers of the character, or null when nothing can be worked out.</returns>
    Task<AnointChoices?> TryAnointsAsync(Outfit? outfit, IReadOnlyList<string> names, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tries uniques in place of what is worn, with usual rolls. Those the character can't wear are left out.
    /// </summary>
    /// <param name="outfit">A planned character, or null for the one that is played.</param>
    /// <param name="slots">The slots.</param>
    /// <param name="names">The names of the uniques.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The uniques that fit, or null when nothing can be worked out.</returns>
    Task<IReadOnlyList<UniqueTry>?> TryUniquesAsync(Outfit? outfit, IReadOnlyList<GearSlot> slots, IReadOnlyList<string> names, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets everything that can be added to an item of a planned character.
    /// </summary>
    /// <param name="outfit">The character with the item in its gear.</param>
    /// <param name="slot">The slot of the item.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>What can be added, or null for something that can't be crafted.</returns>
    Task<CraftOptions?> GetCraftAsync(Outfit outfit, GearSlot slot, CancellationToken cancellationToken = default);
}
