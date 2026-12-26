using System.Text.Json;
using Sidekick.Builds.Data;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Import;

/// <summary>
/// Reads the equipment and jewels of a build variant on Mobalytics.
/// </summary>
internal sealed class MobalyticsGear(BuildGameData gameData)
{
    private static readonly (string Name, GearSlot Slot)[] Slots =
    [
        ("helmet", GearSlot.Helmet),
        ("body", GearSlot.BodyArmour),
        ("gloves", GearSlot.Gloves),
        ("boots", GearSlot.Boots),
        ("amulet", GearSlot.Amulet),
        ("leftRing", GearSlot.Ring1),
        ("rightRing", GearSlot.Ring2),
        ("extraRing", GearSlot.Ring3),
        ("belt", GearSlot.Belt),
        ("flask1", GearSlot.LifeFlask),
        ("flask2", GearSlot.ManaFlask),
        ("charm1", GearSlot.Charm1),
        ("charm2", GearSlot.Charm2),
        ("charm3", GearSlot.Charm3),
    ];

    private static readonly GearSlot[] MainHands = [GearSlot.Weapon1, GearSlot.Weapon2, GearSlot.Weapon3];

    private static readonly GearSlot[] OffHands = [GearSlot.Offhand1, GearSlot.Offhand2, GearSlot.Offhand3];

    /// <summary>All filled slots, with what the site has in them.</summary>
    /// <param name="equipment">The equipment of a variant or a character.</param>
    public static IEnumerable<(GearSlot Slot, JsonElement Entry)> GetEntries(JsonElement equipment)
    {
        var hands = new List<(GearSlot Slot, JsonElement Entry)>();
        for (var set = 0; set < 3; set++)
        {
            if (equipment.At("mainHand", $"set{set + 1}") is { } main) hands.Add((MainHands[set], main));
            if (equipment.At("offHand", $"set{set + 1}") is { } off) hands.Add((OffHands[set], off));
        }

        if (hands.Count == 0)
        {
            if (equipment.At("mainHand") is { } main) hands.Add((GearSlot.Weapon1, main));
            if (equipment.At("offHand") is { } off) hands.Add((GearSlot.Offhand1, off));
        }

        return hands.Concat(Slots.Where(x => equipment.At(x.Name) != null).Select(x => (x.Slot, equipment.At(x.Name)!.Value)));
    }

    /// <summary>Reads all slots.</summary>
    /// <param name="equipment">The equipment of the variant.</param>
    public IReadOnlyList<StageItem> Read(JsonElement equipment)
    {
        var notes = equipment.Items("priorityList")
            .Select(x => (Slot: x.Text("type"), Name: x.Text("name"), Note: GetText(x)))
            .Where(x => x.Note.Length > 0)
            .ToList();
        var result = new List<StageItem>();
        for (var set = 0; set < 3; set++)
        {
            Add(equipment.At("mainHand", $"set{set + 1}"), MainHands[set], "mainHand");
            Add(equipment.At("offHand", $"set{set + 1}"), OffHands[set], "offHand");
        }

        // Without weapon sets the item is right in the slot.
        if (result.Count == 0)
        {
            Add(equipment.At("mainHand"), GearSlot.Weapon1, "mainHand");
            Add(equipment.At("offHand"), GearSlot.Offhand1, "offHand");
        }

        foreach (var (name, slot) in Slots) Add(equipment.At(name), slot, name);
        return result;

        void Add(JsonElement? entry, GearSlot slot, string name)
        {
            if (entry is not { } value || ReadItem(value, slot) is not { } item) return;

            // Notes are per item. A note of the slot is only used when it can't be about another item in the same slot.
            var ofSlot = notes.Where(x => x.Slot == name).ToList();
            var note = ofSlot.Where(x => x.Name != null && NameKey.Of(x.Name) == NameKey.Of(item.GetTitle())).Select(x => x.Note).FirstOrDefault() ?? (ofSlot is [{ Name: null }] ? ofSlot[0].Note : null);
            result.Add(item with
            {
                Note = item.Note ?? note,
            });
        }
    }

    /// <summary>Reads the slots in the order the author says to get them.</summary>
    /// <param name="equipment">The equipment of the variant.</param>
    public static IReadOnlyList<GearSlot> ReadPriority(JsonElement equipment) => equipment.Items("priorityList").Select(x => ToSlot(x.Text("type"))).OfType<GearSlot>().Distinct().ToList();

