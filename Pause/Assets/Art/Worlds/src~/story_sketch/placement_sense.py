"""PLACEMENT SENSE (2026-12-01; the user: "cannons need to be placed sensibly", every prop and every cannon with a story reason, not just
legal ground): an audit of every story loop's GUN DISCS (guns.json / Ember overlays.json `guns`), its STORY PROPS (the placed things the
story names: Desert / Storm alive.json props + sites, Frost's designed sites), its ALIVE OVERLAYS and its DEALT-PROP PLOTS.
    REPO=<ws> python3 placement_sense.py audit <World> [v ...]           the flags per layout (OK / open-field / line / clump / water / road)
    REPO=<ws> python3 placement_sense.py sheet <World> <out.png> [v ...] one overlay sheet, the variants side by side
THE RULES (BackdropStoryLoopTest.PlacementSense holds the same ones in C#):
  * LINE: no three of a layout's cannon discs + story props within one view (longest side <= SPAN texels) less than HEIGHT texels off a straight
    line (DesertSpread's rule, measured across the loop's wrap);
  * CLUMP: no disc with CLUMP_N or more other disc centres within CLUMP_R texels (one emplacement is one disc, not a cluster);
  * OPEN FIELD: no disc centre deep inside the world's open class -- more than OPEN_D texels from the nearest cell of any other class (a
    feature to stand by: a wall, a bank, a ridge, a wreck, a shore);
  * WATER: no disc centre on a water cell (the Desert has none: its W is soft sand);
  * dealt-prop plots: no OPEN-INTERIOR plot (the same OPEN_D test) is dealt a standing (human) prop."""
import sys, os, json, math, numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gun_ground as GG

SPAN, HEIGHT = 700.0, 40.0
CLUMP_R, CLUMP_N = 200.0, 2
OPEN_D = 84.0          # 6 mask cells: a cannon centre this far into the open class stands in the open with nothing beside it
CELL = 14.0
# the world's OPEN class (mask letters) -- the flats a gun must not stand in the middle of -- and its water
# (Tide's guns stand on painted rock and steel, Storm's ride their own lift platforms in the cloud sea: neither has an open-field rule;
# Storm's dark lanes are its water for a gun, never for a launch site -- everything there floats)
OPEN = dict(Frost='O', Verdant='O', Ember='O', Tide='', Storm='', Desert='WOTNM')
WATER = dict(Frost='W', Verdant='W', Ember='W', Tide='W', Storm='W', Desert='')
PROP_WATER = dict(Frost='W', Verdant='W', Ember='W', Tide='', Storm='', Desert='')
# Tide v1 / v4: the discs are the painted sea-fort gun stacks (a line along the shelf edge, in the art): LINE / CLUMP are the painting's
PAINTED_STACKS = {('Tide', 1), ('Tide', 4)}
WEATHER = {'vortex', 'cell'}      # Storm's alive.json props that are weather, not built things

def mask_arr(V):
    a = np.array([list(l.ljust(V.cols, 'C')) for l in V.mask])
    return a

def open_dist(V, letters):
    """per cell: texels from the cell centre to the nearest cell NOT in `letters` (wrapping: the mask is tiled 3 x 3 first)"""
    a = mask_arr(V)
    if not letters: return np.zeros(a.shape)
    inside = np.isin(a, list(letters))
    big = np.tile(inside, (3, 3))
    d = edt(big)[a.shape[0]:2 * a.shape[0], a.shape[1]:2 * a.shape[1]]
    return d * (V.TW / V.cols)

def story_props(V):
    """(label, x, y) of the placed things the story names"""
    w, d, out = V.world, V.dir, []
    if w in ('Desert', 'Storm') and os.path.exists(d + 'alive.json'):
        A = json.load(open(d + 'alive.json'))
        for p in A.get('props', []):
            if p['kind'] not in WEATHER: out.append(('prop ' + p['kind'], p['x'], p['y']))
        for p in A.get('sites', []): out.append(('site ' + p['kind'], p['x'], p['y']))
    if w == 'Frost' and os.path.exists(d + 'sites/layout.json'):
        for st in json.load(open(d + 'sites/layout.json'))['sites']:
            out.append(('place ' + st['name'], st['x0'] + st['w'] / 2, st['y0'] + st['h'] / 2))
    return out

