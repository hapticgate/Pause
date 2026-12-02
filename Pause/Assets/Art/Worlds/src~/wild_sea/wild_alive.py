"""The wild loops' ALIVE pass and their masks (2026-11-30; user: "dont forget to make it feel alive with props and such too", "make sure the
props are placed in a sensable story driven way", "make sure some of the smokes are placed correctly"): every overlay stands where its story
puts it (story.md placement tables), smoke and steam rise from their real source (open water steaming into the cold air) and drift with the
story's wind; every overlay has a keep-out disc (overlays.json `keepouts`, tile texels) that nothing dealt or moving ever enters.
    python3 wild_alive.py <frost_v1|frost_v4|tide_v1|tide_v4> [--install] [--preview out.mp4 y0 y1] [--mask]
--install writes Backdrop3/v<n>/overlays.png + .json (Frost: FrostAlive; Tide: TideBaked + the placement_r3~ manifests); --mask writes mask.txt
(64 x 292 cells of 14 texels: W open water, O flat floe / plateau plots for launch pads and cannons, B under every overlay disc, C the rest)."""
import sys, os, json, re, uuid, math
import numpy as np
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import alive_fx as fx
import wild_fx  # noqa: F401  (registers the animal kinds)
import rocks    # the Tide gun stacks (rocks.py): their flat tops are mask C, each a 'rock' keep-out disc
ASSETS = os.path.normpath(os.path.join(HERE, '..', '..', '..', '..'))
RES = os.path.join(ASSETS, 'Art', 'Backgrounds', 'Resources', 'Worlds') + '/'
MAN = os.path.join(ASSETS, 'Art', 'Worlds', 'Tide', 'placement_r3~') + '/'
W, H, CELL = 896, 4096, 14
H_ = H


def periodic(ys, xs):
    from scipy.interpolate import CubicSpline
    cs = CubicSpline(list(ys) + [ys[0] + H], list(xs) + [xs[0]], bc_type='periodic')
    return lambda y: float(cs(y % H))


def site(kind, what, fx_, x, y, w, h, ms=125, r=None, **kw):
    return dict(kind=kind, what=what, fx=fx_, x=int(round(x)), y=int(round(y)) % H, w=w, h=h, ms=ms, r=r, kw=kw)


