"""The story loops' ALIVE pass: the live, animated pixels over a painted Verdant ground (VerdantBaked's overlays: ov_<i>.png, 8 frames side by
side at 125 ms, screen px at the .49 altitude, drawn unscaled and ungraded, pinned to the ground). Every effect is drawn here from a seeded,
loop-periodic field (frame 8 = frame 0), and every site is hand-placed from the story onto a thing the painting shows (a chimney, a jetty,
the pump's outfall, the fall's lip), each inside its keep-out disc. Nothing scattered.
    python3 alive.py <world> [--install] [--gif out.gif|out.mp4] [--crops '[[x0,y0,x1,y1],...]']
--install writes ov_<i>.png (+ a .meta per new strip) and overlays.json into Backdrop3/v<n>/, keeping the entries it does not own (the beacon).
--gif renders each site over the drawn ground at in-game scale, looped, for review.
Effects: smoke (a cook fire's or a chimney's rising plume, optional ember glow at its foot), flow (foam streaks running down a polyline:
an outfall, a fall's face, a breach), glints (sun glints winking on open water), mist (low haze breathing over still water or a plunge
pool), birds (egrets standing in the shallows, one lifting its wings in turn; or a wheeling flock), paddler (a dugout holding station,
its paddle dipping, rings spreading), leaves (autumn leaves fluttering down over the canopy)."""
import sys, os, json, math, uuid, re, numpy as np
from PIL import Image
from scipy import ndimage as nd
REPO = os.environ.get('REPO', '/Users/sina/Developer/Pause')
RES = REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/'
S = 1080 * .98 / 896            # screen px per tile texel (preview.py's scale)
F = 8

def pnoise(h, w, period_y, scale, seed):
    """a smooth noise field, periodic in y with period_y (so a field scrolled period_y/8 a frame loops in 8 frames) and in x with w"""
    r = np.random.default_rng(seed).random((period_y, w))
    f = nd.gaussian_filter(r, scale, mode='wrap'); f = (f - f.min()) / max(f.max() - f.min(), 1e-6)
    reps = int(math.ceil((h + period_y) / period_y)) + 1
    return np.tile(f, (reps, 1))

def blob(img, cx, cy, r, col, a):
    h, w = img.shape[:2]; yy, xx = np.mgrid[0:h, 0:w]
    g = np.exp(-((xx - cx) ** 2 + (yy - cy) ** 2) / (2 * r * r)) * a
    over(img, g, col)

def over(img, alpha, col):
    alpha = np.clip(alpha, 0, 1)[..., None]; c = np.array(col, float) / 255
    img[..., :3] = img[..., :3] * (1 - alpha) + c * alpha * 1.0
    img[..., 3:] = img[..., 3:] + alpha * (1 - img[..., 3:])

def premul_to_straight(img):
    a = img[..., 3:]; rgb = np.where(a > 1e-4, img[..., :3] / np.maximum(a, 1e-4), 0)
    return np.concatenate([np.clip(rgb, 0, 1), a], -1)

def canvas(w, h): return np.zeros((h, w, 4))

# ---- effects: each returns (frames [F x h x w x 4 premultiplied], pivot px, py) ----------------------------------------------------
WIND = 1      # the one wind every smoke column leans with: +1 = toward the tile's right (east), as every painted smoke in the Verdant loops drifts
def smoke(seed, height=70, width=34, col=(190, 192, 186), alpha=.9, ember=False, lean=10):
    h, w = height, width; per = 48; step = per // F
    N = pnoise(h, w, per, 3.2, seed); fr = []
    yy, xx = np.mgrid[0:h, 0:w]; t = (h - 1 - yy) / (h - 1)                    # 0 at the foot, 1 at the top
    cx = w / 2 + lean * t ** 1.6 * WIND; sig = 2.2 + 9 * t                     # (was: the lean's side picked by the seed's parity -- two winds at once)
    col_mask = np.exp(-((xx - cx) ** 2) / (2 * sig ** 2)) * np.clip(t * 9, 0, 1) * (1 - t) ** .9
    for f in range(F):
        n = N[(yy + f * step) % per, xx]
        a = col_mask * np.clip(n * 1.6 - .2, 0, 1) * alpha
        im = canvas(w, h); over(im, a, col)
        if ember:
            k = .75 + .25 * math.cos(2 * math.pi * (f + seed) / F) * (1 if f % 3 else .6)
            blob(im, w / 2, h - 4, 1.4, (255, 150, 60), .95 * k); blob(im, w / 2, h - 4, 3.2, (255, 110, 40), .35 * k)
        fr.append(im)
    return fr, w / 2, h - 4

