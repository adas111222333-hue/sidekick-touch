#!/usr/bin/env bash
# Builds Sidekick Touch on your own PC: ./build.sh
# Only needs Podman (already on Bazzite) or Docker. Everything else runs in containers, so nothing gets installed.
set -euo pipefail

cd "$(dirname -- "${BASH_SOURCE[0]}")"
output="dist/SidekickTouch.AppImage"

engine=""
for candidate in podman docker; do
    if command -v "$candidate" >/dev/null 2>&1 && "$candidate" info >/dev/null 2>&1; then
        engine="$candidate"
        break
    fi
done
if [[ -z "$engine" ]]; then
    printf 'This needs Podman or Docker. On CachyOS: sudo pacman -S podman\n' >&2
    exit 1
fi

run() {
    "$engine" run --rm --security-opt label=disable --volume "$PWD:/work" --workdir /work "$@"
}

version="$(date -u +%Y.%-m).0"
printf '== 1/3 Building the app %s (the first time downloads a lot)\n' "$version"
rm -rf Publish
run --volume sidekick-touch-home:/root mcr.microsoft.com/dotnet/sdk:10.0 bash -c "
    command -v xz >/dev/null || (apt-get update -qq && apt-get install -y -qq xz-utils >/dev/null)
    dotnet publish src/Sidekick.Avalonia/Sidekick.Avalonia.csproj -c Release -r linux-x64 -o ./Publish --self-contained true \
        -p:Version=$version -p:AssemblyVersion=$version -p:FileVersion=$version -p:InformationalVersion=$version"

printf '== 2/3 Preparing the packaging tools\n'
"$engine" build --quiet --file scripts/appimage/Dockerfile --tag sidekick-appimage-builder:22.04 scripts/appimage >/dev/null

printf '== 3/3 Packing\n'
mkdir -p dist
run sidekick-appimage-builder:22.04 ./scripts/build-appimage.sh --output "$output"
chmod +x "$output"

printf '\nDone: %s\nStart it with: ./%s\n' "$PWD/$output" "$output"
