"""Tide v2 "The Greyling Field": the ALIVE pass (2026-11-30) -- the live overlays at the spots the story names (story.md, "Placement"), so the
abandoned field reads as quiet but not dead: Marta's flare still burning at its boom's tip, the red aircraft-warning lamps on Marta's derrick and
crane, the Quarters and Tern's legs blinking on their solar cells, the channel buoys and the Merrow's mooring buoy blinking, the Merrow's one lit
window, gulls wheeling over their colony on the Quarters, the flood tide breaking round the rigs' legs, the Kestrel's stumps and the Merrow's bow,
the sheen weeping from the broken pipe at the Kink, and the fisher's small boat rocking in the Kestrel's lee. The painted tile is unchanged;
every site stands on its painted thing, inside the field's keep-out discs.
    python3 alive.py [--install] [--preview out.mp4 y0 y1]
--install writes Backdrop3/v2/overlays.png + .json (TideBaked: the BackdropAtlas sprites ov<i>_00..07, the overlays, the keep-outs) and
placement_r3~/install_tide_v2.json (TideBakedTest's manifest). Every Tide overlay runs at its kind's frame time (TidePropsTuning: 125 ms)."""
import sys, os, json, re, uuid, math
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, '..', '..', 'src~', 'story_sketch'))
import alive_fx as fx
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
OUT = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds', 'Tide', 'Backdrop3', 'v2') + '/'
MAN = os.path.join(ASSETS, 'Art', 'Worlds', 'Tide', 'placement_r3~') + '/'
F = fx.F


def flare(c, color=(1., .62, .22), core=(1., .90, .60), r=.30, lean=(.10, -.18)):
    """a gas flare at a boom's tip: a small tongue of flame leaning downwind (north-east), its hot core and its outer lobe changing shape on a
    fixed eight-frame sequence (never noise), pixel art in three levels; the burner's dark tip always shows under it (a solid pixel)"""
    fh, fw = c.shape[:2]; yy, xx = np.mgrid[0:fh, 0:fw]; out = []
    cx, cy = fw / 2, fh / 2
    seq = (1.0, .82, 1.12, .9, 1.18, .86, 1.04, .78)
    wob = (0, 1, -1, 1, 0, -1, 1, 0)
    for f in range(F):
        s = seq[f]; a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)) + np.array(color)
        R = r * min(fw, fh) * s
        tx, ty = cx + lean[0] * fw * s + wob[f] * .6, cy + lean[1] * fh * s
        for k, (ox, oy, rr, lv, cc) in enumerate(((0, 0, R, .5, color), ((tx - cx) * .5, (ty - cy) * .5, R * .8, .75, color),
                                                (tx - cx, ty - cy, R * .55, .75, color), (0, -R * .15, R * .5, 1., core))):
            d = ((xx - cx - ox) ** 2 + (yy - cy - oy) ** 2) <= rr ** 2
            put = d & (lv >= a)
            a = np.where(put, lv, a); col = np.where(put[..., None], np.array(cc), col)
        a[int(cy), int(cx)] = 1.; col[int(cy), int(cx)] = core
        out.append(np.dstack([col, a]))
    return out


def boat(c, hull=(.50, .40, .28), deck=(.62, .57, .45), cabin=(.74, .74, .68), foam=(.56, .66, .62), ang=-20.):
    """the fisher's small boat lying to the current: a wooden hull, a white wheelhouse, rocking one pixel and back over the eight frames, a
    small ripple ring spreading round it (it is not under way: no wake)"""
    fh, fw = c.shape[:2]; yy, xx = np.mgrid[0:fh, 0:fw]; out = []
    cx, cy = fw / 2, fh / 2
    rock = (0, 0, .5, 1, 1, .5, 0, 0)
    ca, sa = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    for f in range(F):
        a = np.zeros((fh, fw)); col = np.zeros((fh, fw, 3)) + np.array(foam)
        rr = 3 + f * .9
        ring = np.abs(np.hypot((xx - cx) / 1.25, yy - cy) - (fh * .18 + rr)) < .6
        a = np.where(ring, .5 if f < 5 else .25, a)
        u = (xx - cx - rock[f]) * ca + (yy - cy) * sa; v = -(xx - cx - rock[f]) * sa + (yy - cy) * ca
        L, Wd = fh * .22, fw * .07
        h = (np.abs(v) <= L) & (np.abs(u) <= Wd * np.clip(1.15 - np.abs(v + L * .25) / (L * 1.3), .25, 1))
        dk = h & (np.abs(u) <= Wd * .55) & (v > -L * .7)
        cb = h & (np.abs(u) <= Wd * .6) & (v > L * .05) & (v < L * .45)
        for m, cc in ((h, hull), (dk, deck), (cb, cabin)):
            a = np.where(m, 1., a); col = np.where(m[..., None], np.array(cc), col)
        out.append(np.dstack([col, a]))
    return out


