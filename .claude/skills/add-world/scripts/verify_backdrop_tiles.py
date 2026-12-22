#!/usr/bin/env python3
"""Pre-flight for a world's ground sets (Backdrop3/v1..v5/{sky,mid[,far,flow]}.png) and atlases.

  python3 verify_backdrop_tiles.py BACKDROP_DIR [--mid-size 896 4096] [--sky-size 896 1792] [--variants N (default: all v<N> present)]
                                   [--day-p90 .20 .65] [--night-p90 .15 .42] [--night 4]
                                   [--forbid-hue 345 15 ...] [--strict-margin] [--need-mask]

Since the story loops (Nov-Dec 2026) a ground set is ONE authored loop, not four small tiles:
  mid  896x4096, fully opaque (the layer everything is pinned to; ~2 screens per loop)
  sky  896x1792 (Desert: 1024x2048); far / flow are optional (transparent allowed)
Per tile it checks (the numbers WorldBackdropTest / BackdropSeamTest verify in Unity):
  - size and opacity
  - WRAP SEAM: the step at the top/bottom join against the MEDIAN step between neighbouring rows (a good wrap steps no more
    than any other row boundary)
  - STITCH LINES inside the loop (mid): the BackdropSeamTest measure. For every row boundary (cyclic) and every 64-column
    window the summed-RGB step is compared with the steps of the boundaries 2..6 rows either side; a boundary "steps" in a
    window when it is over 2x its neighbours + 6. The share of windows that step must be <= .40 (a drawn edge steps in a few
    windows, a stitch line in most). Pixel-dithered blends of two different pictures fail here and read as noise in game.
  - value p90 inside the world's band (the real per-world caps are in WorldBackdropTest; shipped mids sit at ~.24-.46, Desert and Spire are brighter at ~.55-.62, so the default band here is wide: tighten it to the world's cap), no saturated pixels in the
    forbidden hue band (none by default: Ember's lava legitimately sits near the player's red; pass --forbid-hue 345 15 and
    others for a world that must keep clear)
  - a mask.txt (32 x 64 W/B/O/C) per variant when --need-mask is given (ground_masks.py output)
Atlases (landmarks, props, smoke, ...): a JSON next to each PNG ({"sprites":[{"n","x","y","w","h"}]}, y from the BOTTOM),
every rect inside the image, >= 6 px of clear margin round each piece (WARN; --strict-margin fails), overlaps WARN.
Spire's lesson: this script cannot see composition, scale or story, and it cannot see features that fail to line up across a
join (Anchor Ward's lava canal jumped 14 px at a bridge). It only catches the mechanical faults; open the tiles at 1:1 on a
phone-sized crop and check them with the phone's import settings (mid 4096, sky 2048) before shipping.
Exit status 1 on any FAIL.
"""
import sys, os, json, argparse
import numpy as np
from PIL import Image

fails = 0
STRICT = False
def check(ok, what):
    global fails
    print(("PASS  " if ok else "FAIL  ") + what)
    if not ok: fails += 1

def hsv(a):
    rgb = a[..., :3].astype(np.float32) / 255
    mx = rgb.max(axis=2); mn = rgb.min(axis=2)
    d = mx - mn
    s = np.where(mx > 0, d / np.maximum(mx, 1e-6), 0)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    h = np.zeros_like(mx)
    m = d > 0
    rm = m & (mx == r); gm = m & (mx == g) & ~rm; bm = m & ~rm & ~gm
    h[rm] = ((g - b)[rm] / d[rm]) % 6
    h[gm] = (b - r)[gm] / d[gm] + 2
    h[bm] = (r - g)[bm] / d[bm] + 4
    return h * 60, s, mx

def row_steps(a):
    """Summed-RGB step across every row boundary y (row y-1 -> y, cyclic), per 64-column window: shape (H, W//64)."""
    rgb = a[..., :3].astype(np.int32)
    d = np.abs(rgb - np.roll(rgb, 1, axis=0)).sum(axis=2).astype(np.float32)   # (H, W)
    n = d.shape[1] // 64
    return d[:, :n * 64].reshape(d.shape[0], n, 64).mean(axis=2)

def stitch_span(a):
    """BackdropSeamTest.WorstSpan: worst share of 64-column windows that step over 2x their neighbours + 6."""
    st = row_steps(a)
    nb = sum(np.roll(st, k, axis=0) for k in (-6, -5, -4, -3, -2, 2, 3, 4, 5, 6)) / 10.0
    frac = (st > 2.0 * nb + 6.0).mean(axis=1)
    y = int(frac.argmax())
    return float(frac[y]), y

def wrap_ratio(a):
    """Top/bottom join: mean step at the wrap against the MEDIAN step between neighbouring rows (1.0 = like any other row)."""
    rgb = a[..., :3].astype(np.int32)
    step = np.abs(rgb - np.roll(rgb, 1, axis=0)).sum(axis=2).mean(axis=1)        # (H,) step into row y; y = 0 is the wrap
    return float(step[0] / max(float(np.median(step)), 1e-3))