# ---------------------------------------------------------------------------------------------------------------- FROST v1 The Long Lead
lx = periodic([0, 500, 1000, 1400, 1800, 2200, 2600, 3000, 3400, 3800], [430, 462, 508, 548, 536, 500, 468, 436, 404, 408])
SEAICE = (.80, .86, .93); SEASMOKE = (.74, .80, .88); BRASH = (.78, .84, .92)
FROST_V1 = [
    # the seals' breathing holes in the old nilas, north (the lead's refrozen stretch): a haul-out round the holes
    site('seals', 'seals hauled out by their breathing holes in the north nilas', 'haulout', lx(260) + 4, 262, 40, 30, 250, kind_='seal',
         spots=((.25, .35, 15), (.45, .3, 160), (.62, .45, 95), (.35, .62, -20), (.7, .7, 200), (.52, .78, 40))),
    # a lone male bear working the north seal holes from the pack edge, downwind of them
    site('bear', 'a lone bear stalking the seal holes', 'bears', lx(340) + 58, 336, 26, 22, 250, spots=((.5, .5, 200, 0),)),
    # the open lead steams into the cold air: sea smoke off the open water, leaning east on the west wind
    site('lead', 'sea smoke steaming off the open lead, drawn east on the west wind', 'seasmoke', lx(1150) + 34, 1150, 110, 50, 250, color=SEASMOKE,
         srcs=((.12, .45), (.18, .7)), n=3, seed=41, loop=4),
    site('lead', 'sea smoke steaming off the open lead, drawn east on the west wind', 'seasmoke', lx(2320) + 34, 2320, 110, 50, 250, color=SEASMOKE,
         srcs=((.12, .45), (.18, .7)), n=3, seed=41, loop=4),
    # the polynya: the widest open water, steaming hardest; birds feeding over it; walrus on the floe edge beside it
    site('polynya', 'sea smoke steaming off the polynya, drawn east on the west wind', 'seasmoke', 610, 1730, 130, 70, 250, color=SEASMOKE,
         srcs=((.12, .3), (.2, .55), (.14, .8)), n=3, seed=43, loop=4),
    site('polynya', 'ivory gulls and fulmars working the polynya', 'gulls', 640, 1700, 70, 56, 150, n=4, seed=11, color=(.95, .96, .96)),
    site('polynya', 'walrus hauled out on the floe edge by the polynya', 'haulout', 712, 1890, 50, 34, 250, kind_='walrus',
         spots=((.2, .35, 170), (.38, .28, 150), (.55, .4, 190), (.32, .6, 160), (.5, .66, 200), (.72, .55, 175), (.66, .25, 160))),
    # brash ice carried north on the current along the open lead's edges
    site('lead', 'brash ice drifting north along the lead edge', 'current', lx(1450) - 32, 1450, 18, 110, 350, ang=-90, n=6, seed=21, loop=4,
         color=BRASH, alpha=.75, length=.07),
    site('lead', 'brash ice drifting north along the lead edge', 'current', lx(2050) + 34, 2050, 18, 110, 350, ang=-90, n=6, seed=21, loop=4,
         color=BRASH, alpha=.75, length=.07),
    # spindrift: snow streaming east off the old ridges on the west wind
    site('pack', 'spindrift streaming east off an old ridge', 'current', 150, 2620, 90, 26, 250, ang=0, n=7, seed=31, loop=4, color=(.90, .93, .97),
         alpha=.5, length=.12, solid=.25),
    site('pack', 'spindrift off the Great Ridge', 'current', 230, 3010, 90, 26, 250, ang=0, n=7, seed=31, loop=4, color=(.90, .93, .97),
         alpha=.5, length=.12, solid=.25),
    site('pack', 'spindrift over the drifting pack', 'current', 770, 760, 90, 26, 250, ang=0, n=7, seed=31, loop=4, color=(.90, .93, .97),
         alpha=.5, length=.12, solid=.25),
    # the sow and her cubs on the west end of the Great Ridge, where it meets the lead (they hunt the south seal holes)
    site('bears', 'a sow and two cubs on the Great Ridge by the lead', 'bears', lx(3020) - 70, 3046, 32, 26, 250, spots=((.5, .5, 30, 2),)),
    # the south seal holes in the old nilas
    site('seals', 'seals hauled out by their breathing holes in the south nilas', 'haulout', lx(3160) - 4, 3160, 36, 28, 250, kind_='seal',
         spots=((.3, .3, 80), (.6, .4, 260), (.4, .66, 120), (.7, .72, 60))),
    # the berg's wake: open water steaming, brash trailing south, fulmars over it
    site('berg', 'sea smoke steaming off the berg\'s wake, drawn east on the west wind', 'seasmoke', 736, 3700, 120, 70, 250, color=SEASMOKE,
         srcs=((.2, .3), (.24, .62)), n=3, seed=45, loop=4),
    site('berg', 'brash trailing south in the berg\'s wake', 'current', 716, 3740, 22, 90, 350, ang=90, n=5, seed=41, loop=4, color=BRASH,
         alpha=.75, length=.08),
    site('berg', 'fulmars over the berg\'s wake', 'gulls', 740, 3700, 60, 50, 150, n=3, seed=12, color=(.88, .90, .92)),
]
FROST_V1_OPEN = [  # O: the flat old floes that bear weight (pads, cannons): the Old Floe's pad plots and the welded old-pack floes
    [(90, 1340), (300, 1360), (330, 1800), (300, 2200), (150, 2160), (100, 1900)], [(90, 3270), (290, 3250), (300, 3560), (100, 3570)],
    [(150, 560), (330, 560), (330, 720), (150, 720)], [(150, 980), (330, 980), (330, 1130), (150, 1130)]]

