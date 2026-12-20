#!/bin/bash
# ship-preview-smoke.sh -- the capture must FAIL when the ultimate never fires. Withholds the trigger for one clip and checks
# that the job exits nonzero and publishes no master.   scripts/ship-preview-smoke.sh
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="$(mktemp -d)/raw"
SHIPPREVIEW_SMOKE_WITHHOLD=1 SHIPPREVIEW_SHIPS=1 SHIPPREVIEW_KINDS=stock SHIPPREVIEW_OUT="$OUT" FINAL="$OUT/../final" "$HERE/ship-preview-capture.sh"
STATUS=$?
if [ $STATUS -eq 0 ]; then echo "[smoke] FAIL: a clip with no ultimate was accepted"; exit 1; fi
if ls "$OUT"/*.master.mp4 >/dev/null 2>&1; then echo "[smoke] FAIL: a master was published anyway"; exit 1; fi
echo "[smoke] ok: withheld trigger failed the job (exit $STATUS), nothing published"