fx.KIND['flare'] = flare
fx.KIND['boat'] = boat
RED = dict(color=(1., .2, .12), halo=.45, core=1.6)


def site(kind, what, fx_, x, y, w, h, **kw): return dict(kind=kind, what=what, fx=fx_, x=x, y=y, w=w, h=h, kw=kw)


# sites: tile texels on the PAINTED tile (read off it, gridded crops), see story.md's placement table. One wind for the whole field: from the
# south-west, so every flame and plume leans north-east (up and to the right). The flood tide runs north up the Sound: every surf trail and the
# sheen run north (ang -90).
AMB = dict(color=(1., .72, .32), dark=(.38, .26, .12), halo=.5, core=1.4)
SURF = dict(color=(.56, .66, .62), n=4, ang=-90, length=.3, alpha=.7, solid=1.)
SHEEN = dict(color=(.48, .52, .47), n=6, ang=-96, length=.34, alpha=.45, solid=.5)
SITES = [
    # 3  Marta: the flare still burning off the leaking well at its boom's tip, its two red aircraft-warning lamps
    site('platform', "Marta's flare at the boom tip", 'flare', 802, 2689, 22, 22, lean=(.20, -.24)),
    site('platform', "Marta's derrick top warning lamp", 'beacon', 662, 2447, 12, 12, on=2, **RED),
    site('platform', "Marta's crane jib warning lamp", 'beacon', 777, 2486, 12, 12, on=3, **RED),
    site('platform', "the flood breaking round Marta's south-west leg", 'current', 625, 2618, 18, 30, seed=41, **SURF),
    site('platform', "the flood breaking round Marta's south-east leg", 'current', 759, 2584, 18, 30, seed=42, **SURF),
    site('platform', "the flood round the flare boom's foot", 'current', 802, 2680, 16, 26, seed=43, **SURF),
    # 3b The Quarters: its solar-cell lamp on the north-east leg, the gull colony wheeling over its roof, surf at its south legs
    site('platform', "the Quarters' corner warning lamp", 'beacon', 750, 2255, 12, 12, on=2, **RED),
    site('platform', 'gulls over their colony on the Quarters', 'gulls', 702, 2290, 70, 60, n=5, seed=23),
    site('platform', "the flood round the Quarters' south-west leg", 'current', 655, 2352, 16, 28, seed=44, **SURF),
    site('platform', "the flood round the Quarters' south-east leg", 'current', 752, 2348, 16, 28, seed=45, **SURF),
    # 2  Tern on its sandbar: two of its leg-top lamps still blink
    site('wreck', "Tern's north leg-top lamp", 'beacon', 205, 2972, 12, 12, on=2, **RED),
    site('wreck', "Tern's east leg-top lamp", 'beacon', 287, 3131, 12, 12, on=3, **RED),
    # 1  the supply route: the channel buoys' lights, red west and green east (each pair's own blink), the red one adrift at the Narrows
    *[site('buoys', 'channel buoy (%s, %d)' % (c, y), 'beacon', x, y, 12, 12, on=on, halo=.45, core=1.4,
           color=(1., .2, .12) if c == 'red' else (.35, 1., .45), dark=(.40, .10, .06) if c == 'red' else (.10, .32, .14))
      for (x, y, c, on) in ((247, 3640, 'red', 2), (688, 3640, 'green', 3), (307, 3150, 'red', 2), (631, 3150, 'green', 3),
                            (328, 2700, 'red', 2), (544, 2700, 'green', 3), (355, 1460, 'red', 2), (619, 1460, 'green', 3),
                            (230, 700, 'red', 2), (662, 700, 'green', 3), (302, 2190, 'red', 1))],
    # 5  the Kestrel: the flood running past its stumps; the fisher's boat lies in their lee (north of them, in the Sound's edge)
    site('wreck', "the flood past the Kestrel's stumps", 'current', 340, 2040, 40, 40, seed=46, **SURF),
    site('wreck', "the fisher's boat in the Kestrel's lee", 'boat', 372, 1985, 26, 30),
    # 4  the Kink: the thin sheen weeping from the broken pipe, carried north by the flood
    site('wreck', 'the sheen from the Kink, carried north', 'current', 632, 1925, 36, 70, seed=47, **SHEEN),
    site('wreck', 'the sheen from the Kink, carried north', 'current', 600, 1820, 44, 80, seed=48, **SHEEN),
    # 6  the Merrow: its mooring buoy's light, the old hand's lit window and his stove smoke from the funnel, the flood round its bow
    site('freighter', "the Merrow's mooring buoy light", 'beacon', 691, 1308, 12, 12, on=4, **AMB),
    site('freighter', "the Merrow's lit deckhouse window", 'beacon', 762, 995, 10, 10, on=8, **AMB),
    site('freighter', "the old hand's stove smoke from the Merrow's funnel", 'smoke', 758, 946, 44, 64, lean=.9, src=(.32, .9), n=4, r0=.05, r1=.13, rise=.8,
         color=(.50, .52, .50)),
    site('freighter', "the flood round the Merrow's bow", 'current', 700, 1270, 30, 36, seed=49, **SURF),
]


