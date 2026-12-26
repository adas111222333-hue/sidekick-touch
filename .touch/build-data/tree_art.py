#!/usr/bin/env python3
"""Makes the pictures and the shape of the passive tree for the build page from a checkout of Path of Building for PoE2.

    pip install pillow zstandard
    python3 -I .touch/build-data/tree_art.py --pob pob

Path of Building has the art of the game as compressed textures, in the sizes of the game. This puts the parts the build page needs into a few small
sheets, and writes where everything is into tree.json. It reads the checkout only, nothing in it is run.
"""
import argparse
import io
import json
import math
import re
import struct
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent.parent / "src" / "Sidekick.Common.Ui" / "wwwroot" / "images" / "passive-tree"

SMALL, NOTABLE, KEYSTONE, SOCKET, CLASS_START, ASCENDANCY_START, ASCENDANCY_SMALL, ASCENDANCY_NOTABLE, PICTURE = range(9)

FRAMES = {SMALL: "Normal", NOTABLE: "Notable", KEYSTONE: "Keystone", SOCKET: "Socket"}

# Sizes in the sheets. Bigger ones would only be seen when zoomed in all the way.
SMALL_ICON, BIG_ICON, PATTERN, PORTRAIT, RING = 64, 104, 256, 640, 1100


def unpack(path):
    try:
        import zstandard
        return zstandard.ZstdDecompressor().decompressobj().decompress(path.read_bytes())
    except ImportError:
        return subprocess.run(["zstd", "-dc", str(path)], check=True, capture_output=True).stdout


class Textures:
    """The texture files hold many pictures of the same size, one after another."""

    def __init__(self, folder, places):
        self.folder, self.files = folder, {}
        self.places = {name: (file, index) for file, names in places.items() for name, index in names.items()}

    def get(self, name):
        if name not in self.places:
            return None
        file, place = self.places[name]
        width, height, kind, layers = self.read(file)

        # Either the number of the picture, or its box and the number when it doesn't fill all of the texture.
        *box, index = place if isinstance(place, list) else [place]
        image = Image.frombytes("RGBA", (width, height), layers[index - 1], *kind)
        return image.crop((box[0], box[1], box[2] + 1, box[3] + 1)) if box else image

    def read(self, file):
        if file in self.files:
            return self.files[file]
        data = unpack(self.folder / file)
        height, width = struct.unpack_from("<II", data, 12)
        levels = max(1, struct.unpack_from("<I", data, 28)[0])
        if data[84:88] != b"DX10":
            sys.exit(f"{file} has another form than expected, nothing was written.")
        layout, _, _, count, _ = struct.unpack_from("<5I", data, 128)
        kind, block = {
            71: (("bcn", (1, "BC1")), 8), 72: (("bcn", (1, "BC1")), 8),
            98: (("bcn", (7, "BC7")), 16), 99: (("bcn", (7, "BC7")), 16),
            28: (("raw", ("RGBA", 0, 1)), 0), 29: (("raw", ("RGBA", 0, 1)), 0),
        }[layout]
        size = lambda w, h: max(1, (w + 3) // 4) * max(1, (h + 3) // 4) * block if block else w * h * 4
        first = size(width, height)
        step = sum(size(max(1, width >> level), max(1, height >> level)) for level in range(levels))
        layers = [data[148 + i * step:148 + i * step + first] for i in range(count)]
        self.files[file] = width, height, kind, layers
        return self.files[file]


def fit(image, size):
    scale = size / max(image.size)
    return image if scale >= 1 else image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))), Image.LANCZOS)


def make_round(image):
    """Icons are squares, but their frames are round."""
    size = image.width
    cut = size * 0.05
    mask = Image.new("L", (size * 4, size * 4))
    ImageDraw.Draw(mask).ellipse((0, 0, size * 4 - 1, size * 4 - 1), fill=255)
    image = image.resize((size, size), Image.LANCZOS, (cut, cut, size - cut, size - cut))
    image.putalpha(mask.resize((size, size), Image.LANCZOS))
    return image