def overlays(V):
    """(kind, x0, y0, x1, y1) of the alive overlays in tile texels"""
    p = V.dir + 'overlays.json'
    if not os.path.exists(p): return []
    J = json.load(open(p))
    S = J.get('S') or 1080 * .98 / V.TW
    out = []
    for o in J.get('overlays', []):
        if 'px' not in o: continue
        x0 = o['x'] - o['px'] / S; y0 = o['y'] - o['py'] / S
        out.append((o.get('kind', ''), x0, y0, x0 + o['w'] / S, y0 + o['h'] / S))
    return out

def wrapd(a, b, P):
    d = abs(a - b) % P
    return min(d, P - d)

def spread_worst(pts, TH, span=SPAN):
    """DesertSpread: the flattest triangle (height off its longest side) of any three within `span`, across the wrap"""
    best, tri = 1e9, None
    n = len(pts)
    for i in range(n):
        for j in range(i + 1, n):
            for k in range(j + 1, n):
                for sj in (-1, 0, 1):
                    for sk in (-1, 0, 1):
                        a = np.array(pts[i][1:3], float); b = np.array(pts[j][1:3], float) + (0, sj * TH); c = np.array(pts[k][1:3], float) + (0, sk * TH)
                        l = max(np.linalg.norm(a - b), np.linalg.norm(b - c), np.linalg.norm(a - c))
                        if l > span or l <= 0: continue
                        h = abs((b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])) / l
                        if h < best: best, tri = h, (i, j, k)
    return best, tri

def lines(pts, TH, span=SPAN, height=HEIGHT):
    """every index in a too-flat triangle"""
    bad = set(); n = len(pts)
    for i in range(n):
        for j in range(i + 1, n):
            for k in range(j + 1, n):
                for sj in (-1, 0, 1):
                    for sk in (-1, 0, 1):
                        a = np.array(pts[i][1:3], float); b = np.array(pts[j][1:3], float) + (0, sj * TH); c = np.array(pts[k][1:3], float) + (0, sk * TH)
                        l = max(np.linalg.norm(a - b), np.linalg.norm(b - c), np.linalg.norm(a - c))
                        if l > span or l <= 0: continue
                        h = abs((b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])) / l
                        if h < height: bad |= {i, j, k}
    return bad

def audit(V, quiet=False):
    """{index: [flags]} over the gun discs (g<i>) and story props (p<i>)"""
    od = open_dist(V, OPEN[V.world])
    a = mask_arr(V)
    pts = [('g%d' % g.get('i', n), g['x'], g['y']) for n, g in enumerate(V.guns)] + [('p:' + l, x, y) for l, x, y in story_props(V)]
    flags = {p[0]: [] for p in pts}
    painted = (V.world, V.v) in PAINTED_STACKS
    if not painted:
        # an elite LAUNCH site (alive.json sites: a pad, a silo, a hangar door in a cliff) is a painted structure the elites take off
        # from, not a standing prop: it keeps the line rule with the props (DesertSpread) but not with the gun discs
        A = [q for q in pts if not q[0].startswith('p:site ')]; B = [q for q in pts if q[0].startswith('p:')]
        bad = {A[i][0] for i in lines(A, V.TH)} | {B[i][0] for i in lines(B, V.TH)}
        for q in pts:
            if q[0] in bad: flags[q[0]].append('line')
    for i, (n, x, y) in enumerate(pts):
        near = sum(1 for j, (_, x2, y2) in enumerate(pts) if j != i and n[0] == 'g' and pts[j][0][0] == 'g' and
                   math.hypot(wrapd(x, x2, V.TW), wrapd(y, y2, V.TH)) < CLUMP_R)
        if near >= CLUMP_N and not painted: flags[n].append('clump')
        r = min(int((y % V.TH) / V.TH * V.rows), V.rows - 1); c = min(int((x % V.TW) / V.TW * V.cols), V.cols - 1)
        # an elite landing site is a pad or a silo: the open flat IS its story (it lands there), so only lines and water hold for it
        if od[r, c] > OPEN_D and not n.startswith('p:site '): flags[n].append('open-field')
        wl = WATER[V.world] if n[0] == 'g' else PROP_WATER[V.world]
        if wl and a[r, c] in wl: flags[n].append('water')
    if not quiet:
        bad = {k: v for k, v in flags.items() if v}
        print('== %s v%d: %d discs, %d story props; flagged %d: %s' % (V.world, V.v, len(V.guns), len(pts) - len(V.guns), len(bad),
              ', '.join('%s[%s]' % (k, '/'.join(v)) for k, v in bad.items()) or 'OK'))
        h, tri = spread_worst(pts, V.TH)
        print('   flattest triangle: %s' % ('%.0f texels (%s)' % (h, ' / '.join(pts[t][0] for t in tri)) if tri else 'none within %d' % SPAN))
    return flags

