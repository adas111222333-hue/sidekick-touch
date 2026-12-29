#!/usr/bin/env python3
"""Makes the game data of Sidekick.Builds from a checkout of Path of Building for PoE2.

    git clone --depth 1 https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2 pob
    git clone --depth 1 https://github.com/repoe-fork/poe2 export        (optional, for runes, a few gems and other languages)
    python3 -I .touch/build-data/generate.py --pob pob --export export

It only reads the checkouts, nothing in them is run. Run it again for every new version of the game, then run the tests of Sidekick.Builds:
they check that the data still fits together. The campaign (Resources/campaign.json) is made by hand, see README.md next to this file.
"""
import argparse
import json
import math
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
OUT = HERE.parent.parent / "src" / "Sidekick.Builds" / "Resources"

# Area level from which the uncut support gems of tier 1 to 5 drop (drop_level of SupportGemUncut1 to 5 in the game's BaseItemTypes).
SUPPORT_TIER_LEVELS = [1, 16, 33, 45, 55]

# Areas Path of Building leaves out, but a character can be in: id, name, act (0 for the endgame), level, town.
EXTRA_AREAS = [("G_Endgame_Town", "The Ziggurat Refuge", 0, 65, True)]

# Path of Building's names of item types to the item class the game writes in the text of an item.
ITEM_CLASSES = {
    "Body Armour": "Body Armours", "Helmet": "Helmets", "Gloves": "Gloves", "Boots": "Boots", "Tower Shield": "Tower Shields",
    "Crest Shield": "Crest Shields", "Targe": "Targes", "Buckler": "Bucklers", "Focus": "Foci", "Quiver": "Quivers",
    "One Hand Mace": "One Hand Maces", "Two Hand Mace": "Two Hand Maces", "One Hand Sword": "One Hand Swords", "Two Hand Sword": "Two Hand Swords",
    "One Hand Axe": "One Hand Axes", "Two Hand Axe": "Two Hand Axes", "Quarterstaff": "Quarterstaves", "Crossbow": "Crossbows", "Bow": "Bows",
    "Spear": "Spears", "Talisman": "Talismans", "Dagger": "Daggers", "Claw": "Claws", "Flail": "Flails", "Trap": "Traps", "Wand": "Wands",
    "Staff": "Staves", "Sceptre": "Sceptres", "Ring": "Rings", "Amulet": "Amulets", "Belt": "Belts", "Charm": "Charms", "Jewel": "Jewels",
}


def read(path):
    return path.read_text(encoding="utf-8")


def text_of(block, key, default=None):
    match = re.search(r"\b" + key + r' = "((?:[^"\\]|\\.)*)"', block)
    return match.group(1).replace('\\"', '"').replace("\\n", "\n") if match else default


def number_of(block, key, default=0):
    match = re.search(r"\b" + key + r" = (-?\d+(?:\.\d+)?)", block)
    return float(match.group(1)) if "." in (match.group(1) if match else "") else int(match.group(1)) if match else default


def write_lines(name, head, key, rows):
    """One entry per line, so a new version of the game gives a readable diff."""
    path = OUT / name
    dump = lambda value: json.dumps(value, ensure_ascii=False, separators=(",", ":"))
    lines = ",\n".join(dump(row) for row in rows)
    fields = "".join(f'"{k}":{dump(v)},\n' for k, v in head.items())
    path.write_text("{" + fields + f'"{key}":[\n' + lines + "\n]}\n", encoding="utf-8", newline="\n")
    print(f"{name}: {len(rows)} entries, {path.stat().st_size // 1024} KB")


def art_of(path, folder):
    """The place of a picture in the game's files, without the parts that all of them have."""
    return path.removeprefix(folder).removesuffix(".dds") if path and path.startswith(folder) else None


def old_art(name, key, id_key):
    """The pictures from the last run. They stay when there is no export."""
    path = OUT / name
    return {row[id_key]: row["p"] for row in json.loads(read(path))[key] if "p" in row} if path.exists() else {}


