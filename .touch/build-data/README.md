# Data of the build helper

`generate.py` writes the files in `src/Sidekick.Builds/Resources`. Run it from the root of the repository, with Python 3.10 or newer:

```sh
git clone --depth 1 https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2 pob
git clone --depth 1 --filter=blob:none --sparse https://github.com/repoe-fork/poe2 export
git -C export sparse-checkout set --no-cone '/data/*.json' '/data/*/characters.json' '/data/*/ascendancies.json' '/data/*/item_classes.json'
python3 -I .touch/build-data/generate.py --pob pob --export export
pip install pillow zstandard
python3 -I .touch/build-data/tree_art.py --pob pob
dotnet test tests/Sidekick.Builds.Tests
```

It only reads the two checkouts, nothing in them is run. Without `--export` the runes, the class names in other languages, a few gems and the places of the pictures stay as they are. When a source has another form than expected it stops and writes nothing for that file.

| File | What is in it | From |
| --- | --- | --- |
| `gems.json` | Skill, support and spirit gems: levels, attributes, spirit, weapons, how to get them | Path of Building, a few gems from the export |
| `passives.json` | The passive tree with positions and connections, classes and ascendancies | Path of Building (`src/TreeData`) |
| `items.json` | Base types, uniques, jewel stats, runes | Path of Building, runes from the export |
| `rolls.json` | Which stats rare items of a class can have, by their number on the trade site, with all tiers. See below | Path of Building |
| `areas.json` | Areas with act and level | Path of Building |
| `languages.json` | Classes, ascendancies and item classes in other languages | The export |
| `campaign.json` | Permanent rewards, trials and acts | **By hand**, see below |

`tree_art.py` makes the art of the passive tree in `src/Sidekick.Common.Ui/wwwroot/images/passive-tree`: the icons, frames and portraits as small sheets, and `tree.json` with the shape of the tree. Pictures of items and gems are not in the repository. The app loads those it shows from https://repoe-fork.github.io/poe2 and keeps them. All of this art belongs to Grinding Gear Games.

`version` is the version of Path of Building the data is from. `../sync-build-data.sh` compares it with the newest one and does all of the above.

## Rolls

`classes` has for each item class (`c`) the numbers of its stats (`s`) and for each of them the place of its tiers in `rolls` (`r`). Classes with the same tiers share them. A tier is a list:

1. the item level it needs. A character needs 80% of it, rounded down, to wear the item,
2. the lowest and
3. the highest value as the trade site counts it: the average for "Adds # to #", below zero for "reduced" when the site has the text with "increased",
4. how it gets on an item, added up: 1 only by an essence, 2 the mod has another stat too, 4 less than a tenth of the bases can have it,
5. the group of the mod. An item has only one of each group,
6. only when not all bases of the class can have it: a bit for each kind of base that can. What the kinds are doesn't matter, only that groups without a common bit are not on the same item. Kinds with less than a tenth of the bases have no bit.

Mods with a weight of 0 that no essence gives are left out: old ones, and those of alloys, the Genesis Tree and Fists of Stone, for which Path of Building doesn't say what they fit on. So are jewels and charms.

## Campaign

No source has the permanent rewards of the campaign in a form a script can read. When a patch changes them, edit `campaign.json`:

- `id` is saved when the player ticks a reward, so never change or reuse one.
- `areaIds` are the ids in the game's log (`Generating level 12 area "G1_11"`) of all areas where the player can do something for it.
- `values` are what the spirit, point and resistance sums use. `options` is for a choice, in the order of the game.
- `isUncertain` marks what only one source says. It is shown, but except for weapon set points it isn't counted before the player ticks it.

`CampaignDataTests` checks the totals (24 weapon set points and 100 spirit in the campaign) and that all areas exist.
