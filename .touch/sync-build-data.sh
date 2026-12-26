#!/usr/bin/env bash
# Brings the gems, passives and items of the newest Path of Building for PoE2 into the build helper, for the days after a
# game patch. Prints "updated=true" when there was something new.
# The tests of Sidekick.Builds run before a release, so data that doesn't fit together never reaches anybody.
set -euo pipefail

cd "$(dirname -- "${BASH_SOURCE[0]}")/.."
project="PathOfBuildingCommunity/PathOfBuilding-PoE2"
names="https://github.com/repoe-fork/poe2.git"
version=".touch/build-data/version"
data="src/Sidekick.Builds/Resources"
art="src/Sidekick.Common.Ui/wwwroot/images/passive-tree"
current="$(tr -d '[:space:]' < "$version")"

# The file Path of Building itself uses to look for updates. The tags don't help, they include those of the PoE 1 version.
latest="$(curl -fsSL "https://raw.githubusercontent.com/$project/master/manifest.xml" | sed -n 's/.*<Version number="\([0-9.]*\)".*/\1/p' | head -n 1)"
if [[ -z "$latest" || "$(printf '%s\n%s\n' "$current" "$latest" | sort -V | tail -n 1)" == "$current" ]]; then
    printf 'updated=false\n'
    exit 0
fi

folder="$(mktemp -d)"

# When something fails halfway, the build has to go on with the old data and not with half of the new.
trap 'rm -rf -- "$folder"; git checkout --quiet HEAD -- "$data" "$art"' EXIT
git clone --quiet --depth 1 --branch master "https://github.com/$project.git" "$folder/pob" >&2
options=(--pob "$folder/pob")

# Only for the names of runes, of classes in other languages, and of pictures. The old ones stay when this fails. The
# repository has all pictures of the game, so only the lists are downloaded.
if git clone --quiet --depth 1 --filter=blob:none --sparse "$names" "$folder/names" >&2 \
    && git -C "$folder/names" sparse-checkout set --no-cone '/data/*.json' '/data/*/characters.json' '/data/*/ascendancies.json' '/data/*/item_classes.json' >&2; then
    options+=(--export "$folder/names")
fi

python3 -I .touch/build-data/generate.py "${options[@]}" >&2

# The tree still works with the old pictures, only new passives are missing in it until this works again.
if ! { python3 -m venv "$folder/python" && "$folder/python/bin/pip" install --quiet pillow zstandard \
    && "$folder/python/bin/python" -I .touch/build-data/tree_art.py --pob "$folder/pob"; } >&2; then
    git checkout --quiet HEAD -- "$art"
    git clean --quiet --force -- "$art"
fi

printf '%s\n' "$latest" > "$version"
git add --all "$version" "$data" "$art"
git commit --quiet --message "Update the build data to Path of Building $latest"
printf 'updated=true\n'
