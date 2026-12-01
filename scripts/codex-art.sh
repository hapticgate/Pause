#!/bin/zsh
# usage: runcodex.sh <workdir> <prompt-file> <last-msg-file> [image refs...]
# at most CODEX_SLOTS codex runs at once (default 3): mkdir lock slots shared by every run of this script.
# Slot 1 is the old single lock dir, so runs of the older one-at-a-time script still count against the total.
LOCK=${CODEX_LOCK:-/tmp/pause-codex.lock.d}
SLOTS=${CODEX_SLOTS:-3}
HELD=""
while [[ -z $HELD ]]; do
  for n in {1..$SLOTS}; do
    S=$LOCK; (( n > 1 )) && S=$LOCK.$n
    if mkdir $S 2>/dev/null; then HELD=$S; break; fi
  done
  [[ -z $HELD ]] && sleep 20
done
trap "rmdir $HELD" EXIT
WD=$1; P=$2; OUT=$3; shift 3
ARGS=()
for i in "$@"; do ARGS+=(-i "$i"); done
~/.local/bin/codex exec -m gpt-5.6-luna --skip-git-repo-check -s workspace-write -C "$WD" -c model_reasoning_effort='"high"' "${ARGS[@]}" -o "$OUT" - < "$P"
