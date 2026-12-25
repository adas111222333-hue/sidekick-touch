#!/usr/bin/env bash
# Brings the newest release of the original Sidekick into this repository.
# Our own changes stay on top. Prints "updated=true" when there was something new.
set -euo pipefail

cd "$(dirname -- "${BASH_SOURCE[0]}")/.."
upstream="https://github.com/Sidekick-Poe/Sidekick.git"
current="$(tr -d '[:space:]' < .touch/upstream-version)"

# Their releases are tagged by date, like v2026.12.8. Older ones use small numbers, like v3.0.8.
latest="$(git ls-remote --tags --refs "$upstream" 'v20*' | sed 's#.*refs/tags/##' | sort -V | tail -n 1)"
if [[ -z "$latest" ]]; then
    printf 'Could not find a release of the original Sidekick.\n' >&2
    exit 1
fi

if [[ "$latest" == "$current" || "$(printf '%s\n%s\n' "$current" "$latest" | sort -V | tail -n 1)" == "$current" ]]; then
    printf 'updated=false\n'
    exit 0
fi

git fetch --quiet --no-tags --depth 1 "$upstream" "refs/tags/$current:refs/upstream/current" "refs/tags/$latest:refs/upstream/latest"

# As a patch instead of a merge: the automatic token may not push changes to workflow files, not even as part of the
# history. The readme and the workflows are our own.
patch="$(mktemp)"
trap 'rm -f -- "$patch"' EXIT
git diff --binary refs/upstream/current refs/upstream/latest -- . ':(exclude).github' ':(exclude)README.md' > "$patch"
if [[ -s "$patch" ]] && ! git apply --3way --index "$patch" >&2; then
    printf '\nSidekick %s changed the same lines as Sidekick Touch, so this update needs a hand:\n' "$latest" >&2
    git diff --name-only --diff-filter=U >&2
    exit 1
fi

printf '%s\n' "$latest" > .touch/upstream-version
git add .touch/upstream-version
git commit --quiet --message "Update to Sidekick $latest"
printf 'updated=true\n'