# ----------------------------------------------------------------------------------------------------------- FROST v4 The Varr Ice Stream
sc = periodic([0, 600, 1100, 1600, 2100, 2600, 3100, 3600], [440, 420, 470, 500, 470, 430, 450, 470])
SNOW4 = (.62, .70, .84)
FROST_V4 = [
    site('mast', 'the buried radio mast\'s rag of flag snapping in the katabatic wind', 'flag', 200, 530, 12, 14, 125, at=(.4, .35)),
    site('nunatak', 'snow petrels at their nest ledges on the north nunatak', 'gulls', 110, 376, 54, 46, 175, n=3, seed=51,
         color=(.86, .90, .96), shade=(.52, .58, .68)),
    site('nunatak', 'snow petrels over the east nunatak', 'gulls', 780, 3066, 54, 46, 175, n=3, seed=52, color=(.86, .90, .96),
         shade=(.52, .58, .68)),
    # spindrift: snow streaming DOWN the picture on the katabatic wind, over the plateau and off the icefall
    site('plateau', 'spindrift running down the plateau', 'current', 740, 640, 26, 110, 175, ang=90, n=6, seed=61, color=SNOW4, alpha=.5,
         length=.12, solid=.25),
    site('plateau', 'spindrift running down the plateau', 'current', 120, 2980, 26, 110, 175, ang=90, n=6, seed=62, color=SNOW4,
         alpha=.5, length=.12, solid=.25),
    site('icefall', 'snow pouring off the icefall\'s seracs', 'current', sc(1990), 1990, 120, 40, 175, ang=90, n=8, seed=63, color=SNOW4,
         alpha=.55, length=.3, solid=.25),
    site('plateau', 'spindrift running down the plateau', 'current', 770, 1600, 26, 110, 175, ang=90, n=6, seed=64, color=SNOW4,
         alpha=.5, length=.12, solid=.25),
    # moonlight catching the wind-polished blue ice in the nunataks' lee
    site('blueice', 'moonlight glinting on the blue ice below the north nunatak', 'glints', 112, 500, 40, 60, 250, n=4, seed=65,
         color=(.70, .84, 1.0)),
    site('blueice', 'moonlight glinting on the blue ice below the west nunatak', 'glints', 122, 2530, 40, 60, 250, n=4, seed=66,
         color=(.70, .84, 1.0)),
]
# (the plateau's flat snow between the loop's edge and the shear margin, wide enough for a launch pad and its clear rim; never the frozen
#  melt lake on the east plateau, never the nunataks)
FROST_V4_OPEN = [[(30, 1250), (300, 1250), (300, 1850), (30, 1850)], [(640, 3420), (880, 3420), (880, 3920), (640, 3920)],
                 [(650, 860), (880, 860), (880, 1080), (650, 1080)], [(30, 3300), (290, 3300), (290, 3800), (30, 3800)]]


def _stream(y0, y1, half=95):
    ys = list(range(y0, y1, 50)) + [y1]
    return [(sc(y) - half, y) for y in ys] + [(sc(y) + half, y) for y in reversed(ys)]


# ... and the stream itself between its shear margins (smooth, flat fast ice: the plan's flat class), above and below the icefall -- the only
# flat ice inside the docks' reach (|x - 448| <~ 145 texels: the loop is drawn two ground columns wide)
FROST_V4_OPEN += [_stream(0, 1840), _stream(2160, 4096)]

# ------------------------------------------------------------------------------------------------------------- TIDE v1 / v4 The Hollin Bank
ex = periodic([0, 400, 800, 1150, 1450, 1700, 1880, 2050, 2250, 2500, 2800, 3150, 3500, 3800],
              [300, 320, 290, 300, 340, 470, 590, 600, 500, 360, 290, 270, 320, 310])