def flow(seed, pts, width, col=(225, 238, 230), alpha=.5, pad=6):
    """foam streaks running along the polyline pts (in the strip's own px), looping: a streak field periodic along the path"""
    P = np.array(pts, float); x0, y0 = P.min(0) - width - pad; x1, y1 = P.max(0) + width + pad
    w, h = int(x1 - x0), int(y1 - y0); P = P - [x0, y0]
    seg = np.diff(P, axis=0); L = np.hypot(seg[:, 0], seg[:, 1]); cum = np.concatenate([[0], np.cumsum(L)]); tot = cum[-1]
    yy, xx = np.mgrid[0:h, 0:w]; best = np.full((h, w), 1e9); s_at = np.zeros((h, w))
    for i in range(len(seg)):
        d = seg[i] / L[i]; px, py = xx - P[i, 0], yy - P[i, 1]; t = np.clip(px * d[0] + py * d[1], 0, L[i])
        dist = np.hypot(px - t * d[0], py - t * d[1]); m = dist < best; best[m] = dist[m]; s_at[m] = cum[i] + t[m]
    per = 64; rng = np.random.default_rng(seed); lanes = 9
    phase = rng.random(lanes) * per; lens = 8 + rng.random(lanes) * 14
    across = np.clip(best / width, 0, 1); lane = np.minimum((across * lanes).astype(int), lanes - 1)
    side = 1 - across ** 2; fr = []
    for f in range(F):
        u = (s_at - f * per / F - phase[lane]) % per
        a = np.clip(1 - np.abs(u - lens[lane] / 2) / (lens[lane] / 2), 0, 1) ** .8 * side * alpha
        a *= np.clip(s_at / 6, 0, 1) * np.clip((tot - s_at) / 10, 0, 1)
        im = canvas(w, h); over(im, a, col); fr.append(im)
    return fr, -x0, -y0          # the pivot is the polyline's own origin (pts are relative to it)

def glints(seed, w, h, n, col=(236, 246, 236), alpha=.85, region=None):
    rng = np.random.default_rng(seed); fr = [canvas(w, h) for _ in range(F)]; placed = 0
    while placed < n:
        x, y = rng.random() * (w - 6) + 3, rng.random() * (h - 6) + 3
        if region is not None and not region(x, y): continue
        f0 = int(rng.integers(F)); placed += 1
        for df, k in ((0, .55), (1, 1.0), (2, .45)):
            im = fr[(f0 + df) % F]; blob(im, x, y, .8, col, alpha * k)
            if df == 1:
                for dx, dy in ((2, 0), (-2, 0), (0, 2), (0, -2)): blob(im, x + dx * .9, y + dy * .9, .6, col, alpha * .35)
    return fr, w / 2, h / 2

def mist(seed, w, h, col=(228, 236, 230), alpha=.22):
    yy, xx = np.mgrid[0:h, 0:w]
    env = np.exp(-(((xx - w / 2) / (w * .34)) ** 2 + ((yy - h / 2) / (h * .32)) ** 2))
    env *= np.clip(np.minimum.reduce([xx, w - 1 - xx, yy * w / h, (h - 1 - yy) * w / h]) / (w * .18), 0, 1)     # no edge left at the strip's border
    A = pnoise(h, w, h, 9, seed)[:h]; B = pnoise(h, w, h, 9, seed + 1)[:h]; fr = []
    for f in range(F):
        sx = 3 * math.sin(2 * math.pi * f / F); k = .5 + .5 * math.cos(2 * math.pi * f / F)
        a = np.roll(A, int(round(sx)), 1) * k + np.roll(B, -int(round(sx)), 1) * (1 - k)
        im = canvas(w, h); over(im, env * np.clip(a * 1.6 - .3, 0, 1) * alpha, col); fr.append(im)
    return fr, w / 2, h / 2

def egret(im, x, y, flap, z=1.5):
    """a little white egret standing in the shallows, seen from above: body, neck, a wingspan when it flaps (z: its size)"""
    W = (238, 240, 234)
    blob(im, x + 2 * z, y + 3 * z, 2.6 * z, (10, 30, 24), .35)                   # its shadow on the water
    if flap > 0:
        for sd in (-1, 1):
            for k in range(1, 6): blob(im, x + sd * k * 1.3 * z * flap, y + (1 - .6 * k * flap) * z, 1.1 * z, W, .95)
    blob(im, x, y, 1.7 * z, W, 1); blob(im, x + 1.2 * z, y - 2.2 * z, 1.0 * z, W, 1); blob(im, x + 1.6 * z, y - 3.6 * z, .7 * z, (220, 180, 60), 1)

def birds(seed, spots, w, h):
    rng = np.random.default_rng(seed); fr = []
    turn = [int(rng.integers(F)) for _ in spots]
    for f in range(F):
        im = canvas(w, h)
        for (x, y), t0 in zip(spots, turn):
            d = (f - t0) % F; flap = {0: .7, 1: 1.0, 2: .6}.get(d, 0)
            egret(im, x, y - (1.5 if d == 1 else 0), flap)
        fr.append(im)
    return fr, w / 2, h / 2

def flock(seed, w, h, n=5, col=(36, 30, 26), shadow=True):
    """a small flock wheeling: each bird a flapping chevron on a slow circle; the strip shows its arc"""
    rng = np.random.default_rng(seed); birds_ = [(rng.random() * 2 * math.pi, .6 + .4 * rng.random(), int(rng.integers(F))) for _ in range(n)]
    fr = []
    for f in range(F):
        im = canvas(w, h)
        for ang, rad, f0 in birds_:
            a = ang + 2 * math.pi * f / F / 4; x = w / 2 + math.cos(a) * rad * w * .36; y = h / 2 + math.sin(a) * rad * h * .36
            up = (f + f0) % 4 < 2; dx, dy = -math.sin(a), math.cos(a)
            for s in (-1, 1):
                for k in range(1, 4):
                    blob(im, x + s * (-dy) * k * 1.2 - dx * k * .5, y + s * dx * k * 1.2 - dy * k * .5 - (1 if up else -.3) * k * .5, .75, col, .95)
            blob(im, x, y, .9, col, 1)
            if shadow: blob(im, x + 9, y + 12, 1.6, (0, 0, 0), .18)
        fr.append(im)
    return fr, w / 2, h / 2

