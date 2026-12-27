#!/usr/bin/env bash
# Makes the folder with everything the real damage numbers need: the calculations of Path of Building for PoE 2 and LuaJIT to run them.
# Usage: scripts/build-engine.sh OUTPUT_DIR
# Needs git, make and gcc. The versions are in scripts/engine-version.
set -euo pipefail

if (($# != 1)); then
    printf 'Usage: %s OUTPUT_DIR\n' "${0##*/}" >&2
    exit 2
fi

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
repo_root="$(cd -- "$script_dir/.." && pwd)"
# shellcheck source=engine-version
source "$script_dir/engine-version"
mkdir -p "$1"
output="$(cd -- "$1" && pwd)"
workspace="$(mktemp -d "${TMPDIR:-/tmp}/sidekick-engine.XXXXXX")"
trap 'rm -rf -- "$workspace"' EXIT

# Only the commit itself, and for Path of Building without its thousands of pictures.
get() {
    local folder="$1" address="$2" commit="$3"
    shift 3
    git init --quiet "$folder"
    git -C "$folder" remote add origin "$address"
    if (($# > 0)); then
        git -C "$folder" sparse-checkout set --no-cone "$@"
    fi
    git -C "$folder" fetch --quiet --depth 1 --filter=blob:none origin "$commit"
    git -C "$folder" -c advice.detachedHead=false checkout --quiet FETCH_HEAD
}

get "$workspace/pob" https://github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2.git "$pob_commit" \
    '/LICENSE.md' '/runtime/lua/' '/src/**/*.lua' '/src/*.lua' '/src/Data/' '!*.png' '!*.webp' '!*.dds*'
get "$workspace/luajit" https://github.com/LuaJIT/LuaJIT.git "$luajit_commit"

make -C "$workspace/luajit" BUILDMODE=static -j"$(nproc)" >/dev/null

rm -rf -- "${output:?}"/*
source_dir="$workspace/pob/src"
tree="$(sed -n 's/^treeVersionList = {.*"\([0-9_]*\)" *}.*/\1/p' "$source_dir/GameVersions.lua")"
if [[ -z "$tree" || ! -f "$source_dir/TreeData/$tree/tree.lua" ]]; then
    printf 'Could not find the newest passive tree of Path of Building.\n' >&2
    exit 1
fi

mkdir -p "$output/src/TreeData/$tree" "$output/lua"
cp "$source_dir"/*.lua "$output/src/"
rm -f -- "$output/src/HeadlessWrapper.lua" "$output"/src/Launch{Install,Server}.lua "$output"/src/Update*.lua
cp -r "$source_dir/Classes" "$source_dir/Modules" "$source_dir/Data" "$output/src/"
cp "$source_dir/TreeData/$tree/tree.lua" "$output/src/TreeData/$tree/"
find "$output/src" -type f ! -name '*.lua' ! -name '*.bin' ! -name '*.zip*' -delete
cp -r "$workspace/pob/runtime/lua/." "$output/lua/"
cp "$workspace/pob/LICENSE.md" "$output/LICENSE.md"
cp "$workspace/luajit/COPYRIGHT" "$output/LUAJIT-LICENSE"
cp "$repo_root/src/Sidekick.Builds/Engine/engine.lua" "$output/engine.lua"
install -m 755 "$workspace/luajit/src/luajit" "$output/luajit"
strip "$output/luajit"

# A question it can't answer still shows that everything loads.
answer="$(cd "$output/src" && printf '{"id":1,"do":"nothing"}\n' \
    | LUA_PATH="$output/lua/?.lua;$output/lua/?/init.lua;$output/src/?.lua" timeout 120 ../luajit ../engine.lua 2>&1 | tail -1 || true)"
if [[ "$answer" != '{'* ]]; then
    printf 'The engine did not start: %s\n' "$answer" >&2
    exit 1
fi

printf 'Created %s (Path of Building %s, passive tree %s)\n' "$output" "$pob_version" "$tree"