FOAM = (.84, .95, .90); WEED = (.62, .55, .32)
TIDE_V1 = [
    site('atoll', 'breakers peeling along the reef crest', 'shimmer', 470, 2052, 70, 40, thr=.42, sat=.4),
    site('atoll', 'breakers peeling along the reef crest', 'shimmer', 545, 2008, 70, 40, thr=.42, sat=.4),
    site('atoll', 'breakers peeling along the reef crest', 'shimmer', 615, 1962, 60, 40, thr=.42, sat=.4),
    site('buoys', 'the isolated-danger buoy\'s white flash', 'flash', 570, 1945, 22, 22, color=(1., .95, .80)),
    site('gulls', 'terns working the reef\'s break', 'gulls', 474, 1994, 70, 50, n=4, seed=71),
    site('atoll', 'the tide rip off the bank\'s tip', 'shimmer', 715, 1790, 60, 90, thr=.36, sat=.45, kx=.2, ky=.16),
    site('buoys', 'foam and weed riding the current seam north', 'current', ex(600) + 86, 600, 22, 120, ang=-90, n=6, seed=81, color=FOAM,
         alpha=.75, length=.07),
    site('buoys', 'foam and weed riding the current seam north', 'current', ex(1300) + 86, 1300, 22, 120, ang=-90, n=6, seed=82,
         color=WEED, alpha=.75, length=.07),
    site('buoys', 'foam and weed riding the current seam north', 'current', ex(2700) + 86, 2700, 22, 120, ang=-90, n=6, seed=83,
         color=FOAM, alpha=.75, length=.07),
    site('buoys', 'foam and weed riding the current seam north', 'current', ex(3420) + 86, 3420, 22, 120, ang=-90, n=6, seed=84,
         color=WEED, alpha=.75, length=.07),
    site('gannets', 'gannets plunge-diving on the bait ball over the canyon head', 'plunge', 240, 800, 30, 30, 125, at=(.5, .55), f0=0),
    site('gannets', 'gannets plunge-diving on the bait ball over the canyon head', 'plunge', 290, 770, 30, 30, 125, at=(.5, .55), f0=3),
    site('gannets', 'gannets plunge-diving on the bait ball over the canyon head', 'plunge', 330, 820, 30, 30, 125, at=(.5, .55), f0=5),
    site('gannets', 'gannets wheeling over the bait ball', 'gulls', 286, 720, 80, 50, n=4, seed=72, color=(.96, .96, .92)),
    site('gannets', 'a gannet working the tide rip', 'plunge', 706, 1730, 30, 30, 125, at=(.5, .55), f0=2),
    site('atoll', 'surf breaking on the Sandbank\'s south face', 'shimmer', 150, 3548, 80, 40, thr=.42, sat=.4),
    site('atoll', 'surf breaking on the Sandbank\'s south face', 'shimmer', 232, 3530, 70, 40, thr=.42, sat=.4),
    site('seals', 'grey seals hauled out on the Sandbank', 'haulout', 190, 3260, 60, 40, 250, kind_='sandseal',
         spots=((.2, .3, 10), (.35, .22, 200), (.5, .35, 30), (.3, .55, 170), (.48, .62, 0), (.65, .5, 190), (.8, .4, 20), (.62, .78, 150))),
]
NIGHT = (.32, .95, .78)
TIDE_V4 = [
    site('atoll', 'the reef\'s breakers lit green by plankton', 'glow', 470, 2052, 70, 40, path=((.05, .7), (.95, .3)), n=16, seed=1,
         color=NIGHT),
    site('atoll', 'the reef\'s breakers lit green by plankton', 'glow', 545, 2008, 70, 40, path=((.05, .7), (.95, .3)), n=16, seed=2,
         color=NIGHT),
    site('atoll', 'the reef\'s breakers lit green by plankton', 'glow', 615, 1962, 60, 40, path=((.05, .7), (.95, .3)), n=14, seed=3,
         color=NIGHT),
    site('buoys', 'the isolated-danger buoy\'s white flash', 'flash', 570, 1945, 26, 26, color=(1., .95, .82)),
    site('atoll', 'plankton glowing in the tide rip', 'glow', 715, 1790, 60, 90, n=22, seed=4, color=NIGHT),
    site('buoys', 'plankton glowing along the current seam', 'glow', ex(600) + 86, 600, 22, 120, path=((.5, 1.), (.5, 0.)), n=14, seed=5,
         color=NIGHT),
    site('buoys', 'plankton glowing along the current seam', 'glow', ex(1300) + 86, 1300, 22, 120, path=((.5, 1.), (.5, 0.)), n=14,
         seed=6, color=NIGHT),
    site('buoys', 'plankton glowing along the current seam', 'glow', ex(2700) + 86, 2700, 22, 120, path=((.5, 1.), (.5, 0.)), n=14,
         seed=7, color=NIGHT),
    site('buoys', 'plankton glowing along the current seam', 'glow', ex(3420) + 86, 3420, 22, 120, path=((.5, 1.), (.5, 0.)), n=14,
         seed=8, color=NIGHT),
    site('atoll', 'the Sandbank\'s surf glowing', 'glow', 150, 3548, 80, 40, path=((.05, .4), (.95, .6)), n=16, seed=9, color=NIGHT),
    site('atoll', 'the Sandbank\'s surf glowing', 'glow', 232, 3530, 70, 40, path=((.05, .5), (.95, .4)), n=14, seed=10, color=NIGHT),
    site('seals', 'grey seals asleep on the Sandbank', 'haulout', 190, 3260, 60, 40, 250, kind_='sandseal',
         spots=((.2, .3, 10), (.35, .22, 200), (.5, .35, 30), (.3, .55, 170), (.48, .62, 0), (.65, .5, 190), (.8, .4, 20), (.62, .78, 150))),
    site('moon', 'moonlight glittering on the swell of the deep', 'glints', 790, 1100, 80, 120, 250, n=8, seed=11, color=(.86, .92, .84)),
    site('moon', 'moonlight glittering on the swell of the deep', 'glints', 800, 2500, 80, 120, 250, n=8, seed=12, color=(.86, .92, .84)),
    site('moon', 'moonlight glittering on the swell of the deep', 'glints', 790, 3700, 80, 120, 250, n=8, seed=13, color=(.86, .92, .84)),
]

