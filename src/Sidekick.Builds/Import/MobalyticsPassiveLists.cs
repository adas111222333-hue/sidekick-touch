using System.Text.Json;
using System.Text.RegularExpressions;
using Sidekick.Builds.Data;

namespace Sidekick.Builds.Import;

/// <summary>
/// Finds the passives of a character in the lists the tree on Mobalytics was made from, without knowing what the site calls them.
/// </summary>
/// <remarks>
/// The passives of a character are easy to tell from other lists: all of them are in the tree of the game, and nearly each one is connected to another one
/// or to a start. A list of all keystones for example isn't.
/// </remarks>
internal sealed partial class MobalyticsPassiveLists(IBuildGameData gameData)
{
    private const double MinimumKnown = 0.8;

    private const double MinimumConnected = 0.7;

    /// <summary>More points than any character has, with both weapon sets.</summary>
    private const int MaximumPassives = 230;

    /// <summary>Reads the passives.</summary>
    /// <param name="lists">The lists as the page script writes them: where each one was found, and what is in it.</param>
    /// <returns>The passives with their weapon set, 0 for both.</returns>
    public Dictionary<int, int> Read(IEnumerable<JsonElement> lists)
    {
        // The largest list for each weapon set and for the ascendancy. Smaller ones can be a part of it, like only the notables.
        var best = new Dictionary<(int Set, bool IsAscendancy), HashSet<int>>();
        foreach (var list in lists)
        {
            if (ReadList(list) is not { } nodes) continue;

            var set = GetWeaponSet(list.Text("path") ?? "");
            var key = (set, nodes.All(x => gameData.FindPassive(x)!.IsAscendancy));
            if (!best.TryGetValue(key, out var other) || other.Count < nodes.Count) best[key] = nodes;
        }

        // A list with everything can have those of the weapon sets as well, so the sets come first.
        var result = new Dictionary<int, int>();
        foreach (var ((set, _), nodes) in best.OrderByDescending(x => x.Key.Set))
        {
            foreach (var node in nodes) result.TryAdd(node, set);
        }

        return result;
    }

    private HashSet<int>? ReadList(JsonElement list)
    {
        if (OtherListExpression().IsMatch(list.Text("path") ?? "")) return null;

        var ids = list.Items("ids").Select(x => x.ToString()).Distinct().ToList();
        if (ids.Count == 0) return null;

        var nodes = ids.Select(gameData.FindPassive).OfType<PassiveNode>().ToList();
        if (nodes.Count < ids.Count * MinimumKnown) return null;

        var known = nodes.Select(x => x.Id).ToHashSet();
        var connected = nodes.Count(x => x.Kind is PassiveKind.ClassStart or PassiveKind.AscendancyStart || x.Connections.Any(id => known.Contains(id) || gameData.FindPassive(id)?.Kind is PassiveKind.ClassStart or PassiveKind.AscendancyStart));

        // The passives of a weapon set hang on those of the main tree, so a few alone there are fine.
        var isSet = GetWeaponSet(list.Text("path") ?? "") > 0;
        if (!isSet && (nodes.Count < 3 || connected < nodes.Count * MinimumConnected)) return null;

        return nodes.Count(x => x.CostsPoint) is > 0 and <= MaximumPassives ? nodes.Where(x => x.CostsPoint).Select(x => x.Id).ToHashSet() : null;
    }

    private static int GetWeaponSet(string path) => WeaponSetExpression().Match(path) is { Success: true } match
        ? match.Groups[1].Value.ToLowerInvariant() switch
        {
            "1" or "one" or "first" => 1,
            "2" or "two" or "second" => 2,
            "3" or "three" => 3,
            _ => 0,
        }
        : 0;

    /// <summary>"set1Tree", "weaponSet2", "weapon_set_1", "setOne".</summary>
    [GeneratedRegex(@"(?:set|weapons?|swap)[^a-z0-9]{0,2}(?:tree)?[^a-z0-9]{0,2}(1|2|3|one|two|three)(?![0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex WeaponSetExpression();

    /// <summary>What a tree remembers besides the passives that are taken.</summary>
    [GeneratedRegex("hover|highlight|search|neighbou?r|connect|edge|link|available|reachable|removed|missing|visible", RegexOptions.IgnoreCase)]
    private static partial Regex OtherListExpression();
}