# ------------------------------------------------------------------ gems
def skill_effects(data):
    """The granted effect of every gem: description, level requirements and what it reserves."""
    effects = {}
    for path in sorted((data / "Skills").glob("*.lua")):
        for match in re.finditer(r'\nskills\["([^"]+)"\] = \{(.*?)\n\}', read(path), re.S):
            body = match.group(2)
            levels = re.search(r"\n\tlevels = \{(.*?)\n\t\}", body, re.S)
            rows = re.findall(r"\[(\d+)\] = \{([^\n]*)\}", levels.group(1)) if levels else []
            rows = [row for _, row in sorted((int(number), row) for number, row in rows)]
            effects[match.group(1)] = {
                "description": text_of(body.split("\n\tlevels")[0], "description"),
                "types": set(re.findall(r"\[SkillType\.(\w+)\] = true", body.split("\n\tlevels")[0])),
                "levels": [number_of(row, "levelRequirement") for row in rows][:20],
                "spirit": [number_of(row, "spiritReservationFlat") for row in rows][:20],
                "reservation": number_of(rows[0], "reservationMultiplier") if rows else 0,
            }
    return effects


def gem_kind(gem_type, tags, effect):
    if gem_type == "Support":
        return "Support"
    if "meta" in tags:
        return "Meta"
    if "HasReservation" in effect["types"] and any(effect["spirit"]):
        return "Spirit"
    return "Active"


def missing_gems(export, known, levels):
    """The few gems Path of Building leaves out because it can't calculate them."""
    rows = []
    for key, gem in json.loads(read(export / "data" / "skill_gems.json")).items():
        base = gem.get("base_item") or {}
        name = base.get("display_name") or ""
        is_wanted = gem["crafting_level"] > 0 or gem.get("is_lineage")
        if key in known or not is_wanted or base.get("release_state") != "released" or "[DNT" in name or name in ("", "Coming Soon"):
            continue
        support = gem["gem_type"] == "support"
        tier = gem["crafting_level"]
        row = {"i": key, "e": (gem.get("grants_skills") or [""])[0], "n": name, "k": "Support" if support else "Active"}
        if tier:
            row["u"] = tier
            row["c"] = "Support" if support else "Spirit" if tier in (4, 8, 14) else "Skill"
        weights = [gem["requirement_weights"][attribute] for attribute in ("strength", "dexterity", "intelligence")]
        if any(weights):
            row["a"] = weights
        if gem.get("is_lineage"):
            row["t"] = ["Lineage"]
        if gem.get("support_text"):
            row["d"] = " ".join(clean([gem["support_text"]]))
        if not support:
            row["l"] = levels
        rows.append(row)
    return rows


