#!/usr/bin/env python3
"""Pre-flight + measurement for a world's planetfall set (Backgrounds/Resources/Worlds/<World>/Planetfall/<w>_*.png)
and, with --dock, its planet rotation sheets (Backgrounds/Resources/Worlds/Dock/<w>_rot_bare.png, _rot_far.png).

  python3 verify_planetfall_art.py DIR PREFIX [--dock DOCK_DIR] [--cells 12]      e.g.  .../Spire/Planetfall spire --dock .../Worlds/Dock

Planetfall (PlanetfallDef, PlanetfallArt, PlanetfallArtImporter; the planet itself is NOT in this folder any more):
  <p>_planet_limb.png       2048x1024, transparent above the horizon, solid below it
  <p>_cloud_deck.png        2048x1024 tileable on BOTH axes (wrap edges equal)
  <p>_cloud_deck_dark.png   2048x1024 tileable on both axes
  <p>_entry_fx.png          (512*cells)x1024, 12 cells of 512x1024 like Frost's (6144x1024). The hull sits at (256, ~338) in every cell,
                            ~147 px wide, and the fire is fire all the way: NO opening is cut in the plasma. Every cell must be
                            non-empty and no plasma may be clipped at the cell sides.
  <p>_breakthrough.png      5120x1024 = 5 cells of 1024
  <p>_entry_streaks.png     1024x2048 tileable vertically
Rotation sheets (--dock): <p>_rot_bare.png 4096x4096 = 16 views (4x4, 1024 px frames, frame 1 top-left), each non-empty (the disc is ~.91 of the frame
  width; art reaching the frame sides prints a WARN to look at); <p>_rot_far.png 1024x1024 (the same views at 256 px).
  Reminder: PlanetSpin wraps these frames on a sphere and clips outside the disc: anything painted past the rim slides round
  the rim, anything painted on the face reads flat; a tall landmark must be its own sprite on the spin axis. Compare the rotation
  gif with Frost's by eye; this script only checks the mechanical contract.
Then PRINTS the numbers PlanetfallDef needs, measured on the pixels (verify by eye on the preview; the radius is the middle of the
atmosphere rim band, not the outer halo): limbApexPx / limbEdgePx (first row with alpha >= 128 at the centre column / side columns).
Exit status 1 on any FAIL.
"""
import sys, os, argparse
import numpy as np
from PIL import Image

fails = 0
def check(ok, what):
    global fails
    print(("PASS  " if ok else "FAIL  ") + what)
    if not ok: fails += 1

def load(p):
    im = Image.open(p)
    return im, np.asarray(im.convert("RGBA")).astype(np.int16)

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("dir"); ap.add_argument("prefix")
    ap.add_argument("--dock", help="folder with <p>_rot_bare.png / <p>_rot_far.png")
    ap.add_argument("--cells", type=int, default=12, help="entry-fire cells (Frost and every later world: 12)")
    o = ap.parse_args()
    d, p = o.dir, o.prefix
    F = lambda s: os.path.join(d, f"{p}_{s}.png")

    im, a = load(F("planet_limb")); check(im.size == (2048, 1024), f"limb 2048x1024 ({im.size})")
    col = lambda x: np.nonzero(a[:, x, 3] >= 128)[0]
    apex = col(1024)[0] if len(col(1024)) else -1
    edge = [col(x)[0] for x in (0, 2047) if len(col(x))]
    print(f"      limbApexPx ~{apex}  limbEdgePx ~{int(np.mean(edge)) if edge else -1} (first opaque rows; the glow band's middle is a little above)")
    check(apex > 0 and a[:max(apex - 40, 1), 1024, 3].max() == 0, "limb is clear above its horizon")
    if not (a[min(apex + 45, 1023):, 1024, 3].min() == 255 if apex > 0 else False): print("      WARN limb is not fully solid below its horizon (older worlds ship like this; check by eye)")

    for name in ("cloud_deck", "cloud_deck_dark"):
        im, a = load(F(name)); check(im.size == (2048, 1024), f"{name} 2048x1024 ({im.size})")
        check(np.abs(a[:, 0] - a[:, -1]).mean() < 12 and np.abs(a[0] - a[-1]).mean() < 12, f"{name} tiles on both axes (wrap edges within 12 levels)")

    n = o.cells
    im, a = load(F("entry_fx")); check(im.size == (512 * n, 1024), f"entry_fx {512 * n}x1024 = {n} cells of 512x1024 ({im.size})")
    for i in range(min(n, im.size[0] // 512)):
        c = a[:, i * 512:(i + 1) * 512]
        check(int((c[..., 3] > 16).sum()) > 2000, f"entry cell {i}: plasma present ({int((c[..., 3] > 16).sum())} opaque px)")
        check(c[:, 0, 3].max() < 16 and c[:, -1, 3].max() < 16, f"entry cell {i}: plasma not clipped at the cell sides")

    im, a = load(F("breakthrough")); check(im.size == (5120, 1024), f"breakthrough 5120x1024 ({im.size})")
    check(all(a[:, i * 1024:(i + 1) * 1024, 3].max() > 0 for i in range(5)), "all 5 breakthrough cells are non-empty")
    im, a = load(F("entry_streaks")); check(im.size == (1024, 2048), f"entry_streaks 1024x2048 ({im.size})")
    check(np.abs(a[0] - a[-1]).mean() < 12, "entry_streaks tiles vertically (wrap rows within 12 levels)")
    check(int((a[..., 3] > 0).sum()) > 70000, "entry_streaks is dense enough (>70000 opaque texels)")

    if o.dock:
        im, a = load(os.path.join(o.dock, f"{p}_rot_bare.png")); check(im.size == (4096, 4096), f"rot_bare 4096x4096 ({im.size})")
        for k in range(16):
            r, c = divmod(k, 4)
            f = a[r * 1024:(r + 1) * 1024, c * 1024:(c + 1) * 1024, 3] > 16
            ys, xs = np.nonzero(f)
            if not len(xs): check(False, f"rotation frame {k + 1}: empty"); continue
            w = xs.max() - xs.min() + 1
            check(True, f"rotation frame {k + 1}: art {w}/1024 wide")
            if xs.min() <= 8 or xs.max() >= 1015 or w / 1024 > .97: print(f"      WARN rotation frame {k + 1}: art reaches the frame sides (a pole landmark sprite pointing out is fine if it is not clipped)")
            if ys.min() <= 8 or ys.max() >= 1015: print(f"      WARN rotation frame {k + 1}: art reaches the frame top/bottom (a pole landmark sprite? it must not be clipped)")
        im, a = load(os.path.join(o.dock, f"{p}_rot_far.png")); check(im.size == (1024, 1024), f"rot_far 1024x1024 ({im.size})")
    else:
        print("      (no --dock given: the planet rotation sheets were not checked)")
    print("RESULT:", "FAIL" if fails else "PASS", f"({fails} failures)")
    sys.exit(1 if fails else 0)
main()
