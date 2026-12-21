#!/bin/bash
# Launch the Mac app as a brand-new player: every local save is wiped first
# (PlayerPrefs, the persistentDataPath files: progress, atlas log, kill-cam archive,
# Season 2 marker, tutorial and hint flags), so the gate, the cold open and the
# first-time hints play every time.
#
# Used by `make mac-fresh` (build, wipe, launch) and `make mac-fresh-open`
# (wipe, launch the existing build). A copy of what was wiped is kept in
# Pause/Builds/fresh-backup/<time>/ (git-ignored) in case you want it back.
#
# NOTE: on macOS the Unity editor's Play mode reads the same PlayerPrefs file
# (unity.WinterPeace.Pause), so this also resets the editor's play-mode save.
# The test shards' prefs (Pause-shard*) are left alone.
set -euo pipefail

APP="${1:-Pause/Builds/Mac/Pause.app}"
DOMAIN="unity.WinterPeace.Pause"
PREFS="$HOME/Library/Preferences/$DOMAIN.plist"
DATA_DIRS=("$HOME/Library/Application Support/WinterPeace/Pause" "$HOME/Library/Application Support/$DOMAIN")

if [ ! -d "$APP" ]; then
  echo "No app at $APP: run 'make mac-fresh' (it builds first)." >&2
  exit 1
fi

# The app must be closed, or it writes its prefs back on quit.
if pgrep -x Pause >/dev/null; then
  osascript -e 'quit app "Pause"' >/dev/null 2>&1 || true
  for _ in 1 2 3 4 5 6 7 8 9 10; do pgrep -x Pause >/dev/null || break; sleep 0.5; done
  pkill -x Pause 2>/dev/null || true
fi

BACKUP="Pause/Builds/fresh-backup/$(date +%Y%m%d-%H%M%S)"
mkdir -p "$BACKUP"
[ -f "$PREFS" ] && cp "$PREFS" "$BACKUP/"
for d in "${DATA_DIRS[@]}"; do [ -d "$d" ] && cp -R "$d" "$BACKUP/$(basename "$d")"; done

# defaults delete clears cfprefsd's cached copy too (a plain rm can be undone by the cache).
defaults delete "$DOMAIN" >/dev/null 2>&1 || true
rm -f "$PREFS"
for d in "${DATA_DIRS[@]}"; do rm -rf "$d"; done

echo "Wiped local save (backup in $BACKUP). Launching as a first-time player."
echo "If the app signs in to a cloud save it can restore progress: stay signed out for a true first run."
open "$APP"