def make_gems(data, export):
    effects = skill_effects(data)
    curves, rows = [], []
    for match in re.finditer(r'\n\t\["([^"]+)"\] = \{(.*?)\n\t\},', read(data / "Gems.lua"), re.S):
        block = match.group(2)
        gem_type, tier = text_of(block, "gemType"), number_of(block, "Tier")
        tags = set(re.findall(r"\n\t\t\t(\w+) = true", block))
        effect_id = text_of(block, "grantedEffectId")
        effect = effects.get(effect_id) or {"description": None, "types": set(), "levels": [], "spirit": [], "reservation": 0}
        kind = gem_kind(gem_type, tags, effect)
        row = {"i": text_of(block, "gameId") or match.group(1), "e": effect_id, "n": text_of(block, "name"), "k": kind}
        if tier:
            row["u"] = tier
            # Uncut skill gems make gems of level 1, 3, 5, 7, 9, 11 and 13, uncut spirit gems those of level 4, 8 and 14.
            row["c"] = "Support" if kind == "Support" else "Spirit" if tier in (4, 8, 14) else "Skill"
        weights = [number_of(block, key) for key in ("reqStr", "reqDex", "reqInt")]
        if any(weights):
            row["a"] = weights
        tag_text = [tag.strip() for tag in (text_of(block, "tagString") or "").split(",") if tag.strip()]
        if tag_text:
            row["t"] = tag_text
        weapons = [weapon.strip() for weapon in (text_of(block, "weaponRequirements") or "").split(",") if weapon.strip()]
        if weapons:
            row["w"] = weapons
        if text_of(block, "gemFamily"):
            row["f"] = text_of(block, "gemFamily")
        if effect["description"]:
            row["d"] = effect["description"]
        if kind != "Support" and effect["levels"]:
            levels = [max(1, level) for level in effect["levels"]]
            if levels not in curves:
                curves.append(levels)
            row["l"] = curves.index(levels)
        if any(effect["spirit"]):
            spirit = effect["spirit"]
            row["s"] = spirit[:1] if len(set(spirit)) == 1 else spirit
            if "MultipleReservation" in effect["types"]:
                row["m"] = clean([re.sub(r"\{[^}]*\}", "", text_of(block, "implicit"))])
        if effect["reservation"]:
            row["r"] = effect["reservation"]
        rows.append(row)
    known = {row["i"] for row in rows}
    if export:
        rows += missing_gems(export, known, 0)
    elif (OUT / "gems.json").exists():
        # Keep the few gems Path of Building doesn't have, like the runes below. The next run with the export cleans them up.
        rows += [row for row in json.loads(read(OUT / "gems.json"))["gems"] if row["i"] not in known]
    art = {key: art_of(gem.get("icon_dds_file"), "Art/2DArt/SkillIcons/") for key, gem in json.loads(read(export / "data" / "skill_gems.json")).items()} if export else old_art("gems.json", "gems", "i")
    for row in rows:
        if art.get(row["i"]):
            row["p"] = art[row["i"]]
    rows.sort(key=lambda row: (row["i"], row["e"]))
    if len(rows) < 900 or not any(row["k"] == "Spirit" for row in rows):
        sys.exit("The gem data has another form than expected, nothing was written.")
    write_lines("gems.json", {"supportLevels": SUPPORT_TIER_LEVELS, "levels": curves}, "gems", rows)


# ------------------------------------------------------------------ passives
def passive_kind(node):
    if "classesStart" in node:
        return "ClassStart"
    if node.get("isAscendancyStart"):
        return "AscendancyStart"
    if node.get("isJewelSocket") or node.get("containJewelSocket"):
        return "JewelSocket"
    if node.get("isKeystone"):
        return "Keystone"
    if node.get("ascendancyName"):
        return "AscendancyNotable" if node.get("isNotable") else "AscendancySmall"
    if node.get("isNotable"):
        return "Notable"
    return "Attribute" if node.get("isAttribute") else "Small"


def clean(stats):
    lines = [line for stat in stats for line in stat.replace("\\n", "\n").split("\n")]
    return [re.sub(r"\[(?:[^\]|]*\|)?([^\]]*)\]", r"\1", line).strip() for line in lines if line.strip()]


