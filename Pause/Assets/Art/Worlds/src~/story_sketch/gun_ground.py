"""GUN GROUND: the story's ground for a low pass's ground cannons (GroundCannons, BackdropDirector.Guns / GunGround.cs).
Every story loop names where its guns stand: discs {i, kind, x, y, r} in tile texels, each with a one-line story reason in the
story.md placement table. Ember keeps its discs in overlays.json (`guns`); every other world in Backdrop3/v<n>/guns.json
({tileW, tileH, guns}). This script CHECKS a variant's discs and REPLAYS the low pass's placement over every travel offset.
    REPO=<ws> python3 gun_ground.py check <World> <v> [...]       the discs: on firm ground, clear of every prop / overlay / site keep-out
    REPO=<ws> python3 gun_ground.py replay <World> <v> [...]      the placement replay: cannons per low pass, at every travel offset
    REPO=<ws> python3 gun_ground.py map <World> <out.png> <v> [...]   a placement map per variant, side by side
    REPO=<ws> python3 gun_ground.py write <World> <v> <guns.py>   write guns.json (+ .meta) from GUNS=[(kind, x, y, r), ...] in the file
THE RULES the check enforces (GroundCannons on a world whose story names its gun ground -- BackdropDirector.GunGroundOnly):
  * a cannon's footprint (rx = .75 x its base, ry = .6 x; GroundCannonTuning.Core) stands wholly inside one disc (GunGround.On) and wholly
    on its story ground class in the mask (need 1: every one of the 21 samples GroundPlanner.Match takes), else wholly on its land fallback;
    never on water (Tide's afloat fallback is not used on gun ground);
  * a disc touches no prop, overlay, placed prop, elite site or decal site keep-out (the 'hard' keep-outs below); it may lie inside a
    COVER keep-out (a story loop's discs over the whole painted place) -- that is the painted place itself, where nothing else is dealt;
  * a disc on the dealt free ground (outside the cover) is reported: a dealt piece may take it (still legal, the search skips it).
THE REPLAY (GroundCannons.Place): at the dive's SeedAt (.35 of it, the ground drawn ~1.09 x) three cannons are seeded -- one in the view's
band [.12, .42] x top, one in [.5, .82] x top, one just above the view [top + .259, top + 1.859] -- each by an exhaustive search of the
gun ground (Find then Scan), MinSpacing 2 u from the others; then one more above the view each time the newest has ridden below .7 x top,
the ground travelling at the low pass's speed (~.14 u/s) to the wind-down. Over every travel offset (8 texels apart), on a 1080 x 1920 and a
1080 x 2400 phone, with 3 random choice orders, it reports the minimum per pass of: cannons placed, cannons seen in view while the pass is
hostile, and seeds in view. The guarantee: >= 2 placed and >= 1 seen on every pass."""
import sys, os, json, math, uuid, numpy as np
from PIL import Image, ImageDraw, ImageFont

REPO = os.environ.get('REPO', '/Users/sina/Developer/Pause')
RES = REPO + '/Pause/Assets/Art/Backgrounds/Resources/Worlds/'
ART = REPO + '/Pause/Assets/Art/Worlds/'