def tile(path, size, band, forbid, role):
    name = os.path.basename(path)
    im = Image.open(path)
    sizes = size if isinstance(size, list) else [tuple(size)]
    check(im.mode in ("RGB", "RGBA") and im.size in sizes, f"{path}: size in {sizes} RGB/RGBA ({im.mode} {im.size})")
    a = np.asarray(im.convert("RGBA"))
    op = a[..., 3] > 0
    if role == "flow":
        f = op.mean()
        check(f < .25, f"{name}: flow strip {f:.3f} opaque (< .25; a fully transparent flow is allowed)")
    elif role in ("mid", "sky"):
        check(op.all(), f"{name}: fully opaque")
    if role in ("mid", "sky"):   # (a sparse flow/far strip has a median step near 0: the ratio means nothing there)
        r = wrap_ratio(a)
        check(r <= 3.0, f"{name}: wrap step {r:.2f}x the median row step (<= 3; the loop's top meets its bottom)")
    if role == "mid":
        span, y = stitch_span(a)
        check(span <= .40, f"{name}: no stitch line across the loop (worst row {y} steps in {span:.2f} of the width <= .40)")
    if role in ("mid", "sky"):
        h, s, v = hsv(a)
        p90 = float(np.percentile(v[op], 90)) if op.any() else 0
        lo, hi = band
        check(lo <= p90 <= hi, f"{name}: value p90 {p90:.3f} in {lo}-{hi}")
        for (h0, h1) in forbid:
            inband = ((h >= h0) | (h <= h1)) if h0 > h1 else ((h >= h0) & (h <= h1))
            bad = inband & (s > .5) & (v > .35) & op
            check(not bad.any(), f"{name}: no saturated pixels in hue {h0}-{h1} ({int(bad.sum())})")

def atlas(png, margin):
    j = os.path.splitext(png)[0] + ".json"
    im = Image.open(png); a = np.asarray(im.convert("RGBA"))
    check(im.mode == "RGBA" and max(im.size) <= 4096, f"{os.path.basename(png)}: RGBA, no side over 4096 ({im.size})")
    if not os.path.exists(j): print(f"      {os.path.basename(png)}: no .json next to it (not a sprite atlas?), skipped"); return
    sp = json.load(open(j)).get("sprites")
    if sp is None: print(f"      {os.path.basename(j)}: not a sprite list (loop/spot data), skipped"); return
    H = im.size[1]; boxes = []
    for s in sp:
        x, y, w, hh = s["x"], s["y"], s["w"], s["h"]
        ok = 0 <= x and x + w <= im.size[0] and 0 <= y and y + hh <= H
        top = H - y - hh
        if ok:
            cell = a[top:top + hh, x:x + w, 3]
            ys, xs = np.nonzero(cell > 16)
            if len(xs):
                m = min(xs.min(), ys.min(), w - 1 - xs.max(), hh - 1 - ys.max())
                if m < margin:
                    print(f"      WARN {s['n']}: margin {m} px (< {margin})")
                    if STRICT: ok = False
        boxes.append((x, top, x + w, top + hh, s["n"]))
        if not ok: check(False, f"{os.path.basename(png)}: {s['n']} rect/margin")
    for i in range(len(boxes)):
        for k in range(i + 1, len(boxes)):
            A, B = boxes[i], boxes[k]
            if A[0] < B[2] and B[0] < A[2] and A[1] < B[3] and B[1] < A[3]:
                print(f"      WARN {os.path.basename(png)}: {A[4]} overlaps {B[4]} (animation frames may share a cell)")
                if STRICT: check(False, f"{os.path.basename(png)}: {A[4]} overlaps {B[4]}")
    check(True, f"{os.path.basename(png)}: {len(sp)} sprites checked")

if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("dir")
    ap.add_argument("--mid-size", nargs=2, type=int, default=[896, 4096])
    ap.add_argument("--sky-size", nargs=2, type=int, default=None, help="default: 896x1792 or Desert's 1024x2048")
    ap.add_argument("--variants", type=int, default=0, help="ground sets to check (default: every v<N> folder present; Spire has 5)")
    ap.add_argument("--day-p90", nargs=2, type=float, default=[.20, .65])
    ap.add_argument("--night-p90", nargs=2, type=float, default=[.15, .42])
    ap.add_argument("--night", type=int, nargs="*", default=[])
    ap.add_argument("--forbid-hue", nargs=2, type=float, action="append")
    ap.add_argument("--atlas-margin", type=int, default=6)
    ap.add_argument("--need-mask", action="store_true")
    ap.add_argument("--strict-margin", action="store_true", help="fail (not just warn) on atlas pieces closer than --atlas-margin to their cell edge")
    a = ap.parse_args()
    STRICT = a.strict_margin
    forbid = [tuple(x) for x in (a.forbid_hue or [])]
    nvar = a.variants or sum(1 for f in os.listdir(a.dir) if f.startswith("v") and f[1:].isdigit() and os.path.isdir(os.path.join(a.dir, f)))
    print(f"      checking {nvar} ground set(s)")
    skies = [tuple(a.sky_size)] if a.sky_size else [(896, 1792), (1024, 2048)]
    for v in range(1, nvar + 1):
        d = os.path.join(a.dir, f"v{v}")
        if not os.path.isdir(d): check(False, f"v{v} folder missing"); continue
        band = tuple(a.night_p90) if v in a.night else tuple(a.day_p90)
        for role, size in (("sky", skies), ("mid", [tuple(a.mid_size)])):
            p = os.path.join(d, role + ".png")
            if os.path.exists(p): tile(p, size, band, forbid, role)
            else: check(False, f"{p} missing")
        for role in ("far", "flow"):
            p = os.path.join(d, role + ".png")
            if os.path.exists(p): tile(p, [Image.open(p).size], band, forbid, role)
        if a.need_mask: check(os.path.exists(os.path.join(d, "mask.txt")), f"v{v}/mask.txt exists (ground_masks.py output)")
    for f in sorted(os.listdir(a.dir)):
        if f.endswith(".png"): atlas(os.path.join(a.dir, f), a.atlas_margin)
    print("RESULT:", "FAIL" if fails else "PASS", f"({fails} failures)")
    sys.exit(1 if fails else 0)