def paddler(seed, ang_deg=0, hull=(120, 82, 50)):
    w = h = 44; fr = []; c = w / 2
    ca, sa = math.cos(math.radians(ang_deg)), math.sin(math.radians(ang_deg))
    def P(u, v): return c + u * ca - v * sa, c + u * sa + v * ca          # u along the dugout, v across
    for f in range(F):
        im = canvas(w, h)
        for k in range(2):                                                    # rings spreading from the hull (one every half loop)
            r = 6 + ((f + k * 4) % F) * 2.2; a = .28 * (1 - ((f + k * 4) % F) / F)
            yy, xx = np.mgrid[0:h, 0:w]; ring = np.exp(-((np.hypot((xx - c) / 1.6, yy - c) - r) ** 2) / 1.2) * a
            over(im, ring, (220, 236, 226))
        for u in np.linspace(-9, 9, 19):
            x, y = P(u, 0); blob(im, x, y, 1.5 * (1 - (abs(u) / 10) ** 4) + .2, hull, 1)
        x, y = P(1, 0); blob(im, x, y, 1.5, (52, 40, 30), 1); blob(im, x, y, .9, (200, 170, 120), 1)     # the fisher, a hat
        side = 1 if f < 4 else -1; s = (f % 4) / 3
        x0, y0 = P(1 + 2 - 6 * s, side * 1.5); x1, y1 = P(1 - 4 * s, side * 6)
        for t in np.linspace(0, 1, 6): blob(im, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, .55, (70, 50, 30), 1)
        if f % 4 == 2:
            bx, by = P(-3, side * 6.5); blob(im, bx, by, 1.6, (230, 240, 232), .55)
        fr.append(im)
    return fr, c, c

def leaves(seed, w, h, n=10, cols=((214, 110, 40), (230, 160, 50), (180, 70, 36), (236, 190, 70))):
    rng = np.random.default_rng(seed); L = []
    for _ in range(n):
        L.append((rng.random() * w, rng.random() * h, rng.random() * 2 * math.pi, cols[int(rng.integers(len(cols)))], 4 + rng.random() * 3))
    fr = []
    for f in range(F):
        im = canvas(w, h)
        for x, y, ph, col, fall in L:
            yy = (y + fall * f) % h; xx = x + 3 * math.sin(ph + 2 * math.pi * f / F)
            env = min(1, yy / 10, (h - yy) / 10)
            for dy in (h * -1, 0, h):
                if 0 <= yy + dy < h:
                    sp = abs(math.cos(ph + 2 * math.pi * f / F * 2))
                    blob(im, xx - .7 * sp, yy + dy, .7, col, env); blob(im, xx + .7 * sp, yy + dy, .7, col, env)
                    blob(im, xx + 2, yy + dy + 3, .9, (0, 0, 0), .15 * env)
        fr.append(im)
    return fr, w / 2, h / 2

# ---- the worlds' sites (tile texels), from their stories -----------------------------------------------------------------------------
def sites_verdant2():
    """Hullhaven, the Landing Delta, as repainted 2026-11-30 (mostly abandoned, the swamp taking it back). Every site has a story reason (story.md's
    placement table); nothing is scattered. Smoke only from the four chimneys the painting shows still lived in -- one kept house in Hullhaven by the
    hull, the rice grower on the island's nose, the last polder family on the dyke, the fishing camp's smoker; one fisher paddling home on the East Arm;
    the river still pouring through the breach; the pump house's sluice draining the polders by gravity; a low haze over the Lily Mere."""
    s = []
    s.append(('smoke', 735, 1745, dict(seed=10, height=70)))                                  # Hullhaven's one kept house, by the hull's East Arm jetty
    s.append(('smoke', 600, 949, dict(seed=11, height=62, alpha=.8)))                        # the rice grower's house at the paddies on the island's nose
    s.append(('smoke', 817, 2606, dict(seed=12, height=62, alpha=.8)))                       # the last polder family's house on the dyke's edge
    s.append(('smoke', 333, 3583, dict(seed=41, height=66, ember=True)))                     # the fishing camp's fish smoker (the camp's one used hut)
    s.append(('paddler', 752, 1590, dict(seed=51, ang_deg=96)))                              # the kept house's fisher paddling home down the East Arm
    s.append(('flow', 470, 2700, dict(seed=72, pts=[(0, 0), (22, 4), (48, 14)], width=8, alpha=.42)))     # the breach, the river still pouring in
    s.append(('flow', 512, 3172, dict(seed=71, pts=[(0, 0), (-14, 8), (-30, 18), (-42, 26)], width=6)))    # the dead pump's sluice, draining by gravity
    s.append(('mist', 190, 2880, dict(seed=91, w=200, h=170, alpha=.3)))                     # haze over the Lily Mere, the delta's stillest water
    return s