def make_passives(tree_folder, version):
    tree = json.loads(read(tree_folder / "tree.json"))
    nodes, groups, constants = tree["nodes"], tree["groups"], tree["constants"]
    skipped = {key for key, node in nodes.items() if node.get("isOnlyImage") or node.get("isQuestReward") or not node.get("name")}
    links = {}
    for key, node in nodes.items():
        for link in node.get("connections", []):
            other = str(link["id"])
            if other != key and other in nodes and key not in skipped and other not in skipped:
                links.setdefault(int(key), set()).add(int(other))
                links.setdefault(int(other), set()).add(int(key))

    rows, starts, ascendancy_starts = [], {}, {}
    for key, node in sorted(nodes.items(), key=lambda pair: int(pair[0])):
        if key in skipped:
            continue
        group = groups[str(node["group"])] if isinstance(groups, dict) else groups[node["group"] - 1]
        radius, angle = constants["orbitRadii"][node["orbit"]], constants["orbitAnglesByOrbit"][node["orbit"]][node["orbitIndex"]]
        x, y = group["x"] + math.sin(angle) * radius, group["y"] - math.cos(angle) * radius
        kind = passive_kind(node)
        row = {"i": int(key), "s": node["stringId"], "n": node["name"], "k": kind, "x": round(x), "y": round(y)}
        neighbours = sorted(links.get(int(key), ()))
        if neighbours:
            row["c"] = neighbours
        stats = clean(node.get("stats", []))
        if stats:
            row["t"] = stats
        if node.get("ascendancyName"):
            row["a"] = node["ascendancyName"]
        if node.get("isFreeAllocate") or node.get("isMultipleChoiceOption"):
            row["f"] = True
        lock = node.get("unlockConstraint") or {}
        if lock.get("nodes"):
            row["u"] = lock["nodes"]
        if lock.get("ascendancy"):
            row["o"] = lock["ascendancy"]
        options = node.get("options")
        if node.get("isSwitchable") and isinstance(options, dict):
            # The same passive with another name or other stats for one class.
            other = {name: [option.get("name", node["name"]), clean(option["stats"])] for name, option in options.items()
                     if option.get("stats") and (option.get("name", node["name"]) != node["name"] or clean(option["stats"]) != stats)}
            if other:
                row["v"] = other
        for name in node.get("classesStart", []):
            starts[name] = int(key)
        if kind == "AscendancyStart":
            ascendancy_starts[node["ascendancyName"]] = int(key)
        rows.append(row)

    classes = [{
        "n": item["name"], "s": starts[item["name"]], "a": [item["base_str"], item["base_dex"], item["base_int"]],
        "c": [{"i": asc["internalId"], "n": asc["name"], "s": ascendancy_starts.get(asc["name"]) or ascendancy_starts.get(asc.get("replace"), 0)}
              for asc in item["ascendancies"]],
    } for item in sorted(tree["classes"], key=lambda item: item["name"])]
    if len(rows) < 3000 or len(classes) < 8:
        sys.exit("The passive tree has another form than expected, nothing was written.")
    write_lines("passives.json", {"version": version, "classes": classes}, "passives", rows)


# ------------------------------------------------------------------ items
def add_item_art(rows, key, file, export):
    art = {}
    if export:
        for item in json.loads(read(export / "data" / file)).values():
            place = art_of((item.get("visual_identity") or {}).get("dds_file"), "Art/2DItems/")
            # Some have a second look, the first one is what drops.
            if place and not item.get("is_alternate_art"):
                art.setdefault(item["name"], place)
    else:
        art = old_art("items.json", key, "n")
    for row in rows:
        if art.get(row["n"]):
            row["p"] = art[row["n"]]


# Items whose base says nothing about how a build works.
PLAIN_CLASSES = {"Rings", "Amulets", "Belts", "Jewels", "Charms", "Life Flasks", "Mana Flasks"}