# CANNON GROUND (2026-11-30, the user, approved: cannon ground on every world): story discs on firm natural ground (wilderness: flat old ice,
# wind-packed plateau snow, the dry sand of the cay), clear of every alive keep-out; tile texels. (kind, x, y, r, the story reason)
# (the gun ground: each Frost story's guns.py, written as Backdrop3/v<n>/guns.json by story_sketch/gun_ground.py write / check / replay)


LOOPS = {
    'frost_v1': dict(world='frost', folder=RES + 'Frost/Backdrop3/v1/', sites=FROST_V1, open=FROST_V1_OPEN),
    'frost_v4': dict(world='frost', folder=RES + 'Frost/Backdrop3/v4/', sites=FROST_V4, open=FROST_V4_OPEN),
    'tide_v1': dict(world='tide', folder=RES + 'Tide/Backdrop3/v1/', sites=TIDE_V1, v=1),
    'tide_v4': dict(world='tide', folder=RES + 'Tide/Backdrop3/v4/', sites=TIDE_V4, v=4),
}


def looped(kind, n):
    """an effect drawn as an n-frame loop, its frames repeated to fill the 8 slots (identical crops share one sheet cell: the texture budget)"""
    name = '%s@%d' % (kind, n)
    if name not in fx.KIND:
        base = fx.KIND[kind]

        def g(c, **kw):
            old = fx.F, wild_fx.F
            fx.F = wild_fx.F = n
            try: fr = base(c, **kw)
            finally: fx.F, wild_fx.F = old
            return [fr[f % n] for f in range(old[0])]
        fx.KIND[name] = g
    return name


def sites_of(name):
    out = []
    for s in LOOPS[name]['sites']:
        s = dict(s); kw = dict(s['kw'])
        if 'kind_' in kw: kw['kind'] = kw.pop('kind_')
        if 'loop' in kw: s['fx'] = looped(s['fx'], kw.pop('loop'))
        s['kw'] = kw; out.append(s)
    return out


def build(name):
    L = LOOPS[name]
    tile = fx.load_drawn(L['folder'] + 'mid.png', L['world'])
    if name == 'tide_v4':      # the night set is drawn at TideTuning.VariantBrightness[4]
        tile = tile * .55
    return fx.render(tile, sites_of(name))