# ---- live birds (VerdantBirds.cs): the sprite sheet, drawn in code, and the layout's flocks ------------------------------------------
def egret_sheet(cell=36, ss=4):
    """rows: 0 flight facing up (0..5 one wingbeat, 6..7 glide), 1 the flight's shadows, 2 standing (0 stand, 1 peck) + their shadows (2, 3)"""
    from PIL import ImageDraw, ImageFilter
    C = cell * ss; Wt = (242, 244, 238, 255); Gy = (196, 204, 202, 255); Bill = (226, 186, 64, 255); Leg = (34, 32, 30, 255)
    def flyer(span, sweep, lift):
        im = Image.new('RGBA', (C, C)); d = ImageDraw.Draw(im); c = C / 2; u = ss
        for sd in (-1, 1):                                               # the wings: a tapered blade from the shoulder, primaries a little grey
            root_f, root_b = (c + sd * 2 * u, c - 2.5 * u), (c + sd * 2 * u, c + 3 * u)
            tip = (c + sd * 15 * u * span, c + (sweep - lift) * u)
            mid_f = (c + sd * 8 * u * span, c - (2.6 + lift * .4) * u); mid_b = (c + sd * 8 * u * span, c + (3.2 - lift * .3) * u)
            d.polygon([root_f, mid_f, tip, mid_b, root_b], fill=Wt)
            d.polygon([mid_f, tip, ((mid_f[0] + tip[0]) / 2, (mid_b[1] + tip[1]) / 2 + .5 * u)], fill=Gy)
        d.ellipse((c - 2.4 * u, c - 6 * u, c + 2.4 * u, c + 5 * u), fill=Wt)                  # the body
        d.ellipse((c - 1.7 * u, c - 9.5 * u, c + 1.7 * u, c - 5.5 * u), fill=Wt)              # the folded neck and head
        d.polygon([(c - .6 * u, c - 9.2 * u), (c + .6 * u, c - 9.2 * u), (c, c - 13 * u)], fill=Bill)
        for sd in (-.7, .7): d.line([(c + sd * u, c + 4.5 * u), (c + sd * 1.3 * u, c + 11 * u)], fill=Leg, width=int(.9 * u))   # legs trailing
        return im
    def stander(peck):
        im = Image.new('RGBA', (C, C)); d = ImageDraw.Draw(im); c = C / 2; u = ss
        d.ellipse((c - 2.6 * u, c - 3 * u, c + 2.6 * u, c + 6 * u), fill=Wt)
        hy = c - (9.5 if peck else 6.5) * u; hx = c + (1.5 if peck else .6) * u
        d.line([(c, c - 2 * u), ((c + hx) / 2 + .8 * u, (c + hy) / 2), (hx, hy)], fill=Wt, width=int(1.8 * u))   # the S of the neck
        d.ellipse((hx - 1.4 * u, hy - 1.4 * u, hx + 1.4 * u, hy + 1.4 * u), fill=Wt)
        d.polygon([(hx - .5 * u, hy - .8 * u), (hx + .5 * u, hy - .8 * u), (hx + (1.2 if peck else .3) * u, hy - 4.2 * u)], fill=Bill)
        d.ellipse((c - 1.8 * u, c + 4 * u, c + 1.8 * u, c + 7.5 * u), fill=Gy)                 # the tail, in shade
        return im
    def shadow(im, blur=1.6, a=.34):
        al = np.asarray(im)[..., 3].astype(float) / 255
        al = np.asarray(Image.fromarray((al * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur * ss))).astype(float) / 255 * a
        z = np.zeros(al.shape + (4,)); z[..., 3] = al; z[..., :3] = [.04, .1, .08]
        return Image.fromarray((z * 255).round().astype(np.uint8), 'RGBA')
    beat = [(1.0, 1.5, 0), (.86, 0, 2.5), (.62, -1, 4), (.5, 0, 3), (.7, 2.5, 1), (.92, 3, -1)]     # span, sweep, lift: down- then up-stroke
    fly = [flyer(*b) for b in beat] + [flyer(1.02, 1.2, 0), flyer(1.0, 2, .5)]
    std = [stander(False), stander(True)]
    sheet = Image.new('RGBA', (C * 8, C * 3))
    for i, f in enumerate(fly): sheet.alpha_composite(f, (i * C, 0)); sheet.alpha_composite(shadow(f, 2.2, .3), (i * C, C))
    for i, f in enumerate(std): sheet.alpha_composite(f, (i * C, 2 * C)); sheet.alpha_composite(shadow(f, 1.2, .42), ((i + 2) * C, 2 * C))
    return sheet.resize((cell * 8, cell * 3), Image.LANCZOS), cell