def make_items(data, export):
    bases, uniques, by_name = [], [], {}
    for path in sorted((data / "Bases").glob("*.lua")):
        for match in re.finditer(r'\nitemBases\["[^"]+"\] = \{(.*?)\n\}', read(path), re.S):
            block = match.group(1)
            kind, sub = text_of(block, "type"), text_of(block, "subType")
            item_class = {"Life": "Life Flasks", "Mana": "Mana Flasks"}.get(sub) if kind == "Flask" else ITEM_CLASSES.get(kind)
            name = text_of(block, "name")
            if not item_class or not name or name in by_name:
                continue
            need = re.search(r"\n\treq = \{(.*?)\}", block)
            need = need.group(1) if need else ""
            row = {"n": name, "c": item_class}
            if number_of(need, "level"):
                row["l"] = number_of(need, "level")
            attributes = [number_of(need, key) for key in ("str", "dex", "int")]
            if any(attributes):
                row["a"] = attributes
            if number_of(block, "spirit"):
                row["s"] = number_of(block, "spirit")
            # Only what decides whether a build works with it. Rings and the like have plain stats.
            if item_class not in PLAIN_CLASSES and text_of(block, "implicit"):
                row["m"] = clean([re.sub(r"\{[^}]*\}", "", line) for line in text_of(block, "implicit").split("\\n")])
            by_name[name] = row
            bases.append(row)

    renamed = re.findall(r'\n\t\["([^"]+)"\] = "([^"]+)"', "".join(read(path) for path in sorted(data.glob("RenamedBases_*.lua"))))
    renamed = {old: new for old, new in renamed if new in by_name and old not in by_name}

    seen = set()
    for path in sorted((data / "Uniques").rglob("*.lua")):
        for block in re.findall(r"\[\[\n(.*?)\]\]", read(path), re.S):
            lines = [line.strip() for line in block.strip().split("\n")]
            if len(lines) < 2 or lines[0] in seen:
                continue
            # A unique with several bases names them with a mark for the variant, the last one is the current base.
            candidates = [re.sub(r"^\{[^}]*\}", "", line) for line in lines[1:] if re.sub(r"^\{[^}]*\}", "", line) in by_name or re.sub(r"^\{[^}]*\}", "", line) in renamed]
            if not candidates:
                continue
            base = renamed.get(candidates[-1], candidates[-1])
            level = re.search(r"\n(?:Requires Level|LevelReq:) (\d+)", block)
            seen.add(lines[0])
            uniques.append({"n": lines[0], "b": base, "l": int(level.group(1)) if level else by_name[base].get("l", 1)})

    jewel_mods = {}
    for name in ("ModJewel.lua",):
        for key, body in re.findall(r'\n\t\["([^"]+)"\] = \{ type = "\w+", affix = "[^"]*", ((?:"[^"]*", )+)', read(data / name)):
            jewel_mods[key] = clean(re.findall(r'"([^"]*)"', body))

    old = json.loads(read(OUT / "items.json")) if (OUT / "items.json").exists() else {}
    runes = old.get("runes", {})
    if export:
        runes = {}
        for key, item in json.loads(read(export / "data" / "base_items.json")).items():
            if item["item_class"] == "SoulCore" and item["release_state"] == "released" and item["name"]:
                runes[key.rsplit("/", 1)[-1].lower()] = item["name"]
        runes = dict(sorted(runes.items()))

    add_item_art(bases, "bases", "base_items.json", export)
    add_item_art(uniques, "uniques", "uniques.json", export)

    if len(bases) < 1000 or len(uniques) < 300:
        sys.exit("The item data has another form than expected, nothing was written.")
    head = {"renamed": renamed, "jewelMods": jewel_mods, "runes": runes, "uniques": sorted(uniques, key=lambda row: row["n"])}
    write_lines("items.json", head, "bases", sorted(bases, key=lambda row: (row["c"], row.get("l", 0), row["n"])))
    print(f"            {len(uniques)} uniques, {len(jewel_mods)} jewel stats, {len(runes)} runes")


# ------------------------------------------------------------------ stats
# How a tier gets on an item. Without a mark it is a normal mod with one stat.
ROLL_ESSENCE, ROLL_HYBRID, ROLL_SPECIAL = 1, 2, 4

# A tier that fewer bases of a class than this can have says nothing about the class, like the ring stats of the body armour "Grasping Mail".
COMMON_BASES = 0.1


def trade_texts(data):
    """The texts of the explicit stats on the trade site by their number."""
    return dict(re.findall(r'\["id"\] = "explicit\.stat_(\d+)",\s*\["text"\] = "((?:[^"\\]|\\.)*)"', read(data / "TradeSiteStats.lua")))


def roll_values(line, trade_text):
    """The lowest and highest value of a stat as the trade site counts it."""
    ranges = [(float(low), float(high or low)) for low, high in re.findall(r"\(?(?<![\w.])(-?\d+(?:\.\d+)?)(?:-(-?\d+(?:\.\d+)?)\))?", line)]
    # Numbers that are part of the text come after the real ones ("chance to fire 2 additional Projectiles"). "Loads an additional bolt" is 1.
    ranges = ranges[:max(1, trade_text.count("#"))] or [(1, 1)]
    low, high = (sum(value[i] for value in ranges) / len(ranges) for i in (0, 1))
    # The trade site has one text for both directions: "20% reduced" is -20 of "#% increased".
    if "reduced" in line and "reduced" not in trade_text and "increased" in trade_text:
        low, high = -high, -low
    return [int(value) if value == int(value) else round(value, 3) for value in (low, high)]


