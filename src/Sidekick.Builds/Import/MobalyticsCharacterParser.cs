using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Data;
using Sidekick.Builds.Items;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads the page of a character on Mobalytics. Players connect their account there, and the site shows their characters to everyone with the link.
/// </summary>
/// <remarks>
/// The site has no documented format. What the page shows as text is read as text: level, attributes, gems, and the gear when the mouse points at it. The
/// passive tree is only a picture, so it comes from the data in the page, along with everything else that isn't shown: either the way the site's own build
/// planner writes it, or the way the game's API does. A part that isn't found ends up as a warning.
/// </remarks>
internal sealed partial class MobalyticsCharacterParser(BuildGameData gameData)
{
    private const int MaximumOutlineLines = 400;

    private const int MaximumOutlineDepth = 9;

    /// <summary>Half of the gems on the page have to be in the data, or it belongs to something else on the page, like a similar build.</summary>
    private const double SameGems = 0.5;

    /// <summary>Reads a page.</summary>
    /// <param name="url">The address of the page.</param>
    /// <param name="content">What the page script returned, or the HTML.</param>
    /// <returns>The character, how it ended, and for a character with missing parts an outline of the data, to teach the app about it.</returns>
    public (CharacterSnapshot? Character, ImportStatus Status, string? Outline) Parse(string url, string content)
    {
        content = MobalyticsParser.Unwrap(content.Trim());
        if (!content.StartsWith('{'))
        {
            if (MobalyticsParser.FindState(content) is not { } state) return (null, ImportStatus.NoGuideOnPage, null);

            content = state;
        }

        try
        {
            using var parsed = JsonDocument.Parse(content, new JsonDocumentOptions
            {
                MaxDepth = 512,
            });
            var root = parsed.RootElement;
            url = root.Text("url") ?? url;
            if (root.Text("loaded") is { } loaded && MobalyticsUrl.GetSlug(loaded) != MobalyticsUrl.GetSlug(url)) return (null, ImportStatus.NeedsReload, null);

            var character = Read(url, root);
            if (character.Gems.Count + character.Equipment.Count + character.Passives.Count == 0) return (null, ImportStatus.NoGuideOnPage, Describe(root, character.Name));

            return (character, ImportStatus.Success, character.Warnings.Count == 0 ? null : Describe(root, character.Name));
        }
        catch (JsonException)
        {
            return (null, ImportStatus.Failed, null);
        }
    }

    private CharacterSnapshot Read(string url, JsonElement root)
    {
        var name = MobalyticsUrl.GetCharacter(url) ?? root.Text("title") ?? "My character";
        var page = root.At("character") ?? default;
        var header = page.Items("header").Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).ToList();
        var shownGems = page.Items("gems").SelectMany(ReadShownGems).ToList();

        var references = new References(root);

        // The script's own answer has the name as well, but not everything in it belongs to the character.
        var owners = (root.At("state") ?? (root.Number("sidekick") == null ? root : default)).Objects().Where(x => IsNamed(x, name)).ToList();
        var data = FindData(root, owners, shownGems, references);

        // What the page shows is certain to be right, so the data only fills the gaps.
        var equipment = new MobalyticsTooltips(gameData).Read(root.Items("items"));
        foreach (var (slot, item) in data.Select(ReadEquipment).FirstOrDefault(x => x.Count > 0, [])) equipment.TryAdd(slot, item);

        // The site makes the tree late, and what is there before can be only a part of it.
        var passives = data.Select(ReadPassives).FirstOrDefault(x => x.Count > 0, []);
        var listed = new MobalyticsPassiveLists(gameData).Read(root.Items("lists"));
        if (listed.Count > passives.Count) passives = listed;

        var gems = data.Select(ReadGems).FirstOrDefault(x => x.Count > 0, []);

        // The names on the page are always right, the data knows the levels as well.
        if (gems.Count < shownGems.Count) gems = shownGems.Select(x => gems.FirstOrDefault(gem => gem.GemId == x.GemId && gem.SkillName == x.SkillName) ?? x).ToList();

        var warnings = new List<string>();
        if (equipment.Count == 0) warnings.Add("your gear");
        if (passives.Count == 0) warnings.Add("your passives");
        if (gems.Count == 0) warnings.Add("your gems");