BIRDS = {'verdant2': dict(
    # three flocks of egrets, each in its own wetland: the drowned polders and the Narrows' east marsh; the west backswamps and the Lily
    # Mere's shallows; the karst bend's marsh at the head. None crosses the river: they stay off the flight lane's middle.
    flocks=[dict(n=5, roosts=[dict(x=790, y=3030, r=40), dict(x=800, y=3500, r=35), dict(x=832, y=2810, r=20)]),
            dict(n=4, roosts=[dict(x=150, y=2580, r=40), dict(x=100, y=2900, r=28), dict(x=110, y=3180, r=35)]),
            dict(n=3, roosts=[dict(x=765, y=505, r=28), dict(x=785, y=630, r=28)])],
    # never stand or land here: the town and the hull, the paddies, the karst post, the dyke and its pump house, the fishing camp, the weir
    avoid=[dict(x=430, y=1460, r=200), dict(x=600, y=1760, r=150), dict(x=480, y=1200, r=110), dict(x=240, y=440, r=150),
           dict(x=600, y=950, r=45), dict(x=840, y=2660, r=50), dict(x=490, y=2700, r=45), dict(x=495, y=2900, r=40), dict(x=505, y=3100, r=40), dict(x=555, y=3170, r=45),
           dict(x=310, y=3640, r=75), dict(x=652, y=3640, r=50)],
    plan='Verdant/backdrop_story_v2~/plan.png', water=[(34, 86, 78), (44, 110, 96), (64, 126, 108)]),
  'verdant1': dict(
    # the Highland Edge: two small flocks of egrets wading at the Lower River's gravel bars, flying the valley below the Edge;
    # none goes near the falls, the stair and shrine, the Crown, the terraces or the intake, and none crosses onto the plateau's lane
    flocks=[dict(n=4, roosts=[dict(x=762, y=618, r=24), dict(x=746, y=1238, r=24)]),
            dict(n=3, roosts=[dict(x=756, y=2480, r=24), dict(x=758, y=3305, r=18), dict(x=704, y=3648, r=24)])],
    avoid=[dict(x=600, y=2030, r=120), dict(x=480, y=2520, r=150), dict(x=450, y=1100, r=200), dict(x=300, y=600, r=200), dict(x=700, y=782, r=44), dict(x=270, y=2960, r=60)],
    plan='Verdant/backdrop_story_v1~/plan.png', water=[(40, 128, 120), (176, 166, 130), (20, 60, 50)])}

def install_birds(key):
    (world, v), _ = SITES[key]; cfg = BIRDS[key]; d = f'{RES}{world}/Backdrop3/v{v}/'
    plan = np.asarray(Image.open(REPO + '/Pause/Assets/Art/Worlds/' + cfg['plan']).convert('RGB')).astype(int)
    for f in cfg['flocks']:
        for r in f['roosts']:                                        # every roost is open water (marsh, polder, the mere) and clear of every avoid disc
            ys, xs = np.mgrid[-r['r']:r['r'] + 1:3, -r['r']:r['r'] + 1:3]; m = xs ** 2 + ys ** 2 <= r['r'] ** 2
            px = plan[(r['y'] + ys[m]) % 4096, np.clip(r['x'] + xs[m], 0, 895)]
            wet = np.mean([min(np.abs(c - np.array(w)).sum() for w in cfg['water']) < 24 for c in px])
            clear = all(math.hypot(a['x'] - r['x'], a['y'] - r['y']) > a['r'] + r['r'] for a in cfg['avoid'])
            assert wet >= .7 and clear, (r, wet, clear)
            assert not (VLANE[0] < r['x'] < VLANE[1]), r
    sheet, cell = egret_sheet(); sheet = cap_luminance(sheet); p = d + 'birds.png'; sheet.save(p, optimize=True)
    data = dict(cellW=cell, cellH=cell, flocks=cfg['flocks'], avoid=cfg['avoid'])
    json.dump(data, open(d + 'birds.json', 'w'), indent=1)
    for f, src in (('birds.png', 'beasts.png'), ('birds.json', 'beasts.json')):
        if not os.path.exists(d + f + '.meta'):
            open(d + f + '.meta', 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, open(d + src + '.meta').read()))
    print(f'{key}: birds {sum(f["n"] for f in cfg["flocks"])} in {len(cfg["flocks"])} flocks, sheet {sheet.size}')

VLANE = (299, 597)

def cap_luminance(im, cap=.6):
    """WorldBackdropTest's atlas ceiling (AtlasMaxLuminance .66, as drawn: the alpha-weighted mean Rec.709 luminance of the sheet's opaque
    pixels x its peak alpha): a sheet over `cap` is scaled down (colour only, alpha kept), as alive_fx.cap_luminance does for the alive
    pass -- white egrets, steam and glints come out a light grey, as the game's other set-piece art is."""
    a = np.asarray(im.convert('RGBA')).astype(float) / 255; al = a[..., 3]; m = al > .01
    if not m.any(): return im
    lum = a[..., :3] @ np.array([.2126, .7152, .0722])
    drawn = float((lum[m] * al[m]).sum() / al[m].sum()) * min(1., float(al.max()))
    if drawn <= cap: return im
    k = cap / drawn
    return Image.fromarray(np.dstack([(a[..., :3] * k * 255).round().astype(np.uint8), (al * 255).round().astype(np.uint8)]), 'RGBA')

def sites_verdant1():
    """The Highland Edge in autumn (the pixel-finished repaint, 2026-11-30): the Great Fall pouring off the channel's ledge into the plunge-pool
    cistern on the Edge's lip and its steam rising, the cistern's outlet spouting into the Lower River, the Old Ones' channel spilling over the
    Edge in its two spouts, autumn leaves drifting down onto the Lower River, sun glints on the Tarn, and the hermit's chimney smoke by the Tarn
    (the one lived-in place). (The gauge's beacon stays; the egrets on the Lower River's gravel bars are live birds.)"""
    s = []
    s.append(('flow', 574, 1975, dict(seed=111, pts=[(0, 0), (12, 6), (22, 16), (30, 30)], width=16, alpha=.5)))       # the Great Fall's sheet
    s.append(('mist', 640, 1985, dict(seed=113, w=110, h=90, alpha=.3)))                                               # its steam over the cistern
    s.append(('flow', 688, 2032, dict(seed=114, pts=[(0, 0), (10, 2), (18, 5)], width=6, alpha=.5)))                   # the cistern's outlet
    s.append(('flow', 686, 764, dict(seed=121, pts=[(0, 0), (10, 2), (20, 6)], width=7, alpha=.5)))                    # the channel's two spouts
    s.append(('flow', 686, 800, dict(seed=123, pts=[(0, 0), (10, 2), (20, 6)], width=7, alpha=.5)))
    s.append(('mist', 714, 784, dict(seed=122, w=64, h=70, alpha=.2)))
    s.append(('smoke', 275, 2931, dict(seed=151, height=60, alpha=.75)))                                               # the hermit's chimney
    for k, (x, y) in enumerate([(748, 380), (760, 2650)]):                    # only where the valley's tallest gold canopy overhangs the river
        s.append(('leaves', x, y, dict(seed=131 + k, w=96, h=130, n=7)))                                               # leaves drifting onto the river
    s.append(('glints', 240, 3090, dict(seed=141, w=110, h=90, n=6)))                                                  # the Tarn's open water
    return s

