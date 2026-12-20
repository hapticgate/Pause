#!/bin/bash
# ship-preview-capture.sh -- headless ship preview clips (ultimate stock / full, secret power) for the in-game training videos.
#
#   scripts/ship-preview-capture.sh                       # all 16 ships, 3 clips each -> masters, GIFs, mobile MP4s
#   SHIPPREVIEW_SHIPS=14 scripts/ship-preview-capture.sh  # one ship (ids comma separated); SHIPPREVIEW_KINDS=stock,full,power
#   SHIPPREVIEW_OUT=<dir>   masters (default <checkout>/Builds/ShipPreview/raw; relative paths are made absolute from here)
#   FINAL=<dir>             GIFs + MP4s (default <checkout>/Builds/ShipPreview)
#   SHIPPREVIEW_METHOD=DumpInfo   writes ship-info.json (the in-game card text) instead of clips
#
# Unity runs in -batchmode WITH graphics (no -nographics) through unity-batch.sh (the one-at-a-time queue) in a DISPOSABLE
# COPY of the project (<checkout>-ship-preview, APFS-cloned Library) with its own product name, so the capture's PlayerPrefs
# (developer flags, ship and colour ownership, Paragon) live in a throwaway domain and never touch the editor's save.
# Exit status: Unity's, then the encoder's. Needs ffmpeg, ffprobe, gifsicle.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/.." && pwd)"
abs() { case "$1" in /*) printf '%s' "$1";; *) printf '%s/%s' "$PWD" "$1";; esac; }
OUT="$(abs "${SHIPPREVIEW_OUT:-$REPO/Builds/ShipPreview/raw}")"
FINAL="$(abs "${FINAL:-$REPO/Builds/ShipPreview}")"
METHOD="${SHIPPREVIEW_METHOD:-CaptureShip}"
PROJ="$(abs "${SHIPPREVIEW_PROJECT:-$(dirname "$REPO")/$(basename "$REPO")-ship-preview}")"
PRODUCT="Pause-shipPreview"
DOMAIN="unity.WinterPeace.$PRODUCT"

mkdir -p "$PROJ/Pause" "$OUT" "$FINAL"
for item in Assets ProjectSettings Packages; do
  rsync -a --delete "$REPO/Pause/$item/" "$PROJ/Pause/$item/" || { echo "[ship-preview] sync of $item failed" >&2; exit 1; }
done
if [ ! -d "$PROJ/Pause/Library" ]; then
  echo "[ship-preview] cloning Library (APFS clonefile)..." >&2
  cp -Rc "$REPO/Pause/Library" "$PROJ/Pause/Library" || { echo "[ship-preview] Library clone failed" >&2; exit 1; }
fi
sed -i '' -E "s/^([[:space:]]*productName:).*/\1 $PRODUCT/" "$PROJ/Pause/ProjectSettings/ProjectSettings.asset"
defaults delete "$DOMAIN" >/dev/null 2>&1   # a fresh, empty profile every run

export SHIPPREVIEW_OUT="$OUT"
export UNITY_BATCH_NO_QUIT=1
rm -f "$OUT/requested.txt"
"$HERE/unity-batch.sh" -projectPath "$PROJ/Pause" -executeMethod "ShipPreviewCapture.$METHOD" "$@"
STATUS=$?
defaults delete "$DOMAIN" >/dev/null 2>&1; killall cfprefsd 2>/dev/null
echo "[ship-preview-capture] unity exit $STATUS"
[ $STATUS -ne 0 ] && exit $STATUS
[ "$METHOD" = CaptureShip ] || exit 0
exec "$HERE/ship-preview-encode.sh" "$OUT" "$FINAL" "$OUT/requested.txt"
