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
current="$(tr -d '[:space:]' < "$version")"

# The file Path of Building itself uses to look for updates. The tags don't help, they include those of the PoE 1 version.
latest="$(curl -fsSL "https://raw.githubusercontent.com/$project/master/manifest.xml" | sed -n 's/.*<Version number="\([0-9.]*\)".*/\1/p' | head -n 1)"
if [[ -z "$latest" || "$(printf '%s\n%s\n' "$current" "$latest" | sort -V | tail -n 1)" == "$current" ]]; then
    printf 'updated=false\n'
    exit 0
fi

folder="$(mktemp -d)"

# When something fails halfway, the build has to go on with the old data and not with half of the new.
trap 'rm -rf -- "$folder"; git checkout --quiet HEAD -- "$data"' EXIT
git clone --quiet --depth 1 --branch master "https://github.com/$project.git" "$folder/pob" >&2
options=(--pob "$folder/pob")

# Only for the names of runes and of classes in other languages. The old ones stay when this fails.
if git clone --quiet --depth 1 "$names" "$folder/names" >&2; then
    options+=(--export "$folder/names")
fi

python3 -I .touch/build-data/generate.py "${options[@]}" >&2

printf '%s\n' "$latest" > "$version"
git add "$version" "$data"
git commit --quiet --message "Update the build data to Path of Building $latest"
printf 'updated=true\n'