    /// <summary>Reads a jewel in the passive tree.</summary>
    /// <param name="item">The jewel.</param>
    public StageJewel ReadJewel(JsonElement item)
    {
        var slug = item.Text("jewelSlug") ?? "";
        var uniqueName = item.IsTrue("isUnique") ? FindUniqueJewel(item, slug) : null;
        return new StageJewel
        {
            NodeId = gameData.FindPassive(item.Text("nodeSlug"))?.Id,
            UniqueName = uniqueName,
            BaseType = uniqueName != null ? gameData.FindUnique(uniqueName)?.BaseType : ToJewelBase(slug),
            Stats = item.Items("prefixSlugs").Concat(item.Items("suffixSlugs"))
                .Select(MobalyticsValues.GetSlug)
                .OfType<string>()
                .SelectMany(gameData.FindJewelStat)
                .Select(x => GearText.ToStat(x))
                .ToList(),
            Note = MobalyticsValues.ReadNote(item),
        };
    }

    private StageItem? ReadItem(JsonElement entry, GearSlot slot)
    {
        var item = entry.At("uniqueItem") ?? entry.At("commonItem") ?? entry.At("item");
        if (item is not { } value) return null;

        var name = value.Text("name");
        var unique = gameData.FindUnique(name);
        var isUnique = value.IsTrue("isUnique") || entry.At("uniqueItem") != null || unique != null;
        var baseType = gameData.FindBase(unique?.BaseType ?? name);
        if (slot is GearSlot.LifeFlask or GearSlot.ManaFlask)
        {
            // The two flask slots are only numbered, and authors put the mana flask first now and then.
            slot = baseType?.ItemClass switch
            {
                "Life Flasks" => GearSlot.LifeFlask,
                "Mana Flasks" => GearSlot.ManaFlask,
                _ => slot,
            };
        }

        return new StageItem
        {
            Slot = slot,
            UniqueName = isUnique ? unique?.Name ?? name : null,
            BaseType = baseType?.Name ?? unique?.BaseType ?? (isUnique ? null : name),
            ItemClass = baseType?.ItemClass ?? unique?.ItemClass,

            // The site prints all stats of a unique. Those come with it, so they are nothing to look for.
            Stats = isUnique ? [] : value.Items("explicitDescriptions").Select(ReadStat).OfType<WantedStat>().ToList(),
            Runes = entry.Items("runes").Select(MobalyticsValues.GetSlug).OfType<string>().Select(x => gameData.FindRuneName(x) ?? MobalyticsValues.ToName(x.Replace("soulcore-", ""))).ToList(),
            Anointment = ReadAnointment(entry.At("anointment")),
            Note = MobalyticsValues.ReadNote(entry) ?? MobalyticsValues.ReadNote(value),
        };
    }

    private static string GetText(JsonElement item) => string.Join("\n", new[]
    {
        RichText.FromJson(item.At("description")),
        RichText.FromJson(item.At("notes")),
    }.Where(x => x.Length > 0).Distinct());

    private static WantedStat? ReadStat(JsonElement item)
    {
        var text = item.ValueKind == JsonValueKind.String ? item.GetString() : item.Text("description") ?? item.Text("text");
        return string.IsNullOrWhiteSpace(text) ? null : GearText.ToStat(RichText.FromHtml(text).Replace("\n", ", "), item.IsTrue("mustHave"));
    }

    private string? ReadAnointment(JsonElement? item)
    {
        if (item is not { } value) return null;

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : value.Text("name") ?? value.Text("slug");
        if (string.IsNullOrWhiteSpace(text)) return null;

        // The name of the passive is at the end, after the oils: "anointment-ire_ire_guilt_vile-wounds".
        for (var part = text; part.Length > 0;)
        {
            if (gameData.FindNotable(part) is { } node) return node.Name;

            var cut = part.IndexOfAny(['-', '_']);
            if (cut < 0) break;

            part = part[(cut + 1)..];
        }

        return MobalyticsValues.ToName(text.Replace("anointment-", "").Split('_')[^1]);
    }

    private string? FindUniqueJewel(JsonElement item, string slug)
    {
        if (gameData.FindUnique(item.Text("name") ?? item.Text("jewelName")) is { } named) return named.Name;

        // "jewel-fouruniquejewel4-megalomaniac"
        for (var part = slug; part.Length > 0;)
        {
            if (gameData.FindUnique(part) is { } unique) return unique.Name;

            var cut = part.IndexOf('-');
            if (cut < 0) break;

            part = part[(cut + 1)..];
        }

        return slug.Length == 0 ? null : MobalyticsValues.ToName(slug.Split('-', 3)[^1]);
    }

    private static string? ToJewelBase(string slug) => slug.Replace("jewel-", "").ToLowerInvariant() switch
    {
        "jewelstr" or "ruby" => "Ruby",
        "jeweldex" or "emerald" => "Emerald",
        "jewelint" or "sapphire" => "Sapphire",
        "" => null,
        var text => MobalyticsValues.ToName(text),
    };

    private static GearSlot? ToSlot(string? name) => name switch
    {
        "mainHand" => GearSlot.Weapon1,
        "offHand" => GearSlot.Offhand1,
        _ => Slots.Where(x => x.Name == name).Select(x => (GearSlot?)x.Slot).FirstOrDefault(),
    };
}