PLOT = dict(Frost='O', Verdant='O', Ember='O', Tide='W', Storm='', Desert='OTNM')

def sheet(world, out, variants, before=None):
    try: font = ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf', 20); small = ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf', 13)
    except Exception: font = small = ImageFont.load_default()
    panels = []
    for v in variants:
        V = GG.Variant(world, v)
        sc = .4
        im = Image.open(V.dir + 'mid.png').convert('RGB').resize((int(V.TW * sc), int(V.TH * sc)), Image.LANCZOS)
        ov = Image.new('RGBA', im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        a = mask_arr(V)
        cw = V.TW / V.cols
        for r in range(0, V.rows, 2):                   # dealt-prop plots: faint dots
            for c in range(0, V.cols, 2):
                if PLOT[world] and a[r, c] in PLOT[world]:
                    d.point(((c + .5) * cw * sc, (r + .5) * cw * sc), fill=(120, 255, 255, 150))
        for k, x0, y0, x1, y1 in overlays(V):          # alive overlays: cyan boxes
            d.rectangle([x0 * sc, y0 * sc, x1 * sc, y1 * sc], outline=(60, 220, 255, 200), width=1)
        flags = audit(V, quiet=True)
        if before and v in before:                       # the old discs: grey rings
            for g in before[v]:
                d.ellipse([(g['x'] - g['r']) * sc, (g['y'] - g['r']) * sc, (g['x'] + g['r']) * sc, (g['y'] + g['r']) * sc], outline=(160, 160, 160, 200), width=1)
        for l, x, y in story_props(V):                   # story props: yellow labelled boxes
            fl = flags.get('p:' + l, [])
            col = (255, 220, 40, 255) if not fl else (255, 120, 255, 255)
            d.rectangle([(x - 22) * sc, (y - 22) * sc, (x + 22) * sc, (y + 22) * sc], outline=col, width=2)
            d.text(((x + 24) * sc, (y - 8) * sc), l.split(' ', 1)[1][:14] + (' !' + '/'.join(fl) if fl else ''), fill=col, font=small, stroke_width=2, stroke_fill=(0, 0, 0, 255))
        for n, g in enumerate(V.guns):                   # cannon discs: red rings (magenta label when flagged)
            cx, cy, r = g['x'], g['y'], g['r']
            fl = flags.get('g%d' % g.get('i', n), [])
            d.ellipse([(cx - r) * sc, (cy - r) * sc, (cx + r) * sc, (cy + r) * sc], outline=(255, 40, 20, 255), width=2)
            if fl: d.text(((cx + r) * sc + 2, (cy - 7) * sc), '%d %s' % (g.get('i', n), '/'.join(fl)), fill=(255, 120, 255, 255), font=small, stroke_width=2, stroke_fill=(0, 0, 0, 255))
        im = Image.alpha_composite(im.convert('RGBA'), ov)
        nflag = sum(1 for k, v_ in flags.items() if v_)
        head = Image.new('RGBA', (im.width, 30), (20, 20, 20, 255))
        ImageDraw.Draw(head).text((6, 4), '%s v%d: %d discs, %d flagged' % (world, v, len(V.guns), nflag), fill=(255, 255, 255, 255), font=font)
        p = Image.new('RGBA', (im.width, im.height + 30)); p.paste(head, (0, 0)); p.paste(im, (0, 30))
        panels.append(p)
    W = sum(p.width for p in panels) + 8 * (len(panels) - 1); H = max(p.height for p in panels)
    sh = Image.new('RGBA', (W, H + 26), (30, 30, 30, 255)); x = 0
    for p in panels: sh.paste(p, (x, 0)); x += p.width + 8
    ImageDraw.Draw(sh).text((6, H + 6), 'red: cannon discs  grey: old discs  yellow: story props  cyan boxes: alive overlays  dots: dealt plots  magenta: flagged',
                            fill=(230, 230, 230, 255), font=small)
    sh.convert('RGB').save(out, quality=85)
    print('wrote', out)


# ---- the PLACER: each disc moved (within MOVE texels of its story place) to the best feature-side spot that keeps every rule ----
from scipy.ndimage import gaussian_filter, sobel, convolve
from scipy.spatial import cKDTree
MOVE = 200.0
STEP = 6.0

def feature_map(V):
    """structure in the painted ground: the gradient of the blurred tile (pixel texture blurred away), blurred -- bright at a ridge, a
    wall, a shore, a bank, a dune crest; dark on a flat. Normalised to its 99th percentile."""
    a = np.asarray(Image.open(V.dir + 'mid.png').convert('L')).astype(float)
    b = gaussian_filter(a, 2.5, mode='wrap')
    g = np.hypot(sobel(b, 0, mode='wrap'), sobel(b, 1, mode='wrap'))
    f = gaussian_filter(g, 4, mode='wrap')
    return f / max(1e-6, np.percentile(f, 99))

def pconv(F, k):
    """periodic (wrapping) convolution by FFT, the kernel centred"""
    K = np.zeros(F.shape); n = k.shape[0] // 2
    K[:k.shape[0], :k.shape[1]] = k
    K = np.roll(K, (-n, -n), (0, 1))
    return np.real(np.fft.ifft2(np.fft.fft2(F) * np.fft.fft2(K)))

def ring_kernel(r0, r1):
    n = int(r1) + 1
    yy, xx = np.mgrid[-n:n + 1, -n:n + 1]
    d = np.hypot(xx, yy)
    k = ((d >= r0) & (d <= r1)).astype(float)
    return k / k.sum()

def ellipse_kernel(hx, hy):
    n = int(max(hx, hy)) + 1
    yy, xx = np.mgrid[-n:n + 1, -n:n + 1]
    k = ((xx / hx) ** 2 + (yy / hy) ** 2 <= 1).astype(float)
    return k / k.sum()

def letters_at(V, a, tx, ty):
    c = np.clip(((tx % V.TW) / V.TW * V.cols).astype(int), 0, V.cols - 1)
    r = np.clip(((ty % V.TH) / V.TH * V.rows).astype(int), 0, V.rows - 1)
    return a[r, c]

def match_grid(V, a, X, Y, letters):
    """GroundPlanner.Match over a grid (gun_ground.Variant.match, vectorised): the share of the 21 footprint samples on `letters`"""
    n = 0; hit = np.zeros(X.shape)
    L = list(letters)
    for j in range(-2, 3):
        for i in range(-2, 3):
            fx, fy = i * .5, j * .5
            if fx * fx + fy * fy > 1.05: continue
            n += 1
            hit += np.isin(letters_at(V, a, X + fx * V.hx, Y - fy * V.hy), L)
    return hit / n

def legal_grid(V, X, Y):
    """a cannon's footprint is legal at each grid point: its gun-ground class (need 1, else the land fallback) and no hard keep-out"""
    a = mask_arr(V)
    ok = match_grid(V, a, X, Y, GG.ON[V.world]) >= .999
    if GG.ALT[V.world]: ok |= match_grid(V, a, X, Y, GG.ALT[V.world]) >= .999
    hx, hy = V.hx, V.hy
    for h in V.hard:
        if h[0].startswith('box:'):
            _, x0, y0, x1, y1 = h
            ok &= ~((X + hx > x0) & (X - hx < x1) & (Y + hy > y0) & (Y - hy < y1))
        else:
            _, cx, cy, r = h
            dx = np.abs(X - cx) % V.TW; dx = np.maximum(0, np.minimum(dx, V.TW - dx) - hx)
            dy = np.abs(Y - cy) % V.TH; dy = np.maximum(0, np.minimum(dy, V.TH - dy) - hy)
            ok &= dx * dx + dy * dy >= r * r
    return ok

class Field:
    """everything the placer needs about one layout, precomputed on a STEP grid"""
    def __init__(s, V):
        s.V = V
        F = feature_map(V)
        sub = int(STEP)
        s.on = pconv(F, ellipse_kernel(V.hx, V.hy))[::sub, ::sub]
        s.beside = pconv(F, ring_kernel(V.hy + 8, V.hy + 64))[::sub, ::sub]
        ys, xs = np.mgrid[0:V.TH:sub, 0:V.TW:sub]
        s.xs, s.ys = xs.astype(float), ys.astype(float)
        od = open_dist(V, OPEN[V.world]); a = mask_arr(V)
        r = np.minimum((s.ys / V.TH * V.rows).astype(int), V.rows - 1); c = np.minimum((s.xs / V.TW * V.cols).astype(int), V.cols - 1)
        s.open = od[r, c] > OPEN_D
        s.water = np.isin(a[r, c], list(WATER[V.world])) if WATER[V.world] else np.zeros(r.shape, bool)
        # a cannon's footprint is legal here (the gun search's own test, vectorised over the grid)
        ok = ~(s.water | s.open)
        ok &= legal_grid(V, s.xs, s.ys)
        s.ok = ok
        pts = np.c_[s.xs[ok], s.ys[ok]]
        s.okpts = pts
        # wrap copies for the usable-spot count
        big = np.concatenate([pts + (dx, dy) for dx in (-V.TW, 0, V.TW) for dy in (-V.TH, 0, V.TH)])
        s.tree = cKDTree(big)
        s.score = s.beside - .8 * s.on

    def hard_room(s, x, y):
        """the largest disc radius at (x, y) that touches no hard keep-out"""
        V = s.V; best = 1e9
        for h in V.hard:
            if h[0].startswith('box:'):
                _, x0, y0, x1, y1 = h
                for sx in (-V.TW, 0, V.TW):
                    for sy in (-V.TH, 0, V.TH):
                        nx = min(max(x, x0 + sx), x1 + sx); ny = min(max(y, y0 + sy), y1 + sy)
                        best = min(best, math.hypot(nx - x, ny - y))
            else:
                _, cx, cy, r = h
                best = min(best, math.hypot(wrapd(x, cx, V.TW), wrapd(y, cy, V.TH)) - r)
        return best

    def usable(s, x, y, r):
        """legal cannon centres whose footprint fits wholly in the disc (an under-count: the grid is STEP, the gun scan finer)"""
        rr = r - math.hypot(s.V.hx, s.V.hy) * .75
        if rr <= 0: return 0
        return len(s.tree.query_ball_point((x, y), rr))

def flat_with(pts, new, TH, span=SPAN, height=HEIGHT, count=False):
    """is `new` (x, y) in a too-flat triangle with any two of pts? (vectorised; pts wrapped a tile up and down)"""
    if len(pts) < 2: return 0 if count else False
    P0 = np.array(pts, float)
    a = np.array(new, float)
    M = np.concatenate([P0 + (0, k * TH) for k in (-1, 0, 1)])
    idx = np.tile(np.arange(len(P0)), 3)
    d = np.hypot(*(M - a).T)
    near = d <= span
    M, idx, d = M[near], idx[near], d[near]
    if len(M) < 2: return 0 if count else False
    i, j = np.triu_indices(len(M), 1)
    keep = idx[i] != idx[j]
    i, j = i[keep], j[keep]
    b, c = M[i], M[j]
    bc = np.hypot(*(b - c).T)
    l = np.maximum(np.maximum(d[i], d[j]), bc)
    ok = (l <= span) & (l > 0)
    h = np.abs((b[:, 0] - a[0]) * (c[:, 1] - a[1]) - (c[:, 0] - a[0]) * (b[:, 1] - a[1])) / np.maximum(l, 1e-9)
    return int(np.count_nonzero(ok & (h < height))) if count else bool(np.any(ok & (h < height)))

def crowd(pts, new, TW, TH, r=CLUMP_R):
    return sum(1 for p in pts if math.hypot(wrapd(p[0], new[0], TW), wrapd(p[1], new[1], TH)) < r)

def place(V, F=None, keep=(), margin=16.0, span=950.0, iters=3000, move=MOVE, ymove=140.0, seed=0, verbose=True, ncand=500, drop=0):
    """new discs [(kind, x, y, r)] for V.guns: each within `move` (and `ymove` along the loop) of its story place, on the best feature-side
    spot (Field.score) that keeps the rules -- a min-conflicts search: no too-flat triangle (span / HEIGHT + margin) with the other discs and
    the story props, no crowd (CLUMP_N within CLUMP_R). `keep` = indices left where they are."""
    F = F or Field(V)
    props = [(x, y) for _, x, y in story_props(V)]
    orig = [(g.get('kind', ''), g['x'], g['y'], g['r']) for g in V.guns]
    n = len(orig)
    rng = np.random.default_rng(seed)
    cx = F.xs[F.ok]; cy = F.ys[F.ok]; sc = F.score[F.ok]
    reach = 2.3 * V.k - 10                      # the low pass's cannon reach either side of the lane (replay: |x| <= 2.3 u)
    rmin = math.hypot(V.hx, V.hy) * .75 + STEP * 2
    def disc_r(k, x, y):
        r = min(orig[k][3], F.hard_room(x, y) - 1)
        if r < rmin or F.usable(x, y, r) < 6: return None
        return r
    cands = []
    for k in range(n):
        _, x0, y0, r0 = orig[k]
        if k in keep: cands.append([(x0, y0, r0, 0.0)]); continue
        def dist(xa, ya): return np.hypot(np.minimum(np.abs(cx - xa), V.TW - np.abs(cx - xa)), np.minimum(np.abs(cy - ya), V.TH - np.abs(cy - ya)))
        d = dist(x0, y0)
        # its STORY PLACE: within `move` of a disc of its own kind (the place the story names for it: a disc may slide along its
        # place, never off to another's), and within `ymove` of where it stood along the loop (the low pass's coverage)
        dk = np.min([dist(o[1], o[2]) for o in orig if o[0] == orig[k][0]], axis=0)
        lim = max(reach, abs(x0 - V.TW / 2))
        dy = np.minimum(np.abs(cy - y0), V.TH - np.abs(cy - y0))
        sel = np.nonzero((d <= move) & (dk <= MOVE) & (np.abs(cx - V.TW / 2) <= lim) & (dy <= ymove))[0]
        sel = sel[np.argsort(-(sc[sel] - .0008 * d[sel]))]
        L = []
        for c in sel:
            r = disc_r(k, float(cx[c]), float(cy[c]))
            if r is None: continue
            L.append((float(cx[c]), float(cy[c]), r, float(sc[c])))
            if len(L) >= ncand: break
        if not L: L = [(x0, y0, r0, -9.0)]
        if drop: L.append((None, None, 0, -99.0))     # the disc left out: its emplacement stands empty (at most `drop` of them)
        cands.append(L)
    pick = [0] * n
    def pos(k): return cands[k][pick[k]][:2]
    def dropped(): return sum(1 for j in range(n) if cands[j][pick[j]][0] is None)
    def conflicts(k, xy):
        if xy[0] is None: return .5 if dropped() - (1 if cands[k][pick[k]][0] is None else 0) < drop else 1e6
        others = [pos(j) for j in range(n) if j != k and cands[j][pick[j]][0] is not None]
        f = flat_with(others + props, xy, V.TH, span=span, height=HEIGHT + margin, count=True)
        cr = crowd(others, xy, V.TW, V.TH)
        c = f + (cr - CLUMP_N + 1) * 3 if cr >= CLUMP_N else f
        # crowding a neighbour
        for o in others:
            if math.hypot(wrapd(o[0], xy[0], V.TW), wrapd(o[1], xy[1], V.TH)) < CLUMP_R and crowd([p for p in others if p is not o] + [xy], o, V.TW, V.TH) >= CLUMP_N: c += 3
        return c
    for it in range(iters):
        bad = [k for k in range(n) if len(cands[k]) > 1 and conflicts(k, pos(k)) >= 1]
        if not bad: break
        k = bad[rng.integers(len(bad))]
        best, bi = None, pick[k]
        L = len(cands[k])
        look = list(range(min(L, 120))) + (sorted(rng.choice(np.arange(120, L), min(L - 120, 120), replace=False).tolist()) if L > 120 else [])
        if drop and L - 1 not in look: look.append(L - 1)
        for i in look:
            cd = cands[k][i]
            c = conflicts(k, cd[:2])
            key = (c, -cd[3])
            if best is None or key < best: best, bi = key, i
            if best[0] == 0 and i > 40: break
        if bi == pick[k] and best[0] > 0:
            bi = int(rng.integers(len(cands[k])))           # stuck: a random step out of it
        pick[k] = bi
    left = sum(1 for k in range(n) if conflicts(k, pos(k)) >= 1)
    if verbose: print('  %d iterations, %d disc(s) still in conflict' % (it + 1, left))
    out = []
    for k in range(n):
        x, y, r, _ = cands[k][pick[k]]
        if x is None: continue
        out.append((orig[k][0], int(round(x)), int(round(y)), int(r)))
    place.ctx = dict(cands=cands, pick=pick, conflicts=conflicts, orig=orig)
    return out

def built(ctx):
    out = []
    for k, L in enumerate(ctx['cands']):
        x, y, r, _ = L[ctx['pick'][k]]
        if x is not None: out.append((ctx['orig'][k][0], int(round(x)), int(round(y)), int(r)))
    return out

def repair(V, G, metric, base, write, rounds=3, alts=10, seed=0, verbose=True):
    """the low pass's replay held: while metric(G) (a (min placed, min seen, min seeds, mean seen) tuple, from gun_ground's replay) falls
    short of `base`, try each disc's next-best rule-keeping spots (place.ctx; a left-out disc may come back) and keep a step that raises
    the replay without lowering any of its minima"""
    ctx = place.ctx; cands, pick, conflicts = ctx['cands'], ctx['pick'], ctx['conflicts']
    rng = np.random.default_rng(seed)
    G = built(ctx); cur = metric(G)
    def short(m): return m[1] < base[1] or m[0] < min(base[0], 2)
    for rd in range(rounds):
        if not short(cur): break
        order = list(range(len(cands))); rng.shuffle(order)
        for k in order:
            if not short(cur): break
            old = pick[k]; tried = 0
            for i in range(len(cands[k])):
                if i == old or cands[k][i][0] is None: continue
                pick[k] = i
                if conflicts(k, cands[k][i][:2]) >= 1: continue
                tried += 1
                if tried > alts: break
                G2 = built(ctx); write(G2); m = metric(G2)
                if all(a >= b for a, b in zip(m[:3], cur[:3])) and (m[:3] != cur[:3] or m[3] > cur[3] + .01):
                    G, cur, old = G2, m, i
                    if verbose: print('    repair: disc %d -> %s: %s' % (k, cands[k][i][:3], m))
                    break
            pick[k] = old
            write(built(ctx))
    return built(ctx), cur

if __name__ == '__main__':
    a = sys.argv[1:]
    if a[0] == 'audit':
        vs = [int(v) for v in a[2:]] or [1, 2, 3, 4]
        bad = 0
        for v in vs:
            f = audit(GG.Variant(a[1], v)); bad += sum(1 for x in f.values() if x)
        sys.exit(1 if bad else 0)
    if a[0] == 'place':
        V = GG.Variant(a[1], int(a[2]))
        G = place(V)
        print('GUNS=[\n' + ',\n'.join(repr(g) for g in G) + ']')
    if a[0] == 'sheet':
        sheet(a[1], a[2], [int(v) for v in a[3:]] or [1, 2, 3, 4])