TILE_UNITS = 7.3                       # GroundCannonTuning.TileGroundUnits: an 896 texel tile's width in ground units
MIN_SPACING = 2.0                      # GroundCannonTuning.MinSpacing (ground units)
MAX_SIZE = .37                         # GroundCannonTuning.MaxSize
SEED_AT = .35                          # GroundCannons.SeedAt
HALF_W = 3.72                          # CameraFit.GameplayHalfWidth
BASE = dict(Frost=27, Verdant=35, Ember=44, Tide=40, Storm=44, Desert=40)        # GroundCannonTuning.BasePx (tile px)
LOW_ZOOM = dict(Frost=.70, Verdant=.72, Ember=.70, Tide=.72, Storm=.68, Desert=.72)
# story class / land fallback (GroundCannonTuning.All, mask letters; Desert: Dune = W|O|B incl. its zone letters, C is painted feature)
ON = dict(Frost='OB', Verdant='O', Ember='OBC', Tide='BC', Storm='B', Desert='WOBTNM')
ALT = dict(Frost='OBC', Verdant='C', Ember='', Tide='', Storm='OBC', Desert='')
WATER = dict(Frost='W', Verdant='W', Ember='W', Tide='W', Storm='W', Desert='')   # (the Desert's W is soft sand: its water is painted, C)
COVER = dict(Verdant={'edge', 'ridge', 'river', 'terraces', 'aqueduct', 'tarn', 'crown', 'karst', 'mere', 'polders', 'paddies', 'hullhaven',
                      'southsuburb', 'highway', 'northsuburb', 'southbank', 'downtown'},
             Tide={'oldtown', 'delta', 'docklands', 'crescent', 'newquarter', 'terraces', 'towers', 'mole', 'barge',   # v3
                   'marta', 'kestrel', 'merrow', 'tern', 'bank', 'shoal', 'sound',                                   # v2 (The Greyling Field)
                   'rock'})                                                                                          # v1 / v4 (the Hollin Bank's gun stacks)

def overlay_boxes(J, TW):
    """the alive overlays' drawn boxes in tile texels ('box:ov <kind>', x0, y0, x1, y1)"""
    S = J.get('S') or 1080 * .98 / TW
    out = []
    for o in J.get('overlays', []):
        if 'px' not in o or 'w' not in o: continue
        x0 = o['x'] - o['px'] / S; y0 = o['y'] - o['py'] / S
        out.append(('box:ov ' + o.get('kind', ''), x0, y0, x0 + o['w'] / S, y0 + o['h'] / S))
    return out

def smootherstep(t): return t * t * t * (t * (6 * t - 15) + 10)

