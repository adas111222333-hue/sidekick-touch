using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads a build guide out of the data that Mobalytics puts into its pages.
/// </summary>
/// <remarks>
/// A page holds the state of the site as JSON. In it is a document with "data" (the build with its variants: skill gems, passive trees, equipment)
/// and "content" (the texts, and the names of the variants). The site has no documented format and changes it, so every part is optional here
/// and a part that can't be read ends up as a warning, not as an error.
/// </remarks>
internal sealed partial class MobalyticsParser(BuildGameData gameData, RewardMatcher rewards, ILogger<MobalyticsParser> logger)
{
    /// <summary>Reads a page.</summary>
    /// <param name="url">The address of the page.</param>
    /// <param name="content">What the page script returned, or the HTML.</param>
    /// <returns>The guide without level ranges, or how it failed.</returns>
    public (BuildGuide? Guide, ImportStatus Status) Parse(string url, string content)
    {
        content = Unwrap(content.Trim());
        var tabs = new Dictionary<string, string>(StringComparer.Ordinal);
        var tabOrder = new List<string>();
        string? title = null;
        if (!content.StartsWith('{'))
        {
            if (FindState(content) is not { } state) return (null, ImportStatus.NoGuideOnPage);

            title = HeadingExpression().Match(content) is { Success: true } heading ? RichText.FromHtml(heading.Groups[1].Value) : null;
            foreach (Match match in TabExpression().Matches(content))
            {
                var name = RichText.FromHtml(match.Groups[2].Value).Split('\n')[0].Trim();
                var key = WebUtility.HtmlDecode(match.Groups[1].Value);
                if (name.Length is > 0 and <= 80 && tabs.TryAdd(key, name)) tabOrder.Add(key);
            }

            content = state;
        }

        try
        {
            using var parsed = JsonDocument.Parse(content, new JsonDocumentOptions
            {
                MaxDepth = 512,
            });
            var root = parsed.RootElement;
            if (root.Number("sidekick") != null)
            {
                url = root.Text("url") ?? url;
                title = root.Text("title");

                // The player went from page to page inside the site, the data is still the one of the first page.
                if (root.Text("loaded") is { } loaded && MobalyticsUrl.GetSlug(loaded) != MobalyticsUrl.GetSlug(url)) return (null, ImportStatus.NeedsReload);

                if (root.At("tabs") is { ValueKind: JsonValueKind.Object } names)
                {
                    foreach (var tab in names.EnumerateObject().Where(x => x.Value.ValueKind == JsonValueKind.String)) tabs.TryAdd(tab.Name, tab.Value.GetString()!);
                }

                // Objects in a browser put names that are numbers first, so the order is a list of its own.
                tabOrder.AddRange(root.Items("tabOrder").Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!));
            }

            if (FindDocument(root) is not { } found) return (null, ImportStatus.NoGuideOnPage);

            var cards = root.Items("cards").Where(x => x.Text("name") != null).DistinctBy(x => NameKey.Of(x.Text("name"))).ToDictionary(x => NameKey.Of(x.Text("name")), MobalyticsValues.ReadWeaponSets);
            return (WithWeaponSets(Read(url, title, found.Document, found.Data, tabs, tabOrder, new References(root)), cards), ImportStatus.Success);
        }
        catch (JsonException)
        {
            return (null, ImportStatus.Failed);
        }
    }

    /// <summary>Some browsers return the script's text once more as JSON, in quotes.</summary>
    /// <param name="content">What the browser returned.</param>
    internal static string Unwrap(string content)
    {
        if (!content.StartsWith('"')) return content;

        try
        {
            return JsonSerializer.Deserialize<string>(content)?.Trim() ?? "";
        }
        catch (JsonException)
        {
            return content;
        }
    }

    /// <summary>The data in the HTML of a page, or null.</summary>
    /// <param name="html">The HTML.</param>
    internal static string? FindState(string html)
    {
        var start = html.IndexOf("__PRELOADED_STATE__", StringComparison.Ordinal);
        if (start < 0) return null;

        start = html.IndexOf('{', start);
        var end = start < 0 ? -1 : html.IndexOf("</script>", start, StringComparison.OrdinalIgnoreCase);
        if (end < 0) return null;

        // More code can follow in the same script, so only the first value counts.
        var bytes = Encoding.UTF8.GetBytes(html[start..end]);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
        {
            MaxDepth = 512,
        });
        try
        {
            reader.Read();
            reader.Skip();
            return Encoding.UTF8.GetString(bytes.AsSpan(0, (int)reader.BytesConsumed));
        }
        catch (JsonException)
        {
            return html[start..end].TrimEnd().TrimEnd(';');
        }
    }

    /// <summary>The address that a saved page says it has, or null.</summary>
    /// <param name="html">The HTML.</param>
    internal static string? FindAddress(string html) => AddressExpression().Match(html) is { Success: true } match && MobalyticsUrl.IsGuide(WebUtility.HtmlDecode(match.Groups[1].Value))
        ? WebUtility.HtmlDecode(match.Groups[1].Value)
        : null;

    /// <summary>
    /// Finds the document of the page. Lists of similar guides are documents too, so the one with texts and the most variants is it.
    /// </summary>
    private static (JsonElement Document, JsonElement Data)? FindDocument(JsonElement root)
    {
        (JsonElement Document, JsonElement Data)? best = null;
        var bestScore = 0;
        foreach (var item in root.Objects())
        {
            var build = item.Items("buildVariants", "values").Any() ? item : item.At("data") is { } inner && inner.Items("buildVariants", "values").Any() ? inner : (JsonElement?)null;
            if (build is not { } data) continue;

            var variants = data.Items("buildVariants", "values").Count(x => x.At("skillGems") != null || x.At("passiveTree") != null || x.At("equipment") != null);
            var score = 1 + variants + (item.Items("content").Any() ? 100 : 0);
            if (score <= bestScore) continue;

            best = (item, data);
            bestScore = score;
        }

        return best;
    }

    private BuildGuide Read(string url, string? title, JsonElement document, JsonElement data, Dictionary<string, string> tabs, List<string> tabOrder, References references)
    {
        var warnings = new List<string>();
        var widgets = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var widget in document.Items("content").Select(references.Resolve))
        {
            if (widget.Id() is { } key) widgets.TryAdd(key, widget);
        }

        var values = data.Items("buildVariants", "values").Select(references.Resolve).ToList();
        var ids = values.Select(x => x.Id()).OfType<string>().ToHashSet();

        // Other tabs on the page can have the same ids, they are often only 0, 1 and 2. The tabs of the builds are those with the most in common.
        var infos = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var item in widgets.Values
                     .Select(x => x.Items("data", "childrenVariants").Select(references.Resolve).ToList())
                     .OrderByDescending(x => x.Count(item => item.Id() is { } key && ids.Contains(key)))
                     .SelectMany(x => x))
        {
            if (item.Id() is { } key) infos.TryAdd(key, item);
        }

        // The builds are kept in the order they were made. The one the author chose is that of the tabs.
        var order = infos.Keys.Concat(tabOrder).Distinct().ToList();
        var known = ids.Where(order.Contains).ToHashSet();

        // A build without a known id gets the tab that is left over, when there is one for each.
        var leftOver = new Queue<string>((infos.Count > 0 ? infos.Keys : order.AsEnumerable()).Where(x => !known.Contains(x)));
        if (leftOver.Count != values.Count(x => x.Id() is not { } key || !known.Contains(key))) leftOver.Clear();
        var variants = values
            .Select((variant, index) => (Variant: variant, Id: variant.Id(), Index: index))
            .Select(x => (x.Variant, x.Id, x.Index, Tab: x.Id != null && known.Contains(x.Id) ? x.Id : leftOver.TryDequeue(out var tab) ? tab : null))
            .Select(x => (x.Variant, Id: x.Id ?? x.Tab ?? (x.Index + 1).ToString(CultureInfo.InvariantCulture), x.Tab))
            .OrderBy(x => x.Tab != null ? order.IndexOf(x.Tab) : int.MaxValue);

        var usedWidgets = new HashSet<string>();
        var stages = new List<BuildStage>();
        foreach (var (variant, id, tab) in variants)
        {
            var number = stages.Count + 1;
            var info = tab == null ? default : infos.GetValueOrDefault(tab);
            var name = info.Text("title") ?? variant.Text("name") ?? variant.Text("title") ?? (tab == null ? null : tabs.GetValueOrDefault(tab)) ?? $"Stage {number}";
            var stageId = stages.Any(x => x.Id == id) ? $"{id}-{number}" : id;
            var texts = new List<GuideNote>();
            try
            {
                if (RichText.ReadJson(info.At("description")) is { Text.Length: > 0 } text) texts.Add(text.ToNote(name));

                // Some texts belong to several stages, so each stage starts anew.
                var usedHere = new HashSet<string>();
                texts.AddRange(ReadWidgets(info, widgets, usedHere));
                usedWidgets.UnionWith(usedHere);
                stages.Add(ReadStage(variant, stageId, name, texts, warnings));
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException or ArgumentException or KeyNotFoundException or IndexOutOfRangeException)
            {
                // One strange variant must not take the others away. It stays in the list with its texts, so nobody wonders where it is.
                logger.LogError(e, "[Builds] The variant {Name} could not be read.", name);
                warnings.Add($"{name}: this stage could not be read, only its texts are here.");
                stages.Add(new BuildStage
                {
                    Id = stageId,
                    Name = name,
                    Notes = texts,
                });
            }
        }

        if (stages.All(x => x.Skills.Count == 0)) warnings.Add("No skill gems were found in this guide.");
        if (stages.All(x => x.Passives.Count == 0)) warnings.Add("No passive tree was found in this guide.");
        if (stages.All(x => x.Gear.Count == 0)) warnings.Add("No equipment was found in this guide.");

        var tags = document.Items("tags", "data").Select(references.Resolve).ToList();
        var address = MobalyticsUrl.IsGuide(url) ? MobalyticsUrl.Normalize(url) : url;
        var author = document.At("author") is { } person ? references.Resolve(person).Text("name") : null;
        return new BuildGuide
        {
            Id = "mobalytics-" + (MobalyticsUrl.GetSlug(address) ?? NameKey.Of(data.Text("name"))),
            Name = data.Text("name") ?? CleanTitle(title) ?? "Mobalytics build",
            Author = author ?? MobalyticsUrl.GetAuthor(address),
            Url = address,
            Source = GuideSource.Mobalytics,
            ClassName = GetTag("class"),
            Ascendancy = GetTag("ascendancy"),
            GameVersion = GetTag("patch"),
            Notes = widgets.Where(x => !usedWidgets.Contains(x.Key)).SelectMany(x => ReadWidget(x.Value)).ToList(),
            Stages = stages,
            RewardChoices = data.Items("questRewards", "quests").Select(ReadReward).OfType<GuideRewardChoice>().ToList(),
            PathOfBuildingCode = data.Text("pobCode"),
            Warnings = warnings,
        };

        string? GetTag(string group) => tags.Where(x => x.Text("groupSlug") == group).Select(x => x.Text("name")).FirstOrDefault();
    }

    /// <summary>Adds the weapon sets that the page shows, when none of them could be read from the data. A skill stays in its set in all variants.</summary>
    private static BuildGuide WithWeaponSets(BuildGuide guide, Dictionary<string, WeaponSets> shown)
    {
        if (shown.Count == 0 || guide.Stages.Any(x => x.Skills.Any(skill => skill.WeaponSets != WeaponSets.None))) return guide;

        return guide with
        {
            Stages = guide.Stages.Select(stage => stage with
            {
                Skills = stage.Skills.Select(skill => skill with
                {
                    WeaponSets = shown.GetValueOrDefault(NameKey.Of(skill.Name)),
                }).ToList(),
            }).ToList(),
        };
    }

    private static string? CleanTitle(string? title) => title != null && TitleExpression().Replace(title, "").Trim() is { Length: > 0 } text ? text : null;

    /// <summary>The texts of all parts inside another one. Boxes can hold more boxes.</summary>
    private static List<GuideNote> ReadWidgets(JsonElement box, Dictionary<string, JsonElement> widgets, HashSet<string> used)
    {
        var result = new List<GuideNote>();
        foreach (var child in box.Items("childrenIds").Where(x => x.ValueKind is JsonValueKind.String or JsonValueKind.Number).Select(x => x.ToString()))
        {
            if (!widgets.TryGetValue(child, out var widget) || !used.Add(child)) continue;

            result.AddRange(ReadWidget(widget));
            if (widget.At("data") is not { } data) continue;

            result.AddRange(ReadWidgets(data, widgets, used));
            foreach (var part in data.Items("childrenVariants"))
            {
                // Tabs inside a stage, like one for each kind of item.
                if (RichText.ReadJson(part.At("description")) is { Text.Length: > 0 } text) result.Add(text.ToNote(part.Text("title") ?? "Notes"));
                result.AddRange(ReadWidgets(part, widgets, used));
            }
        }

        return result;
    }

    /// <summary>The texts of a part of the page. Every kind of part has its own names for them.</summary>
    private static IEnumerable<GuideNote> ReadWidget(JsonElement widget)
    {
        if (widget.At("data") is not { ValueKind: JsonValueKind.Object } data) yield break;

        var type = widget.Text("__typename") ?? "";
        var (topic, name) = type.Contains("SkillGems", StringComparison.Ordinal) ? (GuideTopic.Skills, "Skills")
            : type.Contains("PassiveTree", StringComparison.Ordinal) ? (GuideTopic.Passives, "Passives")
            : type.Contains("Equipment", StringComparison.Ordinal) ? (GuideTopic.Gear, "Gear")
            : (GuideTopic.General, "Notes");
        var title = data.Text("title");

        var hasSimple = data.At("simplifiedContent") != null;
        foreach (var property in data.EnumerateObject())
        {
            var field = property.Name.ToLowerInvariant();
            if (field == "content" && hasSimple) continue;
            if (!field.Contains("description") && !field.Contains("content") && field is not ("strengths" or "weaknesses")) continue;

            // Strengths and weaknesses can be a list of texts.
            var text = property.Value.ValueKind switch
            {
                JsonValueKind.Object or JsonValueKind.String => RichText.ReadJson(property.Value),
                JsonValueKind.Array when field is "strengths" or "weaknesses" => RichText.FindLinks(string.Join('\n', property.Value.EnumerateArray().Select(x => RichText.FromJson(x.ValueKind == JsonValueKind.Object && x.Text("text") is not null ? x.At("text") : x)).Where(x => x.Length > 0).Select(x => $"- {x}"))),
                _ => null,
            };
            if (text is { Text.Length: > 0 }) yield return text.ToNote(field is "strengths" or "weaknesses" ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(field) : title ?? name, topic);
        }
    }

    private BuildStage ReadStage(JsonElement variant, string id, string name, List<GuideNote> texts, List<string> warnings)
    {
        var passives = new MobalyticsPassives(gameData);
        passives.Read(variant);
        if (passives.Unknown > 0) warnings.Add($"{name}: {passives.Unknown} passives are not in the current tree. The guide may be for an older version of the game.");

        var skills = variant.Items("skillGems", "gems").Select(x => ReadSkill(x, variant)).OfType<StageSkill>().ToList();
        var unknownGems = skills.SelectMany(x => x.Supports.Where(s => s.GemId == null).Select(s => s.Name).Concat(x.GemId == null ? [x.Name] : [])).Distinct().ToList();
        if (unknownGems.Count > 0) warnings.Add($"{name}: unknown gems {string.Join(", ", unknownGems.Take(6))}.");

        var gear = new MobalyticsGear(gameData);
        var equipment = variant.At("equipment") ?? default;
        var items = gear.Read(equipment);
        return new BuildStage
        {
            Id = id,
            Name = name,
            Notes = texts,
            Skills = skills,
            Passives = passives.Passives,
            AscendancyPassives = AscendancyOrder.Apply(passives.AscendancyPassives, texts, gameData),
            OtherTrees = passives.OtherTrees,
            GemPriority = ReadGemPriority(variant),
            Gear = GearText.AddNotesFromTexts(GearText.AddStatsFromNotes(items, texts), texts),
            GearPriority = MobalyticsGear.ReadPriority(equipment, items),
            Jewels = GearText.AddNotesFromTexts(variant.Items("passiveTree", "jewels").Select(gear.ReadJewel).ToList(), texts),
            SpiritBudget = variant.At("skillGems") is { } gems ? MobalyticsValues.ReadSpirit(gems) : null,
        };
    }

    private List<PriorityGem> ReadGemPriority(JsonElement variant)
    {
        var result = new List<PriorityGem>();
        foreach (var item in variant.Items("skillGems", "priorityGems"))
        {
            var slug = item.Text("gemSlug") ?? item.Text("slug");
            var name = item.Text("name");
            if (slug == null && name == null) continue;

            var gem = gameData.FindGem(slug) ?? gameData.FindGem(name);
            var parent = item.Text("parentActiveSkillGemSlug");
            result.Add(new PriorityGem(gem?.Id, gem?.Name ?? name ?? MobalyticsValues.ToName(slug!), parent == null || parent == slug ? null : gameData.FindGem(parent)?.Name ?? MobalyticsValues.ToName(parent)));
        }

        return result.DistinctBy(x => (x.Name, x.ForSkill)).ToList();
    }

    private StageSkill? ReadSkill(JsonElement group, JsonElement variant)
    {
        var active = group.At("activeSkill") ?? default;
        var slug = active.Text("gemSlug") ?? active.Text("slug");
        if (slug == null && active.Text("name") == null) return null;

        // The site also has a list of all gems in the order to get them.
        var priority = variant.Items("skillGems", "priorityGems")
            .Where(x => x.Text("parentActiveSkillGemSlug") is not { } parent || parent == slug)
            .Select(x => x.Text("gemSlug") ?? "")
            .ToList();
        var supports = group.Items("subSkills")
            .Select((x, index) => (Support: ReadSupport(x), Order: priority.IndexOf(x.Text("gemSlug") ?? "-") is >= 0 and var place ? place : 1000 + index))
            .Where(x => x.Support != null)
            .OrderBy(x => x.Order)
            .Select(x => x.Support!)
            .ToList();

        var gem = gameData.FindGem(slug) ?? gameData.FindGem(active.Text("name"));
        return new StageSkill
        {
            GemId = gem?.Id,
            Name = gem?.Name ?? active.Text("name") ?? MobalyticsValues.ToName(slug!),
            Kind = gem?.Kind ?? GemKind.Unknown,
            GemLevel = active.Number("level") is > 0 and <= 40 and var level ? level : null,
            WeaponSets = MobalyticsValues.ReadWeaponSets(group) | MobalyticsValues.ReadWeaponSets(active),
            Spirit = MobalyticsValues.ReadSpirit(group) ?? MobalyticsValues.ReadSpirit(active),
            Note = MobalyticsValues.ReadNote(active) ?? MobalyticsValues.ReadNote(group),
            Supports = supports,
        };
    }

    private StageSupport? ReadSupport(JsonElement item)
    {
        var slug = item.Text("gemSlug") ?? item.Text("slug");
        if (slug == null && item.Text("name") == null) return null;

        var gem = gameData.FindGem(slug) ?? gameData.FindGem(item.Text("name"));
        return new StageSupport
        {
            GemId = gem?.Id,
            Name = gem?.Name ?? item.Text("name") ?? MobalyticsValues.ToName(slug!),
            Kind = gem?.Kind ?? GemKind.Unknown,
            Note = MobalyticsValues.ReadNote(item),
        };
    }

    private GuideRewardChoice? ReadReward(JsonElement item)
    {
        var quest = item.At("quest") ?? default;
        var reward = item.At("reward") ?? default;
        var text = reward.Text("bakedDescription") ?? string.Join(", ", reward.Items("modifiers").Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()));
        if (string.IsNullOrWhiteSpace(text)) text = reward.Text("name") ?? "";
        if (text.Length == 0) return null;

        text = RichText.FromHtml(text).Replace("\n", ", ");
        var (rewardId, option) = rewards.Find(quest.Text("area"), quest.Text("act"), text);
        return new GuideRewardChoice
        {
            RewardId = rewardId,
            OptionIndex = option,
            QuestName = quest.Text("name") ?? reward.Text("name") ?? "",
            Act = quest.Text("act"),
            Area = quest.Text("area"),
            RewardText = text,
        };
    }

    [GeneratedRegex("data-key=\"([^\"]+)\"[^>]*>(.{0,2000}?)</(?:button|div|a|li)>", RegexOptions.Singleline)]
    private static partial Regex TabExpression();

    [GeneratedRegex("<(?:link[^>]*?rel=\"canonical\"[^>]*?href|meta[^>]*?property=\"og:url\"[^>]*?content)=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex AddressExpression();

    [GeneratedRegex("<h1[^>]*>(.*?)</h1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex HeadingExpression();

    [GeneratedRegex(@"^PoE ?2\s+|\s*-\s*PoE ?2.*$", RegexOptions.IgnoreCase)]
    private static partial Regex TitleExpression();
}