def make_rolls(data):
    """Which stats rare items of a class can have, and how high. The trade site has several stats with the same or almost the same text, and only one of them is on a class."""
    tag_sets = {}
    for path in sorted((data / "Bases").glob("*.lua")):
        for block in re.findall(r'\nitemBases\["[^"]+"\] = \{(.*?)\n\}', read(path), re.S):
            item_class = ITEM_CLASSES.get(text_of(block, "type"))
            tags = re.search(r"\n\ttags = \{(.*?)\}", block)
            tags = frozenset(re.findall(r"(\w+) = true", tags.group(1))) if tags else frozenset()
            if item_class and tags and "not_for_sale" not in tags:
                tag_sets.setdefault(item_class, []).append(tags)

    # Some stats only come from an essence.
    essences = {}
    other_names = {"Warstaff": "Quarterstaff", "TowerShield": "Tower Shield", "CrestShield": "Crest Shield", "TrapTool": "Trap"}
    for mods in re.findall(r"mods = \{(.*?)\}", read(data / "Essence.lua")):
        for kind, mod in re.findall(r'\["([^"]+)"\] = "([^"]+)"', mods):
            essences.setdefault(mod, set()).add(ITEM_CLASSES.get(other_names.get(kind, kind)))

    trade, mods = trade_texts(data), []
    for mod, body in re.findall(r'\n\t\["([^"]+)"\] = (\{ type = "(?:Prefix|Suffix)"[^\n]*)', read(data / "ModItem.lua")):
        keys = re.findall(r'"(\w+)"', re.search(r"weightKey = \{(.*?)\}", body).group(1))
        values = [int(value) for value in re.findall(r"\d+", re.search(r"weightVal = \{(.*?)\}", body).group(1))]
        stats = {int(number): "\n".join(clean(re.findall(r'"([^"]*)"', lines))) for number, lines in re.findall(r"\[(\d+)\] = \{(.*?)\}", body[body.index("tradeHashes"):])}
        mods.append((mod, number_of(body, "level"), text_of(body, "group"), dict(reversed(list(zip(keys, values)))), keys, stats))

    texts, groups, rolls, pool, classes = {}, {}, [], {}, []
    for item_class, sets in sorted(tag_sets.items()):
        # The first tag that an item has decides whether it can have the mod.
        fits = {mod: [next((weights[key] for key in keys if key in tags), 0) > 0 for tags in sets] for mod, _, _, weights, keys, _ in mods}
        # Bases with the same mods are one kind, e.g. the evasion ones. Which kinds have a tier says which tiers can be together on an item.
        # The few odd bases don't count for that: some body armours and boots add up the stats of all kinds.
        signatures = list(zip(*fits.values()))
        common = [signature for signature in dict.fromkeys(signatures) if signatures.count(signature) >= len(sets) * COMMON_BASES]
        kinds = {signature: index for index, signature in enumerate(common)}
        kind_of_base = [kinds.get(signature) for signature in signatures]
        tiers = {}
        for mod, level, group, _, _, stats in mods:
            share = sum(fits[mod]) / len(sets)
            is_essence = share == 0 and item_class in essences.get(mod, ())
            if share == 0 and not is_essence:
                continue
            mark = (ROLL_ESSENCE if is_essence else ROLL_SPECIAL if share < COMMON_BASES else 0) | (ROLL_HYBRID if len(stats) > 1 else 0)
            mask = sum(1 << kind for kind in {kind for kind, fit in zip(kind_of_base, fits[mod]) if fit and kind is not None})
            for number, line in stats.items():
                texts.setdefault(number, re.sub(r"\([\d.]+-[\d.]+\)|\d+(?:\.\d+)?", "#", line))
                tier = [level, *roll_values(line, trade.get(str(number), texts[number])), mark, groups.setdefault(group, len(groups))]
                # No kinds: all of them.
                tiers.setdefault(number, []).append(tier + ([] if is_essence or mask == (1 << len(kinds)) - 1 else [mask]))
        if not tiers:
            continue
        indexes = []
        for number in sorted(tiers):
            # Most weapons share their tiers, so each list is written only once.
            key = json.dumps(sorted(tiers[number]))
            if key not in pool:
                pool[key] = len(rolls)
                rolls.append(sorted(tiers[number]))
            indexes.append(pool[key])
        classes.append({"c": item_class, "s": sorted(tiers), "r": indexes})

    if len(texts) < 100 or len(classes) < 20 or len(trade) < 1000:
        sys.exit("The stats of items have another form than expected, nothing was written.")
    write_lines("rolls.json", {"texts": dict(sorted(texts.items())), "rolls": rolls}, "classes", classes)