def make_sheet(images, name, quality):
    """Rows of pictures, the highest first. Returns the place of each one."""
    width = 2048
    order = sorted(range(len(images)), key=lambda i: (-images[i].height, i))
    places, x, y, row = [None] * len(images), 0, 0, 0
    for i in order:
        image = images[i]
        if x + image.width > width:
            x, y, row = 0, y + row, 0
        places[i] = [x, y, image.width, image.height]
        # A border of a pixel, or neighbours shine through when the sheet is drawn smaller.
        x, row = x + image.width + 2, max(row, image.height + 2)
    sheet = Image.new("RGBA", (width, y + row))
    for image, place in zip(images, places):
        sheet.paste(image, (place[0], place[1]))
    save(sheet, name, quality)
    return places


def save(image, name, quality):
    data = io.BytesIO()
    image.save(data, "WEBP", quality=quality, method=6, alpha_quality=80)
    (OUT / name).write_bytes(data.getvalue())
    print(f"{name}: {image.width}x{image.height}, {len(data.getvalue()) // 1024} KB")


def kind_of(node):
    if node.get("isOnlyImage"):
        return PICTURE
    if "classesStart" in node:
        return CLASS_START
    if node.get("isAscendancyStart"):
        return ASCENDANCY_START
    if node.get("isJewelSocket") or node.get("containJewelSocket"):
        return SOCKET
    if node.get("isKeystone"):
        return KEYSTONE
    if node.get("ascendancyName"):
        return ASCENDANCY_NOTABLE if node.get("isNotable") else ASCENDANCY_SMALL
    return NOTABLE if node.get("isNotable") else SMALL


