# Data of the build helper

`generate.py` writes the files in `src/Sidekick.Builds/Resources`. Run it from the root of the repository, with Python 3.10 or newer and nothing else installed:

```sh
git clone --depth 1 https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2 pob
git clone --depth 1 https://github.com/repoe-fork/poe2 export
python3 -I .touch/build-data/generate.py --pob pob --export export
dotnet test tests/Sidekick.Builds.Tests
```

It only reads the two checkouts, nothing in them is run. Without `--export` the runes, the class names in other languages and a few gems stay as they are. When a source has another form than expected it stops and writes nothing for that file.

| File | What is in it | From |
| --- | --- | --- |
| `gems.json` | Skill, support and spirit gems: levels, attributes, spirit, weapons, how to get them | Path of Building, a few gems from the export |
| `passives.json` | The passive tree with positions and connections, classes and ascendancies | Path of Building (`src/TreeData`) |
| `items.json` | Base types, uniques, jewel stats, runes | Path of Building, runes from the export |
| `areas.json` | Areas with act and level | Path of Building |
| `languages.json` | Classes, ascendancies and item classes in other languages | The export |
| `campaign.json` | Permanent rewards, trials and acts | **By hand**, see below |

`version` is the version of Path of Building the data is from. `../sync-build-data.sh` compares it with the newest one and does all of the above.

## Campaign

No source has the permanent rewards of the campaign in a form a script can read. When a patch changes them, edit `campaign.json`:

- `id` is saved when the player ticks a reward, so never change or reuse one.
- `areaIds` are the ids in the game's log (`Generating level 12 area "G1_11"`) of all areas where the player can do something for it.
- `values` are what the spirit, point and resistance sums use. `options` is for a choice, in the order of the game.
- `isUncertain` marks what only one source says. It is shown, but except for weapon set points it isn't counted before the player ticks it.

`CampaignDataTests` checks the totals (24 weapon set points and 100 spirit in the campaign) and that all areas exist.