def sites(tile): return list(SITES)


def build():
    tile = fx.load_drawn(OUT + 'mid.png', 'tide_night')
    return fx.render(tile, sites(tile))


def install(rendered):
    sheet, sprites = fx.best_atlas(rendered)
    H, W = sheet.shape[:2]
    Image.fromarray(sheet, 'RGBA').save(OUT + 'overlays.png', optimize=True)
    cur = json.load(open(OUT + 'overlays.json'))
    ovs = []; man = []
    for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
        lb = fx.lit_box(frames, tlx, tly); px, py = fw / 2, fh / 2
        anim = float(np.mean([(fr[..., 3] > .05 * 255).sum() for fr in frames]))
        ovs.append(dict(i=i, kind=s['kind'], x=s['x'], y=s['y'], px=px, py=py, w=fw, h=fh, ms=125,
                        lit=[round(lb[0] - tlx), round(lb[1] - tly), round(lb[2] - tlx), round(lb[3] - tly)]))
        man.append(dict(overlay=i, kind=s['kind'], what=s['what'], effect=s['fx'], draw=True, frames=F, frame_px=[fw, fh], frame_ms=125, loop_s=1.0,
                        phase='random per overlay (TideDirector), never shared', site_texel=[s['x'], s['y']],
                        frame_topleft_screen_px=[round(tlx, 3), round(tly, 3)], lit_box_screen_px=[round(q, 3) for q in lb],
                        anim_px_per_frame=int(round(anim)),
                        blend='alpha over the graded ground, UNGRADED and UNSCALED, pinned to the tile (scrolls with it, no parallax, no bob)'))
    cur.update(sheetW=W, sheetH=H, sprites=sprites, overlays=ovs)
    json.dump(cur, open(OUT + 'overlays.json', 'w'), separators=(',', ':'))
    m = json.load(open(MAN + 'install_tide_v2.json'))
    m['overlays'] = man
    m['alive'] = 'the alive pass, 2026-11-30: Art/Worlds/Tide/backdrop_story_v2~/alive.py draws every overlay (no prop strip behind them)'
    json.dump(m, open(MAN + 'install_tide_v2.json', 'w'), indent=1)
    print(len(ovs), 'overlays, sheet', W, 'x', H, '%.0f KB RGBA32' % (W * H * 4 / 1024))


def check_discs():
    d = json.load(open(OUT + 'overlays.json'))['keepouts']; bad = 0
    for s in map(fx.anchored, sites(None)):
        best = min(math.hypot(min(abs(s['x'] - k['x']), 896 - abs(s['x'] - k['x'])), min(abs(s['y'] - k['y']), 4096 - abs(s['y'] - k['y']))) - k['r'] for k in d)
        if best > 0: print('OUTSIDE every disc by %.0f texels:' % best, s['what'], s['x'], s['y']); bad += 1
    return bad


if __name__ == '__main__':
    r = build()
    if '--install' in sys.argv: install(r)
    if check_discs(): raise SystemExit('a live overlay outside the keep-out discs')
    if '--preview' in sys.argv:
        k = sys.argv.index('--preview')
        fx.preview('tide_night', OUT + 'mid.png', r, sys.argv[k + 1], int(sys.argv[k + 2]), int(sys.argv[k + 3]), loops=8)