SITES = {'verdant2': (('Verdant', 2), sites_verdant2), 'verdant1': (('Verdant', 1), sites_verdant1)}

EFFECT = dict(smoke=smoke, flow=flow, glints=glints, mist=mist, birds=birds, flock=flock, paddler=paddler, leaves=leaves)

def build(key):
    (world, v), fn = SITES[key]; out = []
    for kind, x, y, kw in fn():
        kw = dict(kw)
        if kind in ('flow',):
            kw['pts'] = [(px * S, py * S) for px, py in kw['pts']]; kw['width'] = kw['width'] * S
        frames, pvx, pvy = EFFECT[kind](**kw)
        st = [premul_to_straight(f) for f in frames]
        out.append(dict(kind=kind, x=x, y=y, px=float(pvx), py=float(pvy), frames=st))
    return world, v, out

def strip(frames):
    h, w = frames[0].shape[:2]; a = np.concatenate(frames, 1)
    return Image.fromarray((np.clip(a, 0, 1) * 255).round().astype(np.uint8), 'RGBA'), w, h

def install(key):
    world, v, items = build(key); d = f'{RES}{world}/Backdrop3/v{v}/'
    cur = json.load(open(d + 'overlays.json'))['overlays']; keep = [o for o in cur if o['kind'] in ('beacon', 'crashplane', 'starship', 'ropebridge', 'terraces')]
    used = {o['i'] for o in keep}; meta0 = open(d + f"ov_{keep[0]['i']}.png.meta").read() if keep else None
    for o in cur:
        if o not in keep:
            for f in (f"ov_{o['i']}.png", f"ov_{o['i']}.png.meta"):
                if os.path.exists(d + f): os.remove(d + f)
    i = 1; ovs = list(keep)
    for it in items:
        while i in used: i += 1
        im, w, h = strip(it['frames']); im = cap_luminance(im); p = d + f'ov_{i}.png'; im.save(p, optimize=True)
        if not os.path.exists(p + '.meta'): open(p + '.meta', 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, meta0))
        ovs.append(dict(i=i, kind=it['kind'], x=it['x'], y=it['y'], px=round(it['px'], 3), py=round(it['py'], 3), w=w, h=h)); used.add(i)
    json.dump(dict(overlays=ovs), open(d + 'overlays.json', 'w'))
    tex = sum(o['w'] * 8 * o['h'] for o in ovs); print(f'{key}: {len(ovs)} overlays ({len(items)} alive), {tex / 1e6:.2f} M strip texels')

def drawn(a, k=.95):
    v = a.max(-1); nv = 1 - np.power(np.clip(1 - v, 0, 1), k); return np.clip(a * (nv / np.maximum(v, 1e-4))[..., None], 0, 1)

def gif(key, out, crops):
    """crops: [(x0, y0, x1, y1) tile texels] -- each shown at in-game scale, with every installed overlay drawn over it, 3 loops"""
    world, v, _ = build(key); d = f'{RES}{world}/Backdrop3/v{v}/'
    ovs = json.load(open(d + 'overlays.json'))['overlays']
    g = np.asarray(Image.open(d + 'mid.png').convert('RGB')).astype(float) / 255; g = drawn(g)
    G = Image.fromarray((g * 255).round().astype(np.uint8)); G = G.resize((round(896 * S), round(4096 * S)), Image.BILINEAR)
    strips = {o['i']: Image.open(d + f"ov_{o['i']}.png").convert('RGBA') for o in ovs}
    panels = []
    for f in range(F):
        row = []
        for (x0, y0, x1, y1) in crops:
            base = G.crop((round(x0 * S), round(y0 * S), round(x1 * S), round(y1 * S))).convert('RGBA')
            for o in ovs:
                s = strips[o['i']]; fr = s.crop((f * o['w'], 0, (f + 1) * o['w'], o['h']))
                X = round(o['x'] * S - o['px'] - x0 * S); Y = round(o['y'] * S - o['py'] - y0 * S)
                paste_clip(base, fr, X, Y)
            row.append(base)
        W = sum(r.width for r in row) + 12 * (len(row) + 1); H = max(r.height for r in row) + 24
        P = Image.new('RGBA', (W, H), (16, 18, 22, 255)); x = 12
        for r in row: P.alpha_composite(r, (x, 12)); x += r.width + 12
        panels.append(P.convert('RGB'))
    if out.endswith('.mp4'):                       # 6 loops at 8 fps, H.264 (no palette: the GIF's 256 colours tint the haze)
        import tempfile, subprocess
        with tempfile.TemporaryDirectory() as td:
            for n, p in enumerate(panels * 6):
                q = Image.new('RGB', (p.width + p.width % 2, p.height + p.height % 2), (16, 18, 22)); q.paste(p, (0, 0)); q.save(f'{td}/f{n:03d}.png')
            subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', '8', '-i', f'{td}/f%03d.png', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '16', out], check=True)
    else:
        frames = panels * 3
        frames[0].save(out, save_all=True, append_images=frames[1:], duration=125, loop=0, optimize=True)
    print(out, panels[0].size)

