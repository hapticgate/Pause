#!/usr/bin/env python3
"""preview-clips-encode.py <raw-dir> <out-dir> [--only a,b] -- turns the roster capture masters (<raw>/<category>/<clip>.master.mp4 + .json)
into  <out>/<category>/<clip>.gif   review GIF (<= ~400 KB: 280 px wide, 12 fps, small palette, seamless loop)
      <out>/<category>/<clip>.mp4   the in-game clip (H.264 main, no B-frames, no audio, 288x404, 24 fps, ~60 KB)
checks every clip against its ship's no-drone baseline (<raw>/_baseline/base-<ship>.master.mp4) and writes
      <out>/manifest.json and <out>/contact-<category>-N.png sheets, <out>/verify.txt (the failures).
"""
import json, os, re, shutil, subprocess, sys, tempfile, glob
from PIL import Image, ImageDraw

FF = "/opt/homebrew/bin/ffmpeg"; FP = "/opt/homebrew/bin/ffprobe"; GS = "/opt/homebrew/bin/gifsicle"
XF = 0.5
GIF_KB = 400
MP4_W, MP4_H = 288, 404

def run(cmd, **kw):
    return subprocess.run(cmd, capture_output=True, text=True, **kw)

def duration(path):
    return float(run([FP, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path]).stdout.strip())

def loop(master, out):
    T = duration(master); L = round(T - XF, 3)
    fc = ("[0:v]split=3[a][b][c];[a]trim=0:%s,setpts=PTS-STARTPTS[head];[b]trim=%s:%s,setpts=PTS-STARTPTS[tail];"
          "[c]trim=%s:%s,setpts=PTS-STARTPTS[body];[tail][head]xfade=transition=fade:duration=%s:offset=0[blend];[blend][body]concat=n=2:v=1:a=0[v]") % (XF, L, T, XF, L, XF)
    r = run([FF, "-y", "-loglevel", "error", "-i", master, "-filter_complex", fc, "-map", "[v]", "-r", "30", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "10", "-preset", "fast", out])
    return r.returncode == 0, L

def make_gif(loopmp4, out, tmp, crop=True):
    # a tighter frame than the 5:7 clip (the action is in the middle and the lower part), so the subjects read bigger in a small GIF
    cr = "crop=iw*0.8:ih*0.88:iw*0.1:ih*0.12," if crop else ""
    aspect = (0.8 * 5 / (0.88 * 7)) if crop else 5 / 7
    for fps, cols, w, lossy in ((10, 24, 250, 120), (10, 20, 232, 140), (8, 20, 220, 150), (8, 16, 200, 160), (6, 16, 180, 160)):
        h = int(round(w / aspect / 2)) * 2
        raw = os.path.join(tmp, "raw.gif")
        r = run([FF, "-y", "-loglevel", "error", "-i", loopmp4, "-vf",
                 cr + "fps=%d,scale=%d:%d:flags=lanczos,split[a][b];[a]palettegen=max_colors=%d:stats_mode=diff[p];[b][p]paletteuse=dither=none:diff_mode=rectangle" % (fps, w, h, cols), "-loop", "0", raw])
        if r.returncode != 0: return None
        small = os.path.join(tmp, "small.gif")
        g = run([GS, "-O3", "--lossy=%d" % lossy, raw, "-o", small])
        src = small if g.returncode == 0 else raw
        kb = os.path.getsize(src) // 1024
        if kb <= GIF_KB or w == 180:
            shutil.move(src, out)
            return {"fps": fps, "colors": cols, "w": w, "h": h, "kb": kb}
    return None

def make_mp4(loopmp4, out, seconds):
    kbps = max(60, min(260, int(62 * 8 / seconds)))
    r = run([FF, "-y", "-loglevel", "error", "-i", loopmp4, "-vf", "scale=%d:%d:flags=lanczos" % (MP4_W, MP4_H), "-r", "24", "-c:v", "libx264", "-profile:v", "main",
             "-pix_fmt", "yuv420p", "-bf", "0", "-preset", "slow", "-b:v", "%dk" % kbps, "-maxrate", "%dk" % int(kbps * 1.5), "-bufsize", "300k", "-an", "-movflags", "+faststart", out])
    return r.returncode == 0

def bright_series(path, thr=170):
    """per-frame count of very bright pixels (bolts, beams, flashes, hit sparks) in units of 1e-4 of the frame; the backdrop is dark"""
    vf = "format=gray,lut=y='if(gt(val\\,%d)\\,255\\,0)',signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-" % thr
    r = run([FF, "-v", "error", "-i", path, "-vf", vf, "-f", "null", "-"])
    return [float(m) / 255.0 * 1e4 for m in re.findall(r"YAVG=([0-9.]+)", r.stdout)]

def newbright_series(path, base, thr=170):
    """per-frame count (1e-4 of the frame) of very bright pixels that the same hull's no-drone baseline does not show at that place:
    the drone, its bolts, beams, flashes and hit sparks (the backdrop is dark; killed enemies only subtract)"""
    m = "format=gray,lut=y='if(gt(val\\,%d)\\,255\\,0)'" % thr
    fc = "[0:v]%s[a];[1:v]%s,boxblur=2[b];[a][b]blend=all_mode=subtract,signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-" % (m, m)
    r = run([FF, "-v", "error", "-i", path, "-i", base, "-filter_complex", fc, "-f", "null", "-"])
    return [float(x) / 255.0 * 1e4 for x in re.findall(r"YAVG=([0-9.]+)", r.stdout)]

def luma_series(path):
    r = run([FF, "-v", "error", "-i", path, "-vf", "format=gray,signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-", "-f", "null", "-"])
    return [float(m) for m in re.findall(r"YAVG=([0-9.]+)", r.stdout)]

