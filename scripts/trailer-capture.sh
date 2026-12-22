#!/bin/bash
# trailer-capture.sh -- headless gameplay clips for the Season 3 + Spire marketing video (60 fps H.264 mp4, no HUD unless asked).
#
#   TRAILER_SHOTS="planetfall:16,fly:15,elite:carillon:20,boss:30" scripts/trailer-capture.sh
#
#   TRAILER_SHOTS    comma list: planetfall | fly | levelup | elite:<name> | boss, each with an optional :seconds (see
#                    Pause/Assets/Marketing/MarketingRunner.Trailer.cs). Default planetfall.
#   TRAILER_WORLD    world index (default 7 = Spire)     TRAILER_SHIP  ship id (default 5)     TRAILER_WARMUP  s of unrecorded flying (15)
#   TRAILER_W/H      1080 x 1920 (default, Shorts + the master the 16:9 cut is built from) or 1920 x 1080 (native wide)
#   TRAILER_HUD=1    draw the UI into the footage (level-up picks, chest, score; experimental)   TRAILER_HYPE=1  full drone squad
#   MC_OUT           output root (default <checkout>/Builds/Trailer); clips are <MC_OUT>/video/raw/<world>_<shot>.mp4
#
# Unity runs in -batchmode WITH graphics through unity-batch.sh (the one-at-a-time queue) in a DISPOSABLE COPY of the project
# (<checkout>-trailer, APFS-cloned Library) with its own product name, so developer mode and the capture's PlayerPrefs live in a
# throwaway domain and never touch the editor's save. Exit status: Unity's.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/.." && pwd)"
abs() { case "$1" in /*) printf '%s' "$1";; *) printf '%s/%s' "$PWD" "$1";; esac; }
OUT="$(abs "${MC_OUT:-$REPO/Builds/Trailer}")"
PROJ="$(abs "${TRAILER_PROJECT:-$(dirname "$REPO")/$(basename "$REPO")-trailer}")"
PRODUCT="Pause-trailer"
DOMAIN="unity.WinterPeace.$PRODUCT"

mkdir -p "$PROJ/Pause" "$OUT"
for item in Assets ProjectSettings Packages; do
  rsync -a --delete "$REPO/Pause/$item/" "$PROJ/Pause/$item/" || { echo "[trailer] sync of $item failed" >&2; exit 1; }
done
if [ ! -d "$PROJ/Pause/Library" ]; then
  echo "[trailer] cloning Library (APFS clonefile)..." >&2
  cp -Rc "$REPO/Pause/Library" "$PROJ/Pause/Library" || { echo "[trailer] Library clone failed" >&2; exit 1; }
fi
sed -i '' -E "s/^([[:space:]]*productName:).*/\1 $PRODUCT/" "$PROJ/Pause/ProjectSettings/ProjectSettings.asset"
defaults delete "$DOMAIN" >/dev/null 2>&1   # a fresh, empty profile every run

export MC_OUT="$OUT"
export UNITY_BATCH_NO_QUIT=1
"$HERE/unity-batch.sh" -projectPath "$PROJ/Pause" -executeMethod TrailerPreviewCapture.Run "$@"
STATUS=$?
defaults delete "$DOMAIN" >/dev/null 2>&1; killall cfprefsd 2>/dev/null
echo "[trailer-capture] unity exit $STATUS, clips in $OUT/video/raw"
exit $STATUS