def make_edge(first, second, orbit, radii):
    """The numbers of an arc (center, radius, angles), or nothing for a straight line."""
    if orbit != 0 and abs(orbit) < len(radii):
        radius = radii[abs(orbit)]
        dx, dy = second["x"] - first["x"], second["y"] - first["y"]
        distance = math.hypot(dx, dy)
        if not 0 < distance < radius * 2:
            return []
        side = math.sqrt(radius * radius - distance * distance / 4) * (1 if orbit > 0 else -1)
        x, y = first["x"] + dx / 2 + side * dy / distance, first["y"] + dy / 2 - side * dx / distance
    elif orbit == 0 and first["group"] == second["group"] and first["orbit"] == second["orbit"] and first["orbit"] > 0:
        radius, (x, y) = radii[first["orbit"]], first["center"]
    else:
        return []
    start, end = (math.atan2(node["y"] - y, node["x"] - x) for node in (first, second))
    if (end - start) % (2 * math.pi) > math.pi:
        start, end = end, start
    return [round(x), round(y), round(radius), round(start, 3), round(end, 3)]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--pob", required=True, type=Path, help="checkout of Path of Building for PoE2")
    source = parser.parse_args().pob / "src" / "TreeData"
    version = max((path.name for path in source.iterdir() if re.fullmatch(r"\d+_\d+", path.name)), key=lambda name: tuple(map(int, name.split("_"))))
    tree = json.loads((source / version / "tree.json").read_text(encoding="utf-8"))
    textures = Textures(source / version, tree["ddsCoords"])
    groups, constants = tree["groups"], tree["constants"]

    nodes, icons, frames, patterns = {}, {}, {}, {}
    for key, node in sorted(tree["nodes"].items(), key=lambda pair: int(pair[0])):
        # A few sockets only exist for items that add them somewhere else.
        if node.get("isQuestReward") or node.get("aliasPassiveSocket") or not node.get("name"):
            continue
        group = groups[str(node["group"])] if isinstance(groups, dict) else groups[node["group"] - 1]
        radius, angle = constants["orbitRadii"][node["orbit"]], constants["orbitAnglesByOrbit"][node["orbit"]][node["orbitIndex"]]
        kind = kind_of(node)
        frame = node.get("nodeOverlay") or tree["nodeOverlay"].get(FRAMES.get(kind))
        frame = tuple(frame[state] for state in ("unalloc", "path", "alloc")) if frame and kind not in (PICTURE, CLASS_START, ASCENDANCY_START) else None
        has_icon = kind not in (PICTURE, CLASS_START, ASCENDANCY_START) and node.get("icon") in textures.places
        pattern = node.get("activeEffectImage") if node.get("activeEffectImage") in textures.places else None
        if kind == PICTURE and not pattern:
            continue
        nodes[key] = {
            "x": group["x"] + math.sin(angle) * radius, "y": group["y"] - math.cos(angle) * radius, "center": (group["x"], group["y"]),
            "group": node["group"], "orbit": node["orbit"], "kind": kind, "ascendancy": node.get("ascendancyName"),
            "icon": icons.setdefault((node["icon"], kind in (SMALL, ASCENDANCY_SMALL)), len(icons)) if has_icon else -1,
            "frame": frames.setdefault(frame, len(frames)) if frame and all(name in textures.places for name in frame) else -1,
            "pattern": patterns.setdefault(pattern, len(patterns)) if pattern else -1,
            "only": (node.get("unlockConstraint") or {}).get("ascendancy"),
        }

    numbers = {key: index for index, key in enumerate(nodes)}
    edges, seen = [], set()
    for key, node in tree["nodes"].items():
        for link in node.get("connections", []):
            other = str(link["id"])
            if key not in nodes or other not in nodes or other == key or (other, key) in seen or (key, other) in seen:
                continue
            first, second = nodes[key], nodes[other]
            # The class starts are linked to the ascendancies in the data, but not in the game.
            if first["ascendancy"] != second["ascendancy"] or PICTURE in (first["kind"], second["kind"]):
                continue
            seen.add((key, other))
            edges.append([numbers[key], numbers[other]] + make_edge(first, second, link.get("orbit", 0), constants["orbitRadii"]))
    if len(nodes) < 3000 or len(edges) < 3000 or len(icons) < 300:
        sys.exit("The passive tree has another form than expected, nothing was written.")

    OUT.mkdir(parents=True, exist_ok=True)
    for old in OUT.glob("*.webp"):
        old.unlink()
    icon_places = make_sheet([make_round(fit(textures.get(name), SMALL_ICON if small else BIG_ICON)) for name, small in icons], "icons.webp", 82)
    frame_places = make_sheet([fit(textures.get(name), 112) for names in frames for name in names], "frames.webp", 85)
    pattern_places = make_sheet([fit(textures.get(name), PATTERN) for name in patterns], "patterns.webp", 60)
    save(fit(textures.get("BGTree"), RING), "ring.webp", 75)
    save(fit(textures.get("BGTreeActive"), RING), "ring-active.webp", 75)

    classes, ascendancies = {}, {}
    for item in tree["classes"]:
        for target, entry in [(classes, item)] + [(ascendancies, ascendancy) for ascendancy in item["ascendancies"]]:
            background = entry.get("background") or {}
            image = textures.get(background.get("image"))
            if image is None:
                continue
            file = re.sub(r"[^a-z0-9]+", "-", entry["name"].lower()) + ".webp"
            save(fit(image, PORTRAIT), file, 72)
            target[entry["name"]] = [file, round(background["x"]), round(background["y"]), round(background["width"])]

    names = sorted({node["ascendancy"] for node in nodes.values() if node["ascendancy"]} | {node["only"] for node in nodes.values() if node["only"]})
    index_of = lambda name: names.index(name) if name else -1
    result = {
        "version": version,
        "names": names,
        "icons": icon_places,
        "frames": [frame_places[i:i + 3] for i in range(0, len(frame_places), 3)],
        "patterns": pattern_places,
        "classes": classes,
        "ascendancies": ascendancies,
        "nodes": [[int(key), round(node["x"]), round(node["y"]), node["kind"], node["icon"], node["frame"], node["pattern"], index_of(node["ascendancy"]), index_of(node["only"])]
                  for key, node in nodes.items()],
        "edges": edges,
    }
    text = json.dumps(result, ensure_ascii=False, separators=(",", ":"))
    text = re.sub(r'("nodes"|"edges"):\[\[', r'\n\1:[\n[', text)
    (OUT / "tree.json").write_text(text + "\n", encoding="utf-8", newline="\n")
    print(f"tree.json: {len(nodes)} passives, {len(edges)} lines, {len(text) // 1024} KB")


if __name__ == "__main__":
    main()
