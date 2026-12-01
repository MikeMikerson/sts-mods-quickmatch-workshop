#!/usr/bin/env bash
# Usage: STS2_STABLE_DATA=/path/to/stable/data scripts/desktop-kit.sh <commit>
# STS2_STABLE_DATA names the stable game's data folder; STS2_BETA_DATA can override the beta's.
set -euo pipefail
commit=${1:?usage: scripts/desktop-kit.sh <commit>}
: "${STS2_STABLE_DATA:?set STS2_STABLE_DATA to the data folder of the stable game}"
if [[ ! -d "$STS2_STABLE_DATA" ]]; then
  echo "STS2_STABLE_DATA folder not found: $STS2_STABLE_DATA" >&2
  exit 1
fi
STS2_STABLE_DATA="$(cd "$STS2_STABLE_DATA" && pwd)"
export STS2_STABLE_DATA
if [[ -n "${STS2_BETA_DATA:-}" ]]; then
  if [[ ! -d "$STS2_BETA_DATA" ]]; then
    echo "STS2_BETA_DATA folder not found: $STS2_BETA_DATA" >&2
    exit 1
  fi
  STS2_BETA_DATA="$(cd "$STS2_BETA_DATA" && pwd)"
  export STS2_BETA_DATA
fi
root="$(cd "$(dirname "$0")/.." && pwd)"
config="${QUICKMATCH_CONFIG:-$root/QuickMatch.cfg}"
[[ "$config" = /* ]] || config="$PWD/$config"
if [[ -n "${QUICKMATCH_CONFIG:-}" && ! -f "$config" ]]; then
  echo "QUICKMATCH_CONFIG file not found: $config" >&2
  exit 1
fi
out="$root/mod/out"
logs="$out/kit-logs"
mkdir -p "$logs"
work="$(mktemp -d "${TMPDIR:-/tmp}/quickmatch-kit.XXXXXXXX")"
trap 'rm -rf "$work"' EXIT
export TZ=UTC LC_ALL=C
for copy in a b; do
  mkdir "$work/$copy"
  git -C "$root" archive "$commit" global.json LICENSE README.md mod/build.sh mod/QuickMatch mod/QuickMatch.SteamKit mod/QuickMatchLoader | tar -x -C "$work/$copy" || exit 1
  # Keeps an .editorconfig above the work folder from changing the build, so both copies build the same.
  printf 'root = true\n' > "$work/$copy/.editorconfig"
  if ! "$work/$copy/mod/build.sh" > "$logs/build-$copy.log" 2>&1; then
    if [[ -d "$work/$copy/mod/out/logs" ]]; then
      mkdir -p "$logs/$copy"
      cp -R "$work/$copy/mod/out/logs/." "$logs/$copy/"
    fi
    echo "build $copy failed: $logs/build-$copy.log" >&2
    exit 1
  fi
  for edition in desktop android; do
    (
      cd "$work/$copy/mod/out"
      if [[ $edition == android ]]; then cd android; fi
      if [[ -f "$config" ]]; then cp "$config" QuickMatch/QuickMatch.cfg; fi
      # ZIP records file modification times, including those of fresh compiler outputs.
      touch -t 200001010000 QuickMatch/*
      zip -qX "$work/$copy/$edition.zip" QuickMatch/*
    )
  done
done
cmp "$work/a/desktop.zip" "$work/b/desktop.zip"
cmp "$work/a/android.zip" "$work/b/android.zip"
built=mod/out/QuickMatch
version=$(python3 -c "import json, sys; print(json.load(open(sys.argv[1]))['version'].lstrip('v'))" "$work/a/$built/QuickMatch.json")
release="$out/desktop-kit"
kit="$release/QuickMatch"
rm -rf "$kit"
mkdir -p "$kit"
cp "$work/a/$built"/* "$kit/"
zip="$release/QuickMatch-$version.zip"
android_zip="$release/QuickMatch-$version-Android.zip"
cp "$work/a/desktop.zip" "$zip"
cp "$work/a/android.zip" "$android_zip"
for old in "$release"/QuickMatch-*.zip; do
  if [[ -f "$old" && "$old" != "$zip" && "$old" != "$android_zip" ]]; then rm -f "$old"; fi
done
( cd "$kit" && shasum -a 256 *.dll )
( cd "$work/a/mod/out/android/QuickMatch" && shasum -a 256 *.dll | sed 's/$/ (android)/' )
echo "manifest $(shasum -a 256 "$kit/QuickMatch.json" | cut -d' ' -f1)"
echo "kit $kit"
echo "desktop $zip"
echo "android $android_zip"