def middle_frame(gif):
    im = Image.open(gif); n = getattr(im, "n_frames", 1)
    im.seek(int(n * 0.55) % n)
    return im.convert("RGB")

def main():
    raw, out = sys.argv[1], sys.argv[2]
    only = None
    if "--only" in sys.argv: only = set(sys.argv[sys.argv.index("--only") + 1].split(","))
    os.makedirs(out, exist_ok=True)
    entries = []; fails = []
    masters = sorted(glob.glob(os.path.join(raw, "*", "*.master.mp4")))
    for m in masters:
        cat = os.path.basename(os.path.dirname(m))
        if cat == "_baseline": continue
        key = os.path.basename(m)[:-len(".master.mp4")]
        if only and key not in only: continue
        meta = {}
        jp = m.replace(".master.mp4", ".json")
        if os.path.exists(jp): meta = json.loads(open(jp).read().strip().splitlines()[0])
        os.makedirs(os.path.join(out, cat), exist_ok=True)
        with tempfile.TemporaryDirectory() as tmp:
            lp = os.path.join(tmp, "loop.mp4")
            ok, L = loop(m, lp)
            if not ok: fails.append((cat, key, "loop encode failed")); continue
            gif = os.path.join(out, cat, key + ".gif"); mp4 = os.path.join(out, cat, key + ".mp4")
            g = make_gif(lp, gif, tmp)
            if g is None: fails.append((cat, key, "gif failed")); continue
            if not make_mp4(lp, mp4, L): fails.append((cat, key, "mp4 failed")); continue
        base = os.path.join(raw, "_baseline", "base-%s.master.mp4" % str(meta.get("shipKey", "")).lower())
        luma = luma_series(m)
        bright = newbright_series(m, base) if os.path.exists(base) else bright_series(m)
        diff = bright
        frames = len(luma)
        e = {"key": key, "name": meta.get("display", key), "category": cat, "path": os.path.relpath(gif, out), "mp4": os.path.relpath(mp4, out),
             "frames": frames, "size": [g["w"], g["h"]], "gif_kb": g["kb"], "mp4_kb": os.path.getsize(mp4) // 1024, "gif_fps": g["fps"], "loop_seconds": L,
             "ship": meta.get("shipKey"), "what": meta.get("what"), "kills": meta.get("kills"),
             "luma_min": round(min(luma), 1) if luma else None, "luma_max": round(max(luma), 1) if luma else None,
             "diff": [round(d, 2) for d in diff] if diff else None}
        entries.append(e)
        print("%-12s %-34s gif %4d KB (%d fps, %dpx) mp4 %3d KB" % (cat, key, g["kb"], g["fps"], g["w"], e["mp4_kb"]), flush=True)
    if only and os.path.exists(os.path.join(out, "manifest.json")):
        have = set(e["key"] for e in entries)
        for e in json.load(open(os.path.join(out, "manifest.json"))):
            if e["key"] not in have: entries.append(e)
        entries.sort(key=lambda e: (e["category"], e["key"]))
    # visibility verdicts. NEW-BRIGHT pixels = bright pixels the no-drone baseline of the same hull lacks (the drone's body is a steady
    # floor; bolts, beams, blasts and sparks lift a frame above it). An ATTACK frame sits more than 4 units above the clip's own floor
    # (its 25th percentile). A clip passes with attack in >= 1/3 of its frames; one that fails but killed targets (kills > 0) is
    # listed as WEAK (the attack works but is thin or pulsed), one with neither as FAIL.
    weak = []
    for e in entries:
        series = e["diff"]
        if not series: e["visible_frac"] = None; fails.append((e["category"], e["key"], "no frames measured")); continue
        s = sorted(series); floor = s[len(s) // 4]
        thr = floor + 4
        e["floor"] = round(floor, 1); e["threshold"] = round(thr, 1)
        e["visible_frac"] = round(sum(1 for x in series if x > thr) / len(series), 3)
        if e["luma_max"] is not None and e["luma_max"] < 6: fails.append((e["category"], e["key"], "black clip")); continue
        if e["category"] in ("drones-idle", "ships"): continue
        if e["visible_frac"] < 1 / 3:
            (weak if (e.get("kills") or 0) > 0 else fails).append((e["category"], e["key"], "attack frames %.0f%% (kills %s)" % (e["visible_frac"] * 100, e.get("kills"))))
    open(os.path.join(out, "weak.txt"), "w").write("\n".join("%s/%s: %s" % f for f in weak) + "\n")
    json.dump(entries, open(os.path.join(out, "manifest.json"), "w"), indent=1)
    open(os.path.join(out, "verify.txt"), "w").write("\n".join("%s/%s: %s" % f for f in fails) + "\n")
    # contact sheets
    cats = sorted(set(e["category"] for e in entries))
    for cat in cats:
        items = [e for e in entries if e["category"] == cat]
        per, cols, tw = 50, 10, 150
        th = int(tw * 1.4)
        for s in range(0, len(items), per):
            chunk = items[s:s + per]
            rows = (len(chunk) + cols - 1) // cols
            sheet = Image.new("RGB", (cols * tw, rows * (th + 14)), (10, 12, 24))
            dr = ImageDraw.Draw(sheet)
            for i, e in enumerate(chunk):
                im = middle_frame(os.path.join(out, e["path"])).resize((tw, th), Image.LANCZOS)
                x, y = (i % cols) * tw, (i // cols) * (th + 14)
                sheet.paste(im, (x, y + 14))
                dr.text((x + 2, y + 1), e["key"][:24], fill=(200, 220, 255))
            sheet.save(os.path.join(out, "contact-%s-%d.png" % (cat, s // per + 1)))
    print("clips %d, failures %d" % (len(entries), len(fails)))
    for f in fails: print("FAIL %s/%s: %s" % f)

main()