def paste_clip(base, fr, X, Y):
    x0, y0 = max(0, -X), max(0, -Y); x1, y1 = min(fr.width, base.width - X), min(fr.height, base.height - Y)
    if x1 > x0 and y1 > y0: base.alpha_composite(fr.crop((x0, y0, x1, y1)), (X + x0, Y + y0))

# ---- a port of VerdantBirds.Flock (the same rule and the same xorshift stream) for the review video --------------------------------------
class _Rng:
    def __init__(s, seed): s.s = (seed * 2654435761 + 1) & 0xffffffff or 1
    def next(s):
        x = s.s; x ^= (x << 13) & 0xffffffff; x ^= x >> 17; x ^= (x << 5) & 0xffffffff; s.s = x; return x / 4294967296.0

class PyFlock:
    SP, CFG = 7.0, dict(speed=22., standMin=9., standRange=12., bow=.22, alt=.16, flapFor=1.1, glideFor=1.4, stayChance=.3)
    def __init__(s, data, seed):
        s.d = data; s.r = _Rng(seed); c = s.CFG; s.birds = []; s.at = []; s.timer = []
        for f, fl in enumerate(data['flocks']):
            s.at.append(int(s.r.next() * len(fl['roosts'])) % len(fl['roosts'])); s.timer.append(2 + s.r.next() * c['standRange'])
            for i in range(fl['n']):
                b = dict(flock=f, roost=s.at[f], to=s.at[f], flying=False, x=0., y=0., alt=0., heading=s.r.next() * 360, peckT=s.r.next() * 3,
                         pecking=False, frame=0, u=0., wait=0., ex=0., ey=0., flights=0)
                b['x'], b['y'] = s.spot(b, s.at[f]); s.birds.append(b)
    def avoided(s, x, y): return any((x - a['x']) ** 2 + (y - a['y']) ** 2 <= a['r'] ** 2 for a in s.d['avoid'])
    def spot(s, me, r):
        c = s.d['flocks'][me['flock']]['roosts'][r]
        for _ in range(40):
            a = s.r.next() * 6.2832; rr = math.sqrt(s.r.next()) * c['r'] * .85
            px, py = c['x'] + math.cos(a) * rr, c['y'] + math.sin(a) * rr
            if s.avoided(px, py): continue
            if all(((q['ex'] if q['flying'] else q['x']) - px) ** 2 + ((q['ey'] if q['flying'] else q['y']) - py) ** 2 >= s.SP ** 2 for q in s.birds if q is not me): return px, py
        return c['x'], c['y']
    def depart(s, f):
        n = len(s.d['flocks'][f]['roosts']); to = (s.at[f] + 1 + int(s.r.next() * (n - 1))) % n; stayed = 0; lag = 0.
        for b in s.birds:
            if b['flock'] != f or b['flying'] or b['roost'] == to: continue
            if b['roost'] == s.at[f] and stayed == 0 and s.r.next() < s.CFG['stayChance']: stayed += 1; continue
            b['to'] = to; b['wait'] = lag; lag += .15 + s.r.next() * .3; b['flying'] = True; b['u'] = -1.; b['ex'], b['ey'] = s.spot(b, to)
        s.at[f] = to; s.timer[f] = s.CFG['standMin'] + s.r.next() * s.CFG['standRange']
    def takeoff(s, b):
        c = s.CFG; b['sx'], b['sy'] = b['x'], b['y']; dx, dy = b['ex'] - b['sx'], b['ey'] - b['sy']; dist = max(1., math.hypot(dx, dy))
        side = -1. if s.r.next() < .5 else 1.
        b['cx'] = (b['sx'] + b['ex']) * .5 - dy / dist * dist * c['bow'] * side; b['cy'] = (b['sy'] + b['ey']) * .5 + dx / dist * dist * c['bow'] * side
        b['dur'] = dist * (1 + c['bow']) / c['speed']; b['h'] = min(48., max(12., dist * c['alt'])); b['u'] = 0.; b['fc'] = 0.
    def step(s, dt):
        c = s.CFG
        for f in range(len(s.timer)):
            if any(b['flock'] == f and b['flying'] for b in s.birds): continue
            s.timer[f] -= dt
            if s.timer[f] <= 0: s.depart(f)
        for b in s.birds:
            if not b['flying']:
                b['peckT'] -= dt
                if b['peckT'] <= 0: b['pecking'] = not b['pecking']; b['peckT'] = (.5 + s.r.next() * .4) if b['pecking'] else (1.5 + s.r.next() * 4)
                b['frame'] = 1 if b['pecking'] else 0; continue
            if b['u'] < 0:
                b['wait'] -= dt
                if b['wait'] > 0: continue
                s.takeoff(b)
            b['u'] = min(1., b['u'] + dt / max(.1, b['dur'])); u = b['u']; t = u - math.sin(2 * math.pi * u) / (2 * math.pi) * .35; o = 1 - t
            b['x'] = o * o * b['sx'] + 2 * o * t * b['cx'] + t * t * b['ex']; b['y'] = o * o * b['sy'] + 2 * o * t * b['cy'] + t * t * b['ey']
            tx = 2 * o * (b['cx'] - b['sx']) + 2 * t * (b['ex'] - b['cx']); ty = 2 * o * (b['cy'] - b['sy']) + 2 * t * (b['ey'] - b['cy'])
            b['alt'] = b['h'] * math.sin(math.pi * u)
            if tx * tx + ty * ty > 1e-6: b['heading'] = math.degrees(math.atan2(tx, -ty))
            b['fc'] += dt; cyc = c['flapFor'] + c['glideFor']
            flap = u < .2 or u > .82 or (b['fc'] % cyc) < c['flapFor']
            b['frame'] = int(b['fc'] * 10) % 6 if flap else 6 + (int(b['fc'] * 2) & 1)
            if u >= 1: b.update(flying=False, alt=0., x=b['ex'], y=b['ey'], roost=b['to'], pecking=False, frame=0); b['flights'] += 1; b['peckT'] = 1 + s.r.next() * 3

