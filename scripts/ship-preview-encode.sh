#!/bin/bash
# ship-preview-encode.sh <masters-dir> <out-dir> [requested-list] -- turns *.master.mp4 clips into the shipped files:
#   <name>.mp4  mobile preview: H.264 main, yuv420p, 360x504, 30 fps, no audio, about 3 Mbit in total (380 kbit/s for 8 s or less)
#   <name>.gif  review GIF: 400x560, 10 fps (down to 4 fps / 16 colours for long clips), gifsicle-lossy, MUST be under 3 MB
# Both are SEAMLESS LOOPS: the last XF seconds of the master are cross-faded into its first XF seconds, so the loop's last frame
# runs straight into its first (the loop is XF shorter than the master).
# Only the requested clips are encoded: the names in [requested-list] (one per line; the capture job writes it), else ONLY=<name>,
# else every master in the folder. An empty selection, a missing master or an oversized GIF fails the run (exit 1).
set -uo pipefail
src="${1:?usage: ship-preview-encode.sh <masters-dir> <out-dir> [requested-list]}"
out="${2:?out dir}"
list="${3:-}"
XF="${XF:-0.5}"
names=()
if [ -n "$list" ]; then
  [ -f "$list" ] || { echo "[encode] requested list $list not found" >&2; exit 1; }
  while IFS= read -r n; do [ -n "$n" ] && names+=("$n"); done < "$list"
elif [ -n "${ONLY:-}" ]; then names+=("$ONLY")
else for m in "$src"/*.master.mp4; do [ -f "$m" ] && names+=("$(basename "$m" .master.mp4)"); done
fi
[ ${#names[@]} -gt 0 ] || { echo "[encode] no masters selected in $src" >&2; exit 1; }
mkdir -p "$out"
tmp="$(mktemp -d)"
bad=0
for name in "${names[@]}"; do
  m="$src/$name.master.mp4"
  if [ ! -f "$m" ]; then echo "[encode] FAIL $name: master missing" >&2; bad=1; continue; fi
  T=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$m") || { echo "[encode] FAIL $name: unreadable master" >&2; bad=1; continue; }
  L=$(python3 -c "print(round($T-$XF,3))")
  BR=$(python3 -c "print(int(min(380, 3000/$L)))")
  ffmpeg -y -loglevel error -i "$m" -filter_complex \
    "[0:v]split=3[a][b][c];[a]trim=0:$XF,setpts=PTS-STARTPTS[head];[b]trim=$L:$T,setpts=PTS-STARTPTS[tail];[c]trim=$XF:$L,setpts=PTS-STARTPTS[body];[tail][head]xfade=transition=fade:duration=$XF:offset=0[blend];[blend][body]concat=n=2:v=1:a=0[v]" \
    -map "[v]" -r 30 -c:v libx264 -pix_fmt yuv420p -crf 12 -preset fast "$tmp/loop.mp4" || { echo "[encode] FAIL $name: loop" >&2; bad=1; continue; }
  ffmpeg -y -loglevel error -i "$tmp/loop.mp4" -vf "scale=360:504:flags=lanczos" -r 30 -c:v libx264 -profile:v main -pix_fmt yuv420p \
    -b:v "${BR}k" -maxrate "$((BR * 14 / 10))k" -bufsize 1000k -preset slow -an -movflags +faststart "$tmp/$name.mp4" \
    && mv "$tmp/$name.mp4" "$out/$name.mp4" || { echo "[encode] FAIL $name: mp4" >&2; bad=1; continue; }
  made=0
  for step in 10:24 8:24 6:24 5:16 4:16; do
    fps=${step%:*}; cols=${step#*:}
    ffmpeg -y -loglevel error -i "$tmp/loop.mp4" -vf "fps=$fps,scale=400:560:flags=lanczos,split[a][b];[a]palettegen=max_colors=$cols:stats_mode=diff[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" -loop 0 "$tmp/raw.gif" || break
    gifsicle -O3 --lossy=120 "$tmp/raw.gif" -o "$tmp/$name.gif" 2>/dev/null || cp "$tmp/raw.gif" "$tmp/$name.gif"
    if [ "$(du -k "$tmp/$name.gif" | cut -f1)" -lt 2900 ]; then made=1; break; fi
  done
  if [ $made -ne 1 ]; then echo "[encode] FAIL $name: GIF still $(du -k "$tmp/$name.gif" | cut -f1) KB at the 4 fps / 16 colour floor (limit 3 MB)" >&2; bad=1; continue; fi
  mv "$tmp/$name.gif" "$out/$name.gif"
  echo "$name: mp4 $(du -k "$out/$name.mp4" | cut -f1) KB, gif $(du -k "$out/$name.gif" | cut -f1) KB ($fps fps), loop $L s"
done
exit $bad