def keepouts(rendered, world=None):
    """one disc per overlay: round its whole frame box (every pixel it can light) plus a 6-texel margin; on Tide also one 'rock' disc
    per gun stack (rocks.py: the painted stack and its surf, nothing dealt on it)"""
    out = []
    for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
        r = s['r'] or (math.hypot(fw, fh) / 2 / fx.S + 6)
        out.append(dict(i=i, kind=s['kind'], x=round(s['x'], 1), y=round(s['y'], 1), r=round(r, 1)))
    if world == 'tide':
        for x, y, _ in rocks.ROCKS: out.append(dict(i=len(out), kind='rock', x=x, y=y, r=rocks.KEEP_R))
    return out


def install(name, rendered):
    L = LOOPS[name]; OUT = L['folder']
    sheet, sprites = fx.best_atlas(rendered)
    SH, SW = sheet.shape[:2]
    if L['world'] == 'frost':
        # drawn ungraded: the sheet's alpha-weighted luminance under WorldBackdropTest's atlas ceiling (.66), with room
        a = sheet[..., 3].astype(float) / 255; rgb = sheet[..., :3].astype(float) / 255
        lum = (a * (rgb @ [.2126, .7152, .0722])).sum() / max(1e-6, a[a > .01].sum())
        if lum > .62:
            sheet = sheet.copy(); sheet[..., :3] = np.round(rgb * (.62 / lum) * 255).astype(np.uint8)
            print(name, 'overlays dimmed %.3f -> .62' % lum)
    Image.fromarray(sheet, 'RGBA').save(OUT + 'overlays.png', optimize=True)
    meta = OUT + 'overlays.png.meta'
    if not os.path.exists(meta):
        tmpl = open(RES + 'Tide/Backdrop3/v1/overlays.png.meta').read()
        open(meta, 'w').write(re.sub(r'guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, tmpl, count=1))
    keep = keepouts(rendered, L['world'])
    ovs = []; man = []
    for i, (s, frames, fw, fh, tlx, tly) in enumerate(rendered):
        lb = fx.lit_box(frames, tlx, tly)
        anim = float(np.mean([(fr[..., 3] > .05 * 255).sum() for fr in frames]))
        ovs.append(dict(i=i, kind=s['kind'], what=s['what'], x=s['x'], y=s['y'], px=fw / 2, py=fh / 2, w=fw, h=fh, ms=s['ms'],
                        lit=[round(lb[0] - tlx), round(lb[1] - tly), round(lb[2] - tlx), round(lb[3] - tly)]))
        man.append(dict(overlay=i, kind=s['kind'], what=s['what'], effect=s['fx'], draw=True, frames=fx.F, frame_px=[fw, fh], frame_ms=s['ms'],
                        loop_s=s['ms'] * fx.F / 1000, phase='random per overlay (TideDirector), never shared', site_texel=[s['x'], s['y']],
                        frame_topleft_screen_px=[round(tlx, 3), round(tly, 3)], lit_box_screen_px=[round(q, 3) for q in lb],
                        anim_px_per_frame=int(round(anim)),
                        blend='alpha over the graded ground, UNGRADED and UNSCALED, pinned to the tile (scrolls with it, no parallax, no bob)'))
    data = dict(sheetW=SW, sheetH=SH, sprites=sprites, tileW=W, tileH=H, S=fx.S, frames=fx.F, overlays=ovs, keepouts=keep)
    json.dump(data, open(OUT + 'overlays.json', 'w'), separators=(',', ':'))
    if L['world'] == 'tide':
        v = L['v']
        json.dump(dict(world='tide', layout=v, tile='Art/Worlds/Tide/backdrop_story_v%d~ (the wild story loop) -> Tide/Backdrop3/v%d/mid.png' % (v, v),
                       S=fx.S, units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)',
                       alive='the wild alive pass, 2026-11-30: Art/Worlds/src~/wild_sea/wild_alive.py draws every overlay (no prop strip behind them)',
                       overlays=man), open(MAN + 'install_tide_v%d.json' % v, 'w'), indent=1)
        json.dump(dict(units='tile texels (896 x 4096, y down, wraps); screen px = texels * 1080*.98/896', keepouts=keep),
                  open(MAN + 'keepout_tide_v%d.json' % v, 'w'))
        json.dump({str(i): dict(kind=s['kind'], what=s['what'], x=s['x'], y=s['y']) for i, (s, *_r) in enumerate(rendered)},
                  open(MAN + 'overlays_src_v%d.json' % v, 'w'))
    print(name, len(ovs), 'overlays,', len(keep), 'discs, sheet', SW, 'x', SH, '%.0f KB RGBA32' % (SW * SH * 4 / 1024))


def mask(name, rendered, water_fn):
    """water_fn(tile rgb float) -> bool texel map of open water; the cells are W where most of the cell is water, B under a disc, O inside a
    plot (and dry), C the rest. Tide: every cell W but the Sandbank's dry crest and the gun stacks' flat tops (C)."""
    L = LOOPS[name]; cols, rows = W // CELL, H // CELL      # 64 x 292, as every story loop
    keep = keepouts(rendered, L['world'])
    if L['world'] == 'tide':
        # all sea, but the Sandbank's dry crest: C, firm sand (the only ground above water: its gun ground and the seals' haul-out)
        g = np.full((rows, cols), 'W')
        a = np.asarray(Image.open(L['folder'] + 'mid.png').convert('RGB')).astype(float)
        sand = (a[..., 1] - a[..., 0] < 16) & (a[..., 0] > 80)          # the grey-beige sand (the sea and its foam are green: g - r >= 23)
        sand[:2950] = False; sand[3600:] = False; sand[:, 320:] = False
        for r in range(rows):
            for c in range(cols):
                if sand[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL].mean() > .5: g[r, c] = 'C'
        for k in range(len(rocks.ROCKS)):          # each gun stack's flat top (its concrete pad): Deck, the cannons' story ground
            x0, y0, x1, y1 = rocks.box(k)
            for r in range(rows):
                for c in range(cols):
                    cy = (r + .5) * CELL; dy = (cy - (y0 + y1) / 2 + H / 2) % H - H / 2
                    if x0 <= c * CELL and (c + 1) * CELL <= x1 and abs(dy) + CELL / 2 <= (y1 - y0) / 2: g[r, c] = 'C'
    else:
        a = np.asarray(Image.open(L['folder'] + 'mid.png').convert('RGB')).astype(float) / 255
        wat = water_fn(a)
        ce = np.zeros((rows, cols))
        for r in range(rows):
            y0, y1 = int(r * H / rows), int((r + 1) * H / rows)
            ce[r] = wat[y0:y1].reshape(y1 - y0, cols, CELL).mean((0, 2))
        op = Image.new('L', (W, H), 0); d = ImageDraw.Draw(op)
        for poly in L['open']: d.polygon(poly, fill=255)
        op = np.asarray(op) > 0
        g = np.full((rows, cols), 'C')
        for r in range(rows):
            for c in range(cols):
                y0, y1 = int(r * H / rows), int((r + 1) * H / rows)
                if ce[r, c] >= .5: g[r, c] = 'W'
                elif op[y0:y1, c * CELL:(c + 1) * CELL].all() and ce[r, c] < .05: g[r, c] = 'O'
        for k in keep:
            for r in range(rows):
                for c in range(cols):
                    cx, cy = (c + .5) * CELL, (r + .5) * H / rows
                    dy = (cy - k['y'] + H / 2) % H - H / 2
                    if math.hypot(cx - k['x'], dy) < k['r'] + CELL * .5: g[r, c] = 'B'
    open(L['folder'] + 'mask.txt', 'w').write('\n'.join(''.join(row) for row in g) + '\n')
    sh = {k: round(float((g == k).mean()), 3) for k in 'WOBC'}
    print(name, 'mask', cols, 'x', rows, sh)
    return g


if __name__ == '__main__':
    name = sys.argv[1]
    r = build(name)
    if '--install' in sys.argv: install(name, r)
    if '--preview' in sys.argv:
        k = sys.argv.index('--preview')
        L = LOOPS[name]
        fx.preview(L['world'], L['folder'] + 'mid.png', r, sys.argv[k + 1], int(sys.argv[k + 2]), int(sys.argv[k + 3]), loops=8,
                   ms=[s['ms'] for s, *_ in r])