def birds_video(key, out, crops, seconds=48, fps=24, seed=1990 * 37 + 2):
    """the live birds (the port above) over the drawn ground and the installed overlays, at in-game scale"""
    import tempfile, subprocess
    world, v, _ = build(key); d = f'{RES}{world}/Backdrop3/v{v}/'
    data = json.load(open(d + 'birds.json')); sheet = Image.open(d + 'birds.png').convert('RGBA'); cw = data['cellW']
    cell = lambda r, c: sheet.crop((c * cw, r * cw, (c + 1) * cw, (r + 1) * cw))
    ovs = json.load(open(d + 'overlays.json'))['overlays']; strips = {o['i']: Image.open(d + f"ov_{o['i']}.png").convert('RGBA') for o in ovs}
    g = drawn(np.asarray(Image.open(d + 'mid.png').convert('RGB')).astype(float) / 255)
    G = Image.fromarray((g * 255).round().astype(np.uint8)).resize((round(896 * S), round(4096 * S)), Image.BILINEAR)
    fl = PyFlock(data, seed); dt = 1 / fps
    for _ in range(int(2 * fps)): fl.step(dt)
    with tempfile.TemporaryDirectory() as td:
        for n in range(int(seconds * fps)):
            fl.step(dt); fr8 = int(n * dt * 8) % 8; row = []
            for (x0, y0, x1, y1) in crops:
                base = G.crop((round(x0 * S), round(y0 * S), round(x1 * S), round(y1 * S))).convert('RGBA')
                for o in ovs:
                    st = strips[o['i']]; paste_clip(base, st.crop((fr8 * o['w'], 0, (fr8 + 1) * o['w'], o['h'])), round(o['x'] * S - o['px'] - x0 * S), round(o['y'] * S - o['py'] - y0 * S))
                for pass_ in (0, 1):
                    for b in fl.birds:
                        sc = 1 + b['alt'] / 160
                        if pass_ == 0: im = cell(1, b['frame']) if b['flying'] else cell(2, 2 + b['frame']); bx, by, sc = b['x'] + b['alt'] * .45, b['y'] + b['alt'] * .6, 1
                        else: im = cell(0, b['frame']) if b['flying'] else cell(2, b['frame']); bx, by = b['x'], b['y']
                        im = im.resize((max(1, round(cw * sc)),) * 2, Image.BILINEAR).rotate(-b['heading'], resample=Image.BICUBIC)
                        paste_clip(base, im, round(bx * S - x0 * S - im.width / 2), round(by * S - y0 * S - im.height / 2))
                row.append(base)
            Wd = sum(r.width for r in row) + 12 * (len(row) + 1); Hd = max(r.height for r in row) + 24
            Wd += Wd % 2; Hd += Hd % 2
            P = Image.new('RGBA', (Wd, Hd), (16, 18, 22, 255)); x = 12
            for r in row: P.alpha_composite(r, (x, 12)); x += r.width + 12
            P.convert('RGB').save(f'{td}/f{n:04d}.png')
        subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-framerate', str(fps), '-i', f'{td}/f%04d.png', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '18', out], check=True)
    print(out, 'flights', sum(b['flights'] for b in fl.birds))

if __name__ == '__main__':
    key = sys.argv[1]
    if '--install' in sys.argv:
        install(key)
        if key in BIRDS: install_birds(key)
    if '--gif' in sys.argv:
        crops = json.loads(sys.argv[sys.argv.index('--crops') + 1]) if '--crops' in sys.argv else [[260, 1240, 780, 1800], [400, 2640, 896, 3260], [0, 2640, 420, 3100], [220, 3520, 760, 3800]]
        gif(key, sys.argv[sys.argv.index('--gif') + 1], crops)
    if '--birds' in sys.argv:
        crops = json.loads(sys.argv[sys.argv.index('--crops') + 1]) if '--crops' in sys.argv else [[600, 2740, 896, 3580], [20, 2500, 330, 3260], [260, 1240, 780, 1800]]
        birds_video(key, sys.argv[sys.argv.index('--birds') + 1], crops)