class Variant:
    def __init__(s, world, v):
        s.world, s.v = world, v
        s.dir = RES + '%s/Backdrop3/v%d/' % (world, v)
        im = Image.open(s.dir + 'mid.png'); s.TW, s.TH = im.size
        s.mask = [l for l in open(s.dir + 'mask.txt').read().split('\n') if l]
        s.rows, s.cols = len(s.mask), max(len(l) for l in s.mask)
        s.k = 896 / TILE_UNITS * s.TW / 896
        b = BASE[world]
        s.hx, s.hy = .75 * b * s.TW / 896, .6 * b * s.TW / 896     # the footprint's half-sizes in texels
        s.guns = s.load_guns()
        s.hard, s.cover, s.dealt_note = [], [], ''
        s.load_keepouts()

    def load_guns(s):
        p = s.dir + 'guns.json'
        if os.path.exists(p): return json.load(open(p)).get('guns', [])
        p = s.dir + 'overlays.json'
        if s.world == 'Ember' and os.path.exists(p): return json.load(open(p)).get('guns', []) or []
        return []

    def load_keepouts(s):
        """hard keep-outs: (kind, cx, cy, r) discs or ('box', x0, y0, x1, y1); cover: discs over the painted place"""
        w, d = s.world, s.dir
        S = 1080 * .98 / s.TW
        if w == 'Verdant':
            for k in json.load(open(d + 'keepout.json'))['keepouts']:
                (s.cover if k['kind'] in COVER['Verdant'] else s.hard).append((k['kind'], k['x'], k['y'], k['r']))
            for o in json.load(open(d + 'overlays.json'))['overlays']:
                x0 = o['x'] - o['px'] / S; y0 = o['y'] - o['py'] / S
                s.hard.append(('box:ov ' + o['kind'], x0, y0, x0 + o['w'] / S, y0 + o['h'] / S))
            s.dealt_note = 'free ground (outside the cover): wildfires and launch sites are dealt there'
        elif w == 'Tide':
            J = json.load(open(d + 'overlays.json'))
            for k in J['keepouts']:
                (s.cover if k['kind'] in COVER['Tide'] else s.hard).append((k['kind'], k['x'], k['y'], k['r']))
            S = 1080 * .98 / J['tileW']
            for o in J['overlays']:
                x0 = o['x'] - o['px'] / S; y0 = o['y'] - o['py'] / S
                s.hard.append(('box:ov ' + o['kind'], x0, y0, x0 + o['w'] / S, y0 + o['h'] / S))
            s.dealt_note = 'free ground (outside the cover): marine life, pipe runs and launch sites are dealt there'
        elif w == 'Frost':
            p = d + 'sites/layout.json'
            if os.path.exists(p):
                for st in json.load(open(p))['sites']:
                    s.hard.append(('box:site ' + st['name'], st['x0'], st['y0'], st['x0'] + st['w'], st['y0'] + st['h']))
            p = d + 'overlays.json'      # the alive overlays (seals at their holes, a beacon, a herd, a truck): no gun on them or their keep-outs
            if os.path.exists(p):
                J = json.load(open(p))
                for k in J.get('keepouts', []): s.hard.append(('alive ' + k.get('kind', ''), k['x'], k['y'], float(k['r'])))
                s.hard += overlay_boxes(J, s.TW)
            s.dealt_note = 'fast-ice plots (mask O): landmarks and the decal sites are dealt there'
        elif w == 'Desert':
            p = d + 'alive.json'
            if os.path.exists(p):
                A = json.load(open(p))
                PX = dict(oasis=150, station=180, camp=104, zeppelin=250, spaceport=210, market=210, skiffs=120, solar=120, ruins=124, dig=180,
                          observatory=190, wind=120, rig=112, crawler=110, caravan=110, balloon=190, wreck=140)
                for p_ in A.get('props', []):     # PropKeep: .42 x the drawn px (x .8 on v2) + KeepMarginPx, screen px -> texels (generous)
                    r = (.42 * PX.get(p_['kind'], 150) * .8 + 12) / S * 1.15
                    s.hard.append(('prop ' + p_['kind'], p_['x'], p_['y'], r))
                for p_ in A.get('sites', []): s.hard.append(('site ' + p_['kind'], p_['x'], p_['y'], 80.0))
                for p_ in A.get('spots', []): s.hard.append(('spot ' + p_['loop'], p_['x'], p_['y'], float(p_.get('r', 50))))
            s.dealt_note = 'the soft sand (mask W): worms, dust devils and gusts wander it'
        elif w == 'Storm':
            # the painted works (each site's whole window, overlays.json `boxes`: the frame boxes and their keep-outs inside it) and the
            # story's life (alive.json: the plume spots, the lightning nests, the creature circles, the vortex and the cell, the launch strips)
            for b in json.load(open(d + 'overlays.json')).get('boxes', []):
                for sh in (-s.TH, 0, s.TH):      # (a window across either wrap: every end)
                    for sw in (-s.TW, 0, s.TW):
                        s.hard.append(('box:site ' + b['site'], b['x0'] + sw, b['y0'] + sh, b['x0'] + b['w'] + sw, b['y0'] + b['h'] + sh))
            p = d + 'alive.json'
            if os.path.exists(p):
                A = json.load(open(p))
                for p_ in A.get('spots', []):
                    if p_.get('r', 0) > 0: s.hard.append(('spot ' + p_['kind'], p_['kx'], p_['ky'], float(p_['r'])))
                for p_ in A.get('nests', []): s.hard.append(('nest', p_['x'], p_['y'], float(p_['r'])))
                for p_ in A.get('circles', []): s.hard.append(('circle ' + p_['kind'], p_['x'], p_['y'], p_['r'] + p_['w'] * .5))
                for p_ in A.get('props', []): s.hard.append(('prop ' + p_['kind'], p_['x'], p_['y'], 150.0 if p_['kind'] == 'vortex' else 45.0))
                for p_ in A.get('sites', []): s.hard.append(('site ' + p_['kind'], p_['x'], p_['y'], 62.0))
            s.dealt_note = 'the landmarks (gantry, turbine raft, relay dish) are dealt inside the works zones'
        elif w == 'Ember':
            J = json.load(open(d + 'overlays.json'))
            for k in J.get('keepouts', []): s.cover.append((k.get('kind', ''), k['x'], k['y'], k['r']))
            s.hard += overlay_boxes(J, s.TW)       # (2026-12-01 placement sense: no gun disc over an alive overlay's drawing)

    # ---- geometry ----
    def cell(s, tx, ty):
        c = min(max(int((tx % s.TW) / s.TW * s.cols), 0), s.cols - 1)
        r = min(max(int((ty % s.TH) / s.TH * s.rows), 0), s.rows - 1)
        l = s.mask[r]
        return l[c] if c < len(l) else 'C'

    def match(s, tx, ty, letters):
        n = hit = 0
        for j in range(-2, 3):
            for i in range(-2, 3):
                fx, fy = i * .5, j * .5
                if fx * fx + fy * fy > 1.05: continue
                n += 1
                if s.cell(tx + fx * s.hx, ty - fy * s.hy) in letters: hit += 1
        return hit / n

    def wrap(s, a, b, P):
        d = abs(a - b) % P
        return min(d, P - d)

    def on_gun(s, tx, ty):
        for g in s.guns:
            dx = s.wrap(tx, g['x'], s.TW); dy = s.wrap(ty, g['y'], s.TH)
            if (dx + s.hx) ** 2 + (dy + s.hy) ** 2 <= g['r'] ** 2: return g
        return None

    def ground_ok(s, tx, ty):
        """the story class with need 1, else the land fallback with need 1 (GroundCannons' gun-ground tiers)"""
        if s.match(tx, ty, ON[s.world]) >= .999: return 'story'
        if ALT[s.world] and s.match(tx, ty, ALT[s.world]) >= .999: return 'alt'
        return None

    def hard_hit(s, tx, ty, hx, hy):
        for h in s.hard:
            if h[0].startswith('box:'):
                _, x0, y0, x1, y1 = h
                if tx + hx > x0 and tx - hx < x1 and ty + hy > y0 and ty - hy < y1: return h[0]
            else:
                _, cx, cy, r = h
                dx = max(0, s.wrap(tx, cx, s.TW) - hx); dy = max(0, s.wrap(ty, cy, s.TH) - hy)
                if dx * dx + dy * dy < r * r: return h[0]
        return None

    def in_cover(s, tx, ty):
        for _, cx, cy, r in s.cover:
            if s.wrap(tx, cx, s.TW) ** 2 + s.wrap(ty, cy, s.TH) ** 2 < r * r: return True
        return False

    def spots(s, step=None):
        """every candidate cannon centre (texels) the gun search can accept, on a grid GunScanStep (.06 u) apart"""
        step = step or .06 * s.k
        out = []
        for g in s.guns:
            r = g['r']
            n = int(r / step) + 1
            for j in range(-n, n + 1):
                for i in range(-n, n + 1):
                    tx, ty = (g['x'] + i * step) % s.TW, (g['y'] + j * step) % s.TH
                    if s.on_gun(tx, ty) is None: continue
                    if not s.ground_ok(tx, ty): continue
                    if s.hard_hit(tx, ty, s.hx, s.hy): continue
                    out.append((tx, ty))
        return out

