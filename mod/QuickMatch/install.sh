#!/bin/sh
# Puts Quick Match back into the game's mods folder, for example after a Steam update or "Verify
# integrity of game files" removed it. Builds it first with ../build.sh (STS2_STABLE_DATA must be set, as
# there), so the installed copy always matches the source. It replaces the mod's DLLs, manifest, licenses and
# README, removing version builds the new copy does not have, and leaves everything else in the folder (such
# as QuickMatch.cfg).
#
#   ./install.sh                  the default macOS Steam location
#   ./install.sh /path/to/mods    into another mods folder
set -eu

abs_path() {
    if [ -d "$1" ]; then
        (cd "$1" && pwd)
    else
        case "$1" in
            /*) printf '%s\n' "$1" ;;
            *) printf '%s/%s\n' "$PWD" "$1" ;;
        esac
    fi
}

id=QuickMatch
app="$HOME/Library/Application Support/Steam/steamapps/common/Slay the Spire 2/SlayTheSpire2.app"
if [ $# -gt 0 ]; then
    mods="$(abs_path "$1")"
else
    mods="$app/Contents/MacOS/mods"
fi
if [ -n "${STS2_STABLE_DATA:-}" ]; then
    STS2_STABLE_DATA="$(abs_path "$STS2_STABLE_DATA")"
    export STS2_STABLE_DATA
fi
if [ -n "${STS2_BETA_DATA:-}" ]; then
    STS2_BETA_DATA="$(abs_path "$STS2_BETA_DATA")"
    export STS2_BETA_DATA
fi

cd "$(dirname "$0")"

echo "Building $id..."
out="$(../build.sh)"

if [ ! -d "$(dirname "$mods")" ]; then
    echo "Game folder not found: $(dirname "$mods")" >&2
    echo "Pass the mods folder as an argument." >&2
    exit 1
fi

mkdir -p "$mods/$id"
rm -f "$mods/$id"/$id-*.dll
cp "$out"/*.dll "$out/$id.json" "$out/LICENSE" "$out/LICENSE-Concentus" "$out/README.md" "$mods/$id/"
echo "Installed $id into $mods/$id"