# ------------------------------------------------------------------ areas
def make_areas(data):
    rows = []
    for match in re.finditer(r'\nworldAreas\["([^"]+)"\] = \{(.*?)\n\}', read(data / "WorldAreas.lua"), re.S):
        area, block = match.group(1), match.group(2)
        name = text_of(block, "baseName")
        if not name or "WorldMap" in area or area in ("CharacterSelect", "CurrentTown", "G_login", "GallowsLoginFilming"):
            continue
        act = number_of(block, "act")
        row = {"i": area, "n": name, "a": act if act <= 9 else 0, "l": number_of(block, "level")}
        if area.lower().endswith("_town") or "hideout" in area.lower() and "Claimable" not in area:
            row["t"] = True
        rows.append(row)
    for area, name, act, level, town in EXTRA_AREAS:
        if all(row["i"] != area for row in rows):
            rows.append({"i": area, "n": name, "a": act, "l": level, "t": town})
    if len(rows) < 300:
        sys.exit("The area data has another form than expected, nothing was written.")
    write_lines("areas.json", {}, "areas", rows)


# ------------------------------------------------------------------ other languages
def make_languages(export):
    """Names of classes, ascendancies and item classes in the other languages of the game, to read their logs and item texts."""
    data = export / "data"
    names = {"classes": {}, "itemClasses": {}}

    def collect(target, english, other, field="name"):
        for key, item in english.items():
            translated, original = (other.get(key) or {}).get(field), item.get(field)
            if translated and original and translated != original:
                target.setdefault(translated.strip(), original)

    def by_id(items, key):
        return {str(item[key]): item for item in items} if isinstance(items, list) else items

    load = lambda path: json.loads(read(path))
    english = {
        "characters": by_id(load(data / "characters.json"), "integer_id"),
        "ascendancies": by_id(load(data / "ascendancies.json"), "id"),
        "item_classes": load(data / "item_classes.json"),
    }
    for folder in sorted(path for path in data.iterdir() if (path / "characters.json").exists()):
        collect(names["classes"], english["characters"], by_id(load(folder / "characters.json"), "integer_id"))
        collect(names["classes"], english["ascendancies"], by_id(load(folder / "ascendancies.json"), "id"))
        collect(names["itemClasses"], english["item_classes"], load(folder / "item_classes.json"))
    used = set(ITEM_CLASSES.values()) | {"Life Flasks", "Mana Flasks"}
    names["itemClasses"] = {key: value for key, value in names["itemClasses"].items() if value in used}
    write_lines("languages.json", {"itemClasses": names["itemClasses"]}, "classes", [{"n": key, "e": value} for key, value in names["classes"].items()])


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--pob", required=True, type=Path, help="checkout of Path of Building for PoE2")
    parser.add_argument("--tree", help="version of the passive tree, e.g. 1_0. The newest one when left out.")
    parser.add_argument("--export", type=Path, help="checkout of repoe-fork/poe2, for the names of runes, a few more gems and other languages")
    options = parser.parse_args()
    source = options.pob / "src"
    versions = [path.name for path in (source / "TreeData").iterdir() if re.fullmatch(r"\d+_\d+", path.name)]
    version = options.tree or max(versions, key=lambda name: tuple(map(int, name.split("_"))))
    OUT.mkdir(parents=True, exist_ok=True)
    make_gems(source / "Data", options.export)
    make_passives(source / "TreeData" / version, version)
    make_items(source / "Data", options.export)
    make_rolls(source / "Data")
    make_areas(source / "Data")
    if options.export:
        make_languages(options.export)


if __name__ == "__main__":
    main()
