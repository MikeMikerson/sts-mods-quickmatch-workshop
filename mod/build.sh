#!/bin/sh
# Builds Quick Match for every game version it supports and lays it out as the mod folder players install:
# out/QuickMatch for Windows and macOS, and out/android/QuickMatch for the Android launcher, whose builds also carry
# the lobby code that uses the launcher's Steam sign-in. Each folder holds the loader QuickMatch.dll, a build per game
# version (QuickMatch-<version>.dll), the manifest, the licenses and the README. Each build compiles against its own
# game's files: the beta's (0.114), by default the installed game's, and the stable branch's (0.111), whose data folder
# STS2_STABLE_DATA names, e.g. <stable install>/data_sts2_linuxbsd_x86_64 (Steam's console: download_depot 2868840
# 2868843). While the installed game is on stable, STS2_BETA_DATA names a copy of the beta's data folder for the loader
# and the 0.114 builds.
# Logs go to out/logs.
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

: "${STS2_STABLE_DATA:?set STS2_STABLE_DATA to the data folder of the stable game}"
STS2_STABLE_DATA="$(abs_path "$STS2_STABLE_DATA")"
if [ -n "${STS2_BETA_DATA:-}" ]; then
    STS2_BETA_DATA="$(abs_path "$STS2_BETA_DATA")"
fi

cd "$(dirname "$0")"
out="$PWD/out/QuickMatch"
android="$PWD/out/android/QuickMatch"
logs="$PWD/out/logs"
rm -rf "$out" "$PWD/out/android"
mkdir -p "$out" "$android" "$logs"

build() {
    log=$1
    shift
    dotnet build -c Release "$@" > "$logs/$log.log" 2>&1 || { echo "build failed: $logs/$log.log" >&2; exit 1; }
}
beta() {
    if [ -n "${STS2_BETA_DATA:-}" ]; then build "$@" -p:Sts2DataPath="$STS2_BETA_DATA"; else build "$@"; fi
}
(cd QuickMatchLoader && beta loader)
(cd QuickMatch && beta 0.114)
(cd QuickMatch && build 0.111 -p:GameVersion=0.111 -p:Sts2DataPath="$STS2_STABLE_DATA")
(cd QuickMatch && beta android-0.114 -p:QuickMatchPlatform=Android)
(cd QuickMatch && build android-0.111 -p:QuickMatchPlatform=Android -p:GameVersion=0.111 -p:Sts2DataPath="$STS2_STABLE_DATA")

layout() {
    folder=$1
    bin=$2
    cp QuickMatchLoader/bin/Release/net9.0/QuickMatch.dll \
       "$bin/0.114/Release/net9.0/QuickMatch-0.114.dll" \
       "$bin/0.111/Release/net9.0/QuickMatch-0.111.dll" \
       QuickMatch/QuickMatch.json ../LICENSE ../README.md "$folder/"
    cp QuickMatch/ThirdParty/Concentus/LICENSE "$folder/LICENSE-Concentus"
}
layout "$out" QuickMatch/bin
layout "$android" QuickMatch/bin/Android
echo "$out"