# ---- check ----
def check(V):
    print('== %s v%d: %d gun discs (%s), footprint %.1f x %.1f texels' % (V.world, V.v, len(V.guns), 'guns.json' if os.path.exists(V.dir + 'guns.json') else 'overlays.json', 2 * V.hx, 2 * V.hy))
    bad = 0
    step = .06 * V.k
    for g in V.guns:
        cx, cy, r = g['x'], g['y'], g['r']
        hard = V.hard_hit(cx, cy, r, r) if False else None
        # the disc against every hard keep-out (disc vs disc / box)
        for h in V.hard:
            if h[0].startswith('box:'):
                _, x0, y0, x1, y1 = h
                nx = min(max(cx, x0), x1); ny = min(max(cy, y0), y1)
                if (nx - cx) ** 2 + (ny - cy) ** 2 < r * r: hard = h[0]
            else:
                _, hx, hy, hr = h
                if V.wrap(cx, hx, V.TW) ** 2 + V.wrap(cy, hy, V.TH) ** 2 < (r + hr) ** 2: hard = h[0]
        # its cells: water inside the disc, the usable centres
        water = tot = 0
        n = int(r / 7) + 1
        for j in range(-n, n + 1):
            for i in range(-n, n + 1):
                if (i * 7) ** 2 + (j * 7) ** 2 > r * r: continue
                tot += 1
                if WATER[V.world] and V.cell(cx + i * 7, cy + j * 7) in WATER[V.world]: water += 1
        use = 0; kinds = set()
        m = int(r / step) + 1
        for j in range(-m, m + 1):
            for i in range(-m, m + 1):
                tx, ty = cx + i * step, cy + j * step
                dx, dy = abs(tx - cx), abs(ty - cy)
                if (dx + V.hx) ** 2 + (dy + V.hy) ** 2 > r * r: continue
                k = V.ground_ok(tx, ty)
                if k: use += 1; kinds.add(k)
        dealt = not V.in_cover(cx, cy) and V.world in ('Verdant', 'Tide')
        if V.world == 'Frost' and V.cell(cx, cy) == 'O': dealt = True
        flag = []
        if hard: flag.append('HARD KEEP-OUT ' + hard); bad += 1
        if use == 0: flag.append('NO USABLE SPOT'); bad += 1
        if water > tot * .25: flag.append('water %d%%' % (100 * water // max(1, tot)))
        if dealt: flag.append('dealt ground')
        print('  #%-2d %-12s (%4d,%4d) r%3d  usable %3d %-9s %s' % (g.get('i', -1), g.get('kind', ''), cx, cy, r, use, '/'.join(sorted(kinds)), '; '.join(flag)))
    print('  %d problem(s)' % bad)
    return bad

# ---- replay ----
LOW_SPEED_UPS = 30 * (.2 + .2) * .024 * .49     # the ground's travel down low (u/s): ScrollVelocity(LowSpeed .20) x the mid's rate (.024 x GroundZoom)
PASS_SECONDS = 2.4 * (1 - SEED_AT) + 40.0       # from the seed to the wind-down: the rest of the dive + ThreatSeconds
LOW_BOSS = {'Tide', 'Desert'}                   # ... a low boss world stays low and keeps placing through its denied climb (.8 + .4 s) and 15 s warning
LOW_BOSS_EXTRA = .8 + .4 + 15.0
DIVE_LEFT = 2.4 * (1 - SEED_AT)                 # hostile from here (the ship levels out)

def replay(V, screens=((1080, 1920), (1080, 2400)), orders=3, step_tx=8, dt=.2, verbose=False):
    """The whole pass, replayed (GroundCannons.Place): the three seeds at the dive's SeedAt, then one more above the view each time the
    newest has ridden below .7 x top (RetryTravel .3 u after a miss), cannons released below the view, the ground travelling at the low
    pass's speed (the slowest it flies: a conservative count). Per pass: cannons PLACED, cannons SEEN in view while hostile, seeds in view."""
    sp = V.spots()
    if not sp: print('== %s v%d: no gun spots at all' % (V.world, V.v)); return 0, 0, 0
    arr = np.array(sp)
    low = min(1.5, LOW_ZOOM[V.world] / .49)
    gs = low ** smootherstep(SEED_AT)
    H = V.TH / V.k
    size = BASE[V.world] * TILE_UNITS / 896
    xs = (arr[:, 0] / V.TW - .5) * (V.TW / V.k)
    worst = [99, 99, 99]; worst_at = None
    gap_worst, gap_at, gaps, late = 0.0, None, [], set()
    seen_all, placed_all = [], []          # the per-pass counts, for the means (a before / after comparison's finer grain)          # the OPENING: seconds from the pass's start until a cannon is first in view
    for (w, h) in screens:
        half_h = max(5.0, HALF_W / (w / h))
        half_w0 = (HALF_W if w < h else 5.0 * w / h)
        top0, top_low = half_h / gs, half_h / low
        xr0 = max(.2, min(half_w0 / gs - size, 2.3)); xr1 = max(.2, min(half_w0 / low - size, 2.3))
        for c in np.arange(0, V.TH, step_tx):
            g0 = ((c - arr[:, 1]) % V.TH) / V.k            # each spot's ground row above the start's view centre (units), and + H
            G = np.concatenate([g0, g0 + H]); X = np.concatenate([xs, xs])
            for o in range(orders):
                rng = np.random.default_rng(o * 7919 + int(c) + w)
                live = []; placed = 0; seen = set(); seeds_view = 0

                def put(lo, hi, xr):
                    idx = np.nonzero((np.abs(X) <= xr + 1e-6) & (G >= lo) & (G <= hi))[0]
                    if len(idx) == 0: return None
                    ok = np.ones(len(idx), bool)
                    for (cx_, cg_) in live: ok &= (X[idx] - cx_) ** 2 + (G[idx] - cg_) ** 2 >= MIN_SPACING ** 2
                    idx = idx[ok]
                    if len(idx) == 0: return None
                    p = idx[rng.integers(len(idx))]
                    live.append((X[p], G[p])); return len(live) - 1

                for b, (lo, hi) in enumerate([(top0 * .12, top0 * .42), (top0 * .5, top0 * .82), (top0 + MAX_SIZE * .7, top0 + MAX_SIZE * .7 + 1.6)]):
                    if put(lo, hi, xr0) is not None:
                        placed += 1
                        if b < 2: seeds_view += 1
                retry = 0.0 if len(live) == 3 else .3
                ids = list(range(len(live)))
                t = 0.0; first = None
                while t < PASS_SECONDS + (LOW_BOSS_EXTRA if V.world in LOW_BOSS else 0):
                    T = LOW_SPEED_UPS * t
                    top = top0 + (top_low - top0) * min(1, t / DIVE_LEFT)
                    keep = [(i, cn) for i, cn in zip(ids, live) if cn[1] - T >= -top - MAX_SIZE]
                    ids = [i for i, _ in keep]; live[:] = [cn for _, cn in keep]
                    if first is None and any(abs(cn[1] - T) < top and abs(cn[0]) < half_w0 / low for cn in live): first = t
                    if t >= DIVE_LEFT:
                        for i, cn in zip(ids, live):
                            if abs(cn[1] - T) < top and abs(cn[0]) < half_w0 / low: seen.add(i)
                    newest = max([cn[1] for cn in live], default=-1e9)
                    if newest <= T + top * .7 and T >= retry and len(live) < 6:
                        if put(T + top + MAX_SIZE * .7, T + top + MAX_SIZE * .7 + 1.6, xr1) is not None:
                            placed += 1; ids.append(1000 + placed)
                        else: retry = T + .3
                    t += dt
                r = (placed, len(seen), seeds_view)
                seen_all.append(len(seen)); placed_all.append(placed)
                g = PASS_SECONDS if first is None else first; gaps.append(g)
                if g > 2: late.add(int(c))
                if g > gap_worst: gap_worst, gap_at = g, (w, h, int(c))
                if r < tuple(worst): worst_at = (w, h, int(c))
                worst = [min(a_, b_) for a_, b_ in zip(worst, r)]
    print('== %s v%d: %d gun spots; per pass: placed >= %d, seen in view while hostile >= %d, seeds in view >= %d; worst at %s' % (V.world, V.v, len(sp), worst[0], worst[1], worst[2], worst_at))
    print('   mean per pass: placed %.2f, seen %.2f' % (np.mean(placed_all), np.mean(seen_all)))
    print('   opening with no cannon in view: worst %.1f s at %s; passes over 2 s: %d of %d%s' % (gap_worst, gap_at, sum(g > 2 for g in gaps), len(gaps), (' (view centre rows ' + ', '.join(str(c) for c in sorted(late)) + ')') if late else ''))
    return tuple(worst)

# ---- map ----
def draw_map(world, out, variants):
    panels = []
    try: font = ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf', 22); small = ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf', 16)
    except Exception: font = small = ImageFont.load_default()
    for v in variants:
        V = Variant(world, v)
        sc = .5
        im = Image.open(V.dir + 'mid.png').convert('RGB')
        im = im.resize((int(V.TW * sc), int(V.TH * sc)), Image.LANCZOS)
        ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        for _, cx, cy, r in V.cover:
            d.ellipse([(cx - r) * sc, (cy - r) * sc, (cx + r) * sc, (cy + r) * sc], outline=(255, 255, 255, 60))
        for h in V.hard:
            if h[0].startswith('box:'):
                _, x0, y0, x1, y1 = h; d.rectangle([x0 * sc, y0 * sc, x1 * sc, y1 * sc], outline=(255, 60, 200, 230), width=2)
            else:
                _, cx, cy, r = h; d.ellipse([(cx - r) * sc, (cy - r) * sc, (cx + r) * sc, (cy + r) * sc], outline=(255, 60, 200, 230), width=2)
        for (tx, ty) in V.spots(step=.12 * V.k):
            d.point((tx * sc, ty * sc), fill=(255, 255, 0, 255))
        for g in V.guns:
            cx, cy, r = g['x'], g['y'], g['r']
            d.ellipse([(cx - r) * sc, (cy - r) * sc, (cx + r) * sc, (cy + r) * sc], fill=(255, 40, 20, 70), outline=(255, 40, 20, 255), width=3)
            d.text(((cx + r) * sc + 3, (cy - 9) * sc), '%d %s' % (g.get('i', 0), g.get('kind', '')), fill=(255, 255, 255, 255), font=small, stroke_width=2, stroke_fill=(0, 0, 0, 255))
        im = Image.alpha_composite(im.convert('RGBA'), ov)
        head = Image.new('RGBA', (im.width, 40), (20, 20, 20, 255))
        ImageDraw.Draw(head).text((8, 8), '%s v%d: %d gun discs' % (world, v, len(V.guns)), fill=(255, 255, 255, 255), font=font)
        p = Image.new('RGBA', (im.width, im.height + 40)); p.paste(head, (0, 0)); p.paste(im, (0, 40))
        panels.append(p)
    W = sum(p.width for p in panels) + 12 * (len(panels) - 1); H = max(p.height for p in panels)
    sheet = Image.new('RGBA', (W, H + 50), (30, 30, 30, 255)); x = 0
    for p in panels: sheet.paste(p, (x, 0)); x += p.width + 12
    ImageDraw.Draw(sheet).text((8, H + 12), 'red: gun discs (story ground for the low pass cannons)   yellow: accepted cannon centres   magenta: hard keep-outs   faint: cover keep-outs',
                               fill=(230, 230, 230, 255), font=small)
    sheet.convert('RGB').save(out)
    print('wrote', out)

def write(world, v, src):
    ns = {}; exec(open(src).read(), ns)
    G = ns['GUNS']
    d = RES + '%s/Backdrop3/v%d/' % (world, v)
    TW, TH = Image.open(d + 'mid.png').size
    data = dict(tileW=float(TW), tileH=float(TH), guns=[dict(i=i, kind=k, x=float(x), y=float(y), r=float(r)) for i, (k, x, y, r) in enumerate(G)])
    open(d + 'guns.json', 'w').write(json.dumps(data, separators=(',', ':')) + '\n')
    if not os.path.exists(d + 'guns.json.meta'):
        open(d + 'guns.json.meta', 'w').write('fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' % uuid.uuid4().hex)
    print('wrote', d + 'guns.json', len(G), 'discs')

if __name__ == '__main__':
    a = sys.argv[1:]
    if a[0] == 'check':
        sys.exit(1 if sum(check(Variant(a[1], int(v))) for v in a[2:]) else 0)
    if a[0] == 'replay':
        rs = [replay(Variant(a[1], int(v))) for v in a[2:]]
        sys.exit(0 if all(r[0] >= 2 and r[1] >= 1 for r in rs) else 1)
    if a[0] == 'map': draw_map(a[1], a[2], [int(v) for v in a[3:]])
    if a[0] == 'write': write(a[1], int(a[2]), a[3])
