using Sidekick.Builds.Models;

namespace Sidekick.Builds.Data;

/// <summary>
/// Gems, passives, classes and items of the game version this library was made for. Loaded once, the first time it is used
/// (about a tenth of a second), and safe to use from any thread.
/// </summary>
public interface IBuildGameData
{
    /// <summary>The version of the passive tree, e.g. "1_0".</summary>
    string TreeVersion { get; }

    /// <summary>All gems.</summary>
    IReadOnlyList<GemInfo> Gems { get; }

    /// <summary>All passives by their number.</summary>
    IReadOnlyDictionary<int, PassiveNode> Passives { get; }

    /// <summary>All classes that can be played.</summary>
    IReadOnlyList<ClassInfo> Classes { get; }

    /// <summary>Loads the data now, so the first page that needs it opens at once.</summary>
    Task PreloadAsync();

    /// <summary>
    /// Finds a gem by its id, an old id, its name, or the short form web sites use (e.g. "contagionplayer").
    /// Upper and lower case don't matter.
    /// </summary>
    /// <param name="idOrName">What to look for.</param>
    GemInfo? FindGem(string? idOrName);

    /// <summary>Finds a passive by its number.</summary>
    /// <param name="id">The number.</param>
    PassiveNode? FindPassive(int id);

    /// <summary>Finds a passive by its text id (e.g. "strength89"), or by "node-1234" and "1234".</summary>
    /// <param name="id">The id.</param>
    PassiveNode? FindPassive(string? id);

    /// <summary>The passive with the name and stats a class sees. Some passives near a start differ for one of the two classes that start there.</summary>
    /// <param name="node">The passive.</param>
    /// <param name="className">The class or ascendancy, or null.</param>
    PassiveNode GetPassiveFor(PassiveNode node, string? className);

    /// <summary>Finds a class by its name in any language of the game.</summary>
    /// <param name="name">The class name.</param>
    ClassInfo? FindClass(string? name);

    /// <summary>Finds an ascendancy by its id (e.g. "Witch3") or its name in any language of the game.</summary>
    /// <param name="nameOrId">The name or id.</param>
    AscendancyInfo? FindAscendancy(string? nameOrId);

    /// <summary>Finds a base type by name, also inside a magic item's name such as "Stout Withered Wand of Skill".</summary>
    /// <param name="name">The name.</param>
    BaseItemInfo? FindBase(string? name);

    /// <summary>Finds a unique item by name.</summary>
    /// <param name="name">The name.</param>
    UniqueItemInfo? FindUnique(string? name);

    /// <summary>The name of a rune, soul core or idol by the short form web sites use (e.g. "soulcore-runeaccuracylesser"), or null.</summary>
    /// <param name="slug">The short form.</param>
    string? FindRuneName(string? slug);

    /// <summary>The stat lines of a jewel stat by its id in the game's data, e.g. "JewelAccuracy". Empty when it isn't known.</summary>
    /// <param name="id">The id.</param>
    IReadOnlyList<string> FindJewelStat(string? id);

    /// <summary>
    /// Finds the best base a character can already wear with the same built-in stats as another one, like "Obsidian Dagger" for "Midnight Dirk".
    /// </summary>
    /// <param name="name">The base type.</param>
    /// <param name="level">The level of the character.</param>
    /// <returns>The base, which can be the same one, or null when it is too early for all of them.</returns>
    BaseItemInfo? FindWearableBase(string? name, int level);

    /// <summary>
    /// The stats that rare items of a class can have: their texts in English with # for the numbers, by their number on the trade site.
    /// Empty when the class isn't known.
    /// </summary>
    /// <param name="itemClass">The class, like "Daggers".</param>
    IReadOnlyDictionary<long, string> GetRareStats(string? itemClass);

    /// <summary>
    /// What rare items of a class can have of a stat, on an item that a character can already wear.
    /// It asks for the level of the character and not of the item, because an item needs 80% of the level of its highest mod:
    /// from level 65 on a character can wear every mod there is.
    /// </summary>
    /// <param name="itemClass">The class, like "Daggers".</param>
    /// <param name="stats">
    /// The numbers of the stat on the trade site. It can be several that read the same, only those that the class has count,
    /// and of these the one that is easier to find.
    /// </param>
    /// <param name="characterLevel">The level of the character.</param>
    /// <returns>The values, or null when no item of the class can have the stat at this level, or the class isn't known (jewels and charms aren't).</returns>
    StatRange? GetStatRange(string? itemClass, IEnumerable<long> stats, int characterLevel);

    /// <summary>Character level needed to use a gem at a gem level.</summary>
    /// <param name="gem">The gem.</param>
    /// <param name="gemLevel">The gem level.</param>
    int GetRequiredLevel(GemInfo gem, int gemLevel);

    /// <summary>Highest gem level (up to 20) a character of this level can use, before bonuses from gear. 0 when it can't use the gem yet.</summary>
    /// <param name="gem">The gem.</param>
    /// <param name="characterLevel">The character level.</param>
    int GetUsableGemLevel(GemInfo gem, int characterLevel);

    /// <summary>First character level at which the gem can be used at all. For supports about the level at which the uncut gem starts to drop.</summary>
    /// <param name="gem">The gem.</param>
    int GetFirstLevel(GemInfo gem);

    /// <summary>Attributes a skill or spirit gem needs at a gem level. For supports see <see cref="GetSupportRequirement"/>.</summary>
    /// <param name="gem">The gem.</param>
    /// <param name="gemLevel">The gem level.</param>
    AttributeValues GetAttributeRequirement(GemInfo gem, int gemLevel);

    /// <summary>Attributes needed for all these support gems together. Each support in use adds to the need.</summary>
    /// <param name="supports">Every support gem in use, in all skills.</param>
    AttributeValues GetSupportRequirement(IEnumerable<GemInfo> supports);
}