        var ascendancy = header.Select(gameData.FindAscendancy).FirstOrDefault(x => x != null) ?? owners.SelectMany(GetTexts).Select(gameData.FindAscendancy).FirstOrDefault(x => x != null);
        var className = gameData.Classes.FirstOrDefault(x => x.Ascendancies.Any(a => a.Id == ascendancy?.Id))
                        ?? header.Select(gameData.FindClass).FirstOrDefault(x => x != null)
                        ?? owners.SelectMany(GetTexts).Select(gameData.FindClass).FirstOrDefault(x => x != null);
        var level = header.Select(x => LevelExpression().Match(x)).Where(x => x.Success).Select(x => (int?)int.Parse(x.Groups[1].Value)).FirstOrDefault()
                    ?? owners.Select(x => x.Number("level")).FirstOrDefault(x => x is >= 1 and <= 100);
        return new CharacterSnapshot
        {
            Name = name,
            Url = MobalyticsUrl.IsCharacter(url) ? MobalyticsUrl.NormalizeCharacter(url) : null,
            Updated = GetUpdated(header),
            ClassName = className?.Name,
            Ascendancy = ascendancy?.Name,
            Level = Math.Clamp(level ?? 1, 1, 100),
            Equipment = equipment,
            Passives = passives,
            Gems = gems,
            Attributes = ReadAttributes(page.Text("stats", "Attributes")),
            Spirit = page.Number("stats", "Spirit"),
            Warnings = warnings,
        };
    }

    /// <summary>True for an object that belongs to the character: it has the name as one of its values.</summary>
    private static bool IsNamed(JsonElement item, string name) => item.EnumerateObject().Any(x => x.Value.ValueKind == JsonValueKind.String && x.Name != "url" && string.Equals(x.Value.GetString(), name, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<string> GetTexts(JsonElement item) => item.EnumerateObject().Where(x => x.Value.ValueKind == JsonValueKind.String).Select(x => x.Value.GetString()!);

    private static string? GetUpdated(List<string> header) => header.FindIndex(x => x.StartsWith("Updated", StringComparison.OrdinalIgnoreCase)) switch
    {
        < 0 => null,
        var index when header[index].Length > 8 => header[index][8..].Trim(),
        var index when index + 1 < header.Count => header[index + 1],
        _ => null,
    };

    private static AttributeValues? ReadAttributes(string? text)
    {
        if (text == null) return null;

        var values = new AttributeValues(Get("Str"), Get("Dex"), Get("Int"));
        return values.IsZero ? null : values;

        int Get(string name) => Regex.Match(text, name + @"[a-z]*\s*([\d,]+)", RegexOptions.IgnoreCase) is { Success: true } match ? int.Parse(match.Groups[1].Value.Replace(",", "")) : 0;
    }

    #region Finding the data

    /// <summary>
    /// Finds the objects with the gear, gems and passives, the best first. They are inside of an object with the character's name, belong to the part of the
    /// page that shows them, or have the same gems as the page shows.
    /// </summary>
    private List<JsonElement> FindData(JsonElement root, List<JsonElement> owners, List<SnapshotGem> shownGems, References references)
    {
        var shown = shownGems.Where(x => x.GemId != null).Select(x => x.GemId!).ToHashSet();
        var result = new List<(JsonElement Data, double Score)>();

        // The site can keep objects in a table and only point to them, so everything named after the character comes first and the rest after it.
        foreach (var (candidates, isOwned) in owners.Concat(root.Items("props")).Select(x => (x.Objects(), true)).Append((root.Objects(), false)))
        {
            foreach (var candidate in candidates.Select(references.Resolve))
            {
                var parts = CountParts(candidate);
                if (parts == 0) continue;

                var ids = ReadGems(candidate).Select(x => x.GemId).OfType<string>().ToHashSet();
                var same = shown.Count == 0 || ids.Count == 0 ? (double?)null : (double)ids.Count(shown.Contains) / Math.Max(ids.Count, shown.Count);
                if (same < SameGems || (!isOwned && same == null)) continue;

                result.Add((candidate, parts + (same ?? 0) + (isOwned ? 0.5 : 0)));
            }
        }

        return result.OrderByDescending(x => x.Score).Select(x => x.Data).ToList();
    }

    private static int CountParts(JsonElement item) => (GetEquipment(item) != null ? 1 : 0)
                                                       + (item.Items("skillGems", "gems").Any() || item.Items("skills").Any() ? 1 : 0)
                                                       + (item.At("passiveTree") != null || item.At("passives") != null || item.At("mainTree") != null ? 1 : 0);

    private static JsonElement? GetEquipment(JsonElement item) => item.At("equipment") is { ValueKind: JsonValueKind.Object or JsonValueKind.Array } equipment ? equipment : item.At("items") is { ValueKind: JsonValueKind.Array } items && items.EnumerateArray().Any(x => x.Text("inventoryId") != null) ? items : null;

    #endregion

    #region Gems

    private IEnumerable<SnapshotGem> ReadShownGems(JsonElement card)
    {
        var skill = gameData.FindGem(card.Text("name"));
        var skillName = skill?.Name ?? card.Text("name");
        if (skillName == null) yield break;

        // The level isn't on the page, 0 means unknown.
        yield return new SnapshotGem(skill?.Id, skillName, 0, 0, null);
        foreach (var slug in card.Items("supports").Select(MobalyticsValues.GetSlug).OfType<string>())
        {
            if (gameData.FindGem(slug) is { } gem) yield return new SnapshotGem(gem.Id, gem.Name, 0, 0, skillName);
        }
    }

    private List<SnapshotGem> ReadGems(JsonElement data)
    {
        var result = new List<SnapshotGem>();
        foreach (var group in data.Items("skillGems", "gems"))
        {
            if (group.At("activeSkill") is { } active && ReadGem(active, null) is { } skill)
            {
                result.Add(skill);
                result.AddRange(group.Items("subSkills").Select(x => ReadGem(x, skill.Name)).OfType<SnapshotGem>());
            }
        }

        if (result.Count > 0) return result;

        foreach (var item in data.Items("skills"))
        {
            if (ReadGem(item, null) is not { } skill) continue;

            result.Add(skill);
            result.AddRange(item.Items("socketedItems").Select(x => ReadGem(x, skill.Name)).OfType<SnapshotGem>());
        }

        return result;
    }

    private SnapshotGem? ReadGem(JsonElement item, string? skillName)
    {
        var names = new[] { item.Text("gemSlug"), item.Text("slug"), item.Text("name"), item.Text("baseType"), item.Text("typeLine") }.OfType<string>().ToList();
        var gem = names.Select(gameData.FindGem).FirstOrDefault(x => x != null);
        if (gem == null) return null;

        var level = item.Number("level") ?? item.Number("gemLevel") ?? GetProperty("Level");
        return new SnapshotGem(gem.Id, gem.Name, level ?? 0, item.Number("quality") ?? GetProperty("Quality") ?? 0, skillName);

        int? GetProperty(string name) => ReadProperties(item).Where(x => x.Name == name).Select(x => NumberExpression().Match(x.Value)).Where(x => x.Success).Select(x => (int?)int.Parse(x.Value)).FirstOrDefault();
    }

    #endregion

    #region Passives

    private Dictionary<int, int> ReadPassives(JsonElement data)
    {
        var reader = new MobalyticsPassives(gameData);
        reader.Read(data);
        var result = new Dictionary<int, int>();
        foreach (var passive in reader.Passives.Concat(reader.AscendancyPassives)) result.TryAdd(passive.NodeId, passive.WeaponSet);

        if (result.Count > 0 || data.At("passives") is not { } passives) return result;

        // The game lists all passives together, and those of a weapon set once more.
        for (var set = 1; set <= 3; set++)
        {
            foreach (var id in passives.Items("specialisations", $"set{set}").Concat(passives.Items("specializations", $"set{set}"))) Add(id, set);
        }

        foreach (var id in passives.ValueKind == JsonValueKind.Array ? passives.EnumerateArray() : passives.Items("hashes")) Add(id, 0);
        return result;

        void Add(JsonElement item, int set)
        {
            var node = item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var id) ? gameData.FindPassive(id) : gameData.FindPassive(MobalyticsValues.GetSlug(item));
            if (node != null) result.TryAdd(node.Id, set);
        }
    }

    #endregion

    #region Gear

    private Dictionary<GearSlot, string> ReadEquipment(JsonElement data)
    {
        var result = new Dictionary<GearSlot, string>();
        if (GetEquipment(data) is not { } equipment) return result;

        var entries = equipment.ValueKind == JsonValueKind.Array
            ? equipment.EnumerateArray().Select(x => (Slot: GetSlot(x), Entry: x)).Where(x => x.Slot != null).Select(x => (x.Slot!.Value, x.Entry))
            : MobalyticsGear.GetEntries(equipment);
        foreach (var (slot, entry) in entries)
        {
            if (ReadItem(entry) is { } text) result.TryAdd(slot, text);
        }

        return result;
    }

    /// <summary>The slot of an item as the game names it.</summary>
    private static GearSlot? GetSlot(JsonElement item)
    {
        var x = item.Number("x") ?? 0;
        return (item.Text("inventoryId") ?? item.Text("slot")) switch
        {
            "Weapon" or "Weapon1" => GearSlot.Weapon1,
            "Offhand" or "Offhand1" => GearSlot.Offhand1,
            "Weapon2" => GearSlot.Weapon2,
            "Offhand2" => GearSlot.Offhand2,
            "Weapon3" => GearSlot.Weapon3,
            "Offhand3" => GearSlot.Offhand3,
            "Helm" or "Helm1" => GearSlot.Helmet,
            "BodyArmour" or "BodyArmour1" => GearSlot.BodyArmour,
            "Gloves" or "Gloves1" => GearSlot.Gloves,
            "Boots" or "Boots1" => GearSlot.Boots,
            "Amulet" or "Amulet1" => GearSlot.Amulet,
            "Ring" or "Ring1" => GearSlot.Ring1,
            "Ring2" => GearSlot.Ring2,
            "Ring3" => GearSlot.Ring3,
            "Belt" or "Belt1" => GearSlot.Belt,
            "Flask" or "Flask1" => x switch
            {
                0 => GearSlot.LifeFlask,
                1 => GearSlot.ManaFlask,
                2 => GearSlot.Charm1,
                3 => GearSlot.Charm2,
                4 => GearSlot.Charm3,
                _ => null,
            },
            _ => null,
        };
    }

    /// <summary>The item the way the game copies it, since that is how gear is saved and compared.</summary>
    private string? ReadItem(JsonElement entry)
    {
        var item = entry.At("uniqueItem") ?? entry.At("commonItem") ?? entry.At("item") ?? entry;
        if (item.ValueKind != JsonValueKind.Object) return null;

        var names = new[] { item.Text("baseType"), item.Text("typeLine"), item.Text("baseName"), item.Text("base"), item.Text("name") }.OfType<string>().Select(StatText.Clean).ToList();
        var unique = gameData.FindUnique(item.Text("name"));
        var baseType = names.Select(gameData.FindBase).FirstOrDefault(x => x != null) ?? gameData.FindBase(unique?.BaseType);
        if (baseType == null) return null;

        var isUnique = unique != null || entry.At("uniqueItem") != null || item.IsTrue("isUnique");
        var name = unique?.Name ?? item.Text("name") ?? baseType.Name;
        var rarity = isUnique ? "Unique" : item.Text("rarity") ?? (name == baseType.Name ? "Magic" : "Rare");
        var stats = ReadStats(entry).Concat(entry.Equals(item) ? [] : ReadStats(item)).ToList();
        if (stats.Count == 0) stats = ReadStats(item).ToList();

        var text = new StringBuilder($"Item Class: {baseType.ItemClass}\nRarity: {rarity}\n{name}\n");
        if (name != baseType.Name) text.Append(baseType.Name).Append('\n');

        Section(ReadProperties(item).Where(x => x.Value.Length > 0).Select(x => $"{x.Name}: {x.Value}"));
        var level = item.Number("requiredLevel") ?? baseType.Level;
        var needs = baseType.Requirements;
        Section(level > 1 || !needs.IsZero
            ? new[]
            {
                "Requirements:",
                level > 1 ? $"Level: {level}" : null,
                needs.Strength > 0 ? $"Str: {needs.Strength}" : null,
                needs.Dexterity > 0 ? $"Dex: {needs.Dexterity}" : null,
                needs.Intelligence > 0 ? $"Int: {needs.Intelligence}" : null,
            }.OfType<string>()
            : []);
        var sockets = Math.Max(item.Items("sockets").Count(), Math.Max(entry.Items("runes").Count(), item.Items("socketedItems").Count()));
        Section(sockets > 0 ? [$"Sockets: {string.Join(' ', Enumerable.Repeat("S", sockets))}"] : []);
        Section([$"Item Level: {item.Number("ilvl") ?? item.Number("itemLevel") ?? baseType.Level}"]);
        Section(stats.Where(x => x.IsImplicit).Select(x => x.Text + " (implicit)"));
        Section(stats.Where(x => !x.IsImplicit).Select(x => x.Text));
        return text.ToString().TrimEnd();

        void Section(IEnumerable<string> lines)
        {
            var content = string.Join('\n', lines);
            if (content.Length > 0) text.Append("--------\n").Append(content).Append('\n');
        }
    }

    /// <summary>All lists of stats: "explicitMods", "implicitDescriptions", "runeMods" and whatever else there is.</summary>
    private static IEnumerable<(string Text, bool IsImplicit)> ReadStats(JsonElement item)
    {
        foreach (var property in item.EnumerateObject().Where(x => x.Value.ValueKind == JsonValueKind.Array && StatListExpression().IsMatch(x.Name)))
        {
            foreach (var stat in property.Value.EnumerateArray())
            {
                var text = stat.ValueKind switch
                {
                    JsonValueKind.String => stat.GetString(),
                    JsonValueKind.Object => stat.Text("description") ?? stat.Text("text") ?? stat.Text("name"),
                    _ => null,
                };
                foreach (var line in RichText.FromHtml(text ?? "").Split('\n').Select(StatText.Clean).Where(x => x.Length > 0)) yield return (line, property.Name.StartsWith("implicit", StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    /// <summary>The lines at the top of an item: { "name": "[Evasion|Evasion Rating]", "values": [ [ "129", 0 ] ] }.</summary>
    private static IEnumerable<(string Name, string Value)> ReadProperties(JsonElement item) => item.Items("properties")
        .Where(x => x.Text("name") != null)
        .Select(x => (StatText.Clean(x.Text("name")!), string.Join(", ", x.Items("values").Select(value => value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0 ? value[0].ToString() : value.ToString()))));

    #endregion

    #region Outline

    /// <summary>
    /// Writes down which names the data has, for the parts that could not be read. Values are only written for the character itself.
    /// </summary>
    private static string Describe(JsonElement root, string? name)
    {
        var lines = new List<string>();
        var owners = name == null ? [] : root.Objects().Where(x => IsNamed(x, name)).Take(3).ToList();
        foreach (var owner in owners) Add(owner, "character", 0, true);

        foreach (var list in root.Items("lists")) lines.Add($"list {list.Text("path")} ({list.Items("ids").Count()}): {string.Join(", ", list.Items("ids").Take(3))}");

        Add(root, "page", 0, false);
        return string.Join('\n', lines);

        void Add(JsonElement item, string path, int depth, bool hasValues)
        {
            if (lines.Count >= MaximumOutlineLines) return;

            switch (item.ValueKind)
            {
                case JsonValueKind.Object when depth < MaximumOutlineDepth:
                    foreach (var property in item.EnumerateObject()) Add(property.Value, $"{path}.{property.Name}", depth + 1, hasValues);
                    break;
                case JsonValueKind.Array:
                    lines.Add($"{path}[{item.GetArrayLength()}]");
                    if (item.GetArrayLength() > 0 && depth < MaximumOutlineDepth) Add(item[0], $"{path}[0]", depth + 1, hasValues);
                    break;
                default:
                    var value = item.ToString();
                    lines.Add(hasValues ? $"{path} = {(value.Length > 80 ? value[..80] : value)}" : $"{path}: {item.ValueKind}");
                    break;
            }
        }
    }

    #endregion

    [GeneratedRegex(@"^Level (\d{1,3})$", RegexOptions.IgnoreCase)]
    private static partial Regex LevelExpression();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberExpression();

    [GeneratedRegex(@"^(?!flavour|priority|utility).*(mods?|modifiers|descriptions|stats)$", RegexOptions.IgnoreCase)]
    private static partial Regex StatListExpression();
}
