"""Per-enemy anim specs. Coordinates in the source cell's own px (elites 384, bigs 256, mines their panel)."""
import math
import numpy as np
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Bosses', 'src~', 'anim'))
from rig import Part, orb, ring, spark, bolt, shard
import anim
from anim import P
import src_cells

ELITE_LAYOUT = dict(idle=16, idle_ticks=2, tell=6, tell_ticks=3, fire=3, fire_ticks=[1, 2, 2], recoil=3, recoil_ticks=[2, 3, 3])
BIG_LAYOUT = dict(idle=12, idle_ticks=3, tell=8, tell_ticks=3, fire=4, fire_ticks=[1, 1, 2, 2], recoil=4,
                  recoil_ticks=[2, 2, 3, 3], hit=True)


def mirror(poly, cx):
    return [(2 * cx - x, y) for x, y in poly]


def mx(pt, cx):
    return (2 * cx - pt[0], pt[1])


def elite_base(key, **kw):
    e = src_cells.elite(key)
    world = key.split('_')[0]
    d = dict(key=key, world=world, kind='elite', src=e['hull'], lights=e['lights'], layout=ELITE_LAYOUT,
             ramp=src_cells.ramp(e['flame_px']), flames=[dict(f) for f in e['nozzles']], grain=2,
             flame_strength={'idle': 1., 'tell': lambda i, n: 1 - .45 * (i + 1) / n, 'fire': lambda i, n: 1.5 - .25 * i,
                             'recoil': lambda i, n: 1.1 - .1 * i, 'hit': .8},
             muzzles=[(m['x'], m['y']) for m in e['def_']['muzzles']], cue=anim.cue_pal(world), src_cells=e)
    d.update(kw)
    return d


def charge_fx(points, pal, size=1., heading=90.):
    """tell: a stepped charge orb at each emitter growing in hard steps + motes drawn in; fire: a flash and a spark fan;
    recoil: a fading ember."""
    def fx(img, k, phase, t, i, n, _spec=[None]):
        u = (i + 1) / n
        pts = fx.spec.get('_mz', points) if fx.spec else points
        for j, (x, y) in enumerate(pts):
            if phase == 'tell':
                step = 2 + 5 * (1 if u > .66 else .6 if u > .33 else .3)
                orb(img, k, x, y, step * size, pal, strength=.45 + .55 * u)
                for m in range(int(2 + 4 * u)):
                    a = m * 67 + j * 40
                    r = (24 - 14 * u) * size
                    orb(img, k, x + math.cos(math.radians(a)) * r, y + math.sin(math.radians(a)) * r, 1.3 * size, pal, .9)
            elif phase == 'fire':
                s = 1 - i / max(1, n)
                orb(img, k, x, y, (10 * s + 4) * size, pal, strength=s + .2)
                spark(img, k, x, y, 8, 26 * size, pal[2], seed=5 + j + i * 3, strength=s + .2, spread=80, heading=heading)
            elif phase == 'recoil':
                orb(img, k, x, y, 4 * (1 - u) * size + .5, pal, strength=.5 * (1 - u))
        return img
    fx.spec = None
    return fx


def with_fx(s, size=1., heading=90.):
    s['fx'] = charge_fx(s['muzzles'], s['cue'], size, heading)
    s['fx'].spec = s
    return s


def big_base(key, pad=32, **kw):
    b = src_cells.big(key)
    world = key.split('_')[0]
    d = dict(key=key, world=world, kind='big', src=b['cells'][0], lights=None, layout=BIG_LAYOUT, pad=pad, base=b['C'],
             ramp=None, flames=[], grain=2, muzzles=[], cue=anim.cue_pal(world), cells=b['cells'],
             flame_strength={'idle': 1., 'tell': lambda i, n: 1 - .4 * (i + 1) / n, 'fire': lambda i, n: 1.5 - .2 * i,
                             'recoil': lambda i, n: 1.1 - .05 * i, 'hit': .8},
             showcase=['idle', 'idle', 'tell', 'fire', 'recoil', 'idle', 'hit', 'idle'])
    d.update(kw)
    return d


def erase(img, polys):
    """Clear drawn pixels inside polygons (the old painted flames; the live ones replace them)."""
    from rig import poly_mask
    out = img.copy()
    for p in polys:
        out[poly_mask(out.shape[0], p)] = 0
    return out


def ramp_of(img, poly, n=5):
    from rig import poly_mask
    m = poly_mask(img.shape[0], poly) & (img[..., 3] > 200)
    return src_cells.ramp(img[m], n)


# ---------------------------------------------------------------------------------------------------------------
# Ember -- Kilnback: a furnace caged in bone. The two lava horns and the carapace lobes breathe, the bone claw tips
# flex, the skull crest nods; furnace + cracks pulse (its lights strip); four live flames.
# Attack kiln_dump: the lobes and claws spread, the furnace flares at both muzzles, then the slag dumps.
# ---------------------------------------------------------------------------------------------------------------
def ember_elite_kilnback():
    cx = 192
    lobeL = [(50, 96), (132, 96), (132, 120), (112, 150), (100, 200), (100, 236), (50, 236)]   # (ends above the engine bells: they stay put)
    hornL = [(96, 28), (142, 28), (142, 104), (96, 104)]
    clawL = [(140, 226), (168, 226), (168, 312), (140, 312)]   # the bone tip only, clear of the bell
    crest = [(166, 0), (218, 0), (218, 46), (166, 46)]
    parts = [
        Part('crest', crest, (192, 46), z=1, fill='body'),
        Part('clawL', clawL, (150, 236), z=1, fill='clear'),
        Part('clawR', mirror(clawL, cx), mx((150, 236), cx), z=1, fill='clear'),
        Part('hornL', hornL, (128, 102), z=-1, fill='clear'),
        Part('hornR', mirror(hornL, cx), mx((128, 102), cx), z=-1, fill='clear'),
        Part('lobeL', lobeL, (128, 112), z=-2, fill='body'),
        Part('lobeR', mirror(lobeL, cx), mx((128, 112), cx), z=-2, fill='body'),
    ]
    idle = {
        'lobeL': [(0, -1.6, 0.)], 'lobeR': [(0, 1.6, 0.)],
        'hornL': [(0, -3.2, .6)], 'hornR': [(0, 3.2, .6)],
        'clawL': [(0, 6., 1.2)], 'clawR': [(0, -6., 1.2)],
        'crest': [(2, -1.2, 2.1, 2)],
    }
    wind = {'lobeL': P(-5, -2), 'lobeR': P(5, 2), 'hornL': P(-13), 'hornR': P(13), 'clawL': P(-16, -2), 'clawR': P(16, 2),
            'crest': P(0, 0, -3)}
    strike = {'lobeL': P(2, 1), 'lobeR': P(-2, -1), 'hornL': P(3), 'hornR': P(-3), 'clawL': P(14, 2, 2), 'clawR': P(-14, -2, 2),
              'crest': P(0, 0, 2)}
    tremble = {'hornL': P(1.5), 'hornR': P(-1.5), 'clawL': P(-1.5), 'clawR': P(1.5)}
    s = elite_base('ember_elite_kilnback', parts=parts, idle=idle, wind=wind, strike=strike, tremble=tremble,
                   flinch={'lobeL': P(-3), 'lobeR': P(3), 'clawL': P(6), 'clawR': P(-6), 'crest': P(0, 0, 3)})
    with_fx(s)
    # the furnace + cracks (the lights strip) breathe on the idle loop, flare through the tell
    s['glow_fn'] = lambda ph, t, i, n: (.75 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else \
        (.8 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s





GLOW_PINK = (290, 345, .35, .45)


# ---------------------------------------------------------------------------------------------------------------
# SPACE
# ---------------------------------------------------------------------------------------------------------------
def space_elite_orbit_reaver():
    """Two pairs of crescent horn-claws pinch round the head (the shots leave the upper tips); 4 live pink flames."""
    cx = 192
    hornL = [(40, 18), (152, 18), (152, 80), (130, 128), (40, 128)]
    clawL = [(40, 168), (118, 168), (118, 218), (40, 218)]
    parts = [Part('hornL', hornL, (138, 126), z=-1, fill='clear'), Part('hornR', mirror(hornL, cx), mx((138, 126), cx), z=-1, fill='clear'),
             Part('clawL', clawL, (116, 186), z=1, fill='clear'), Part('clawR', mirror(clawL, cx), mx((116, 186), cx), z=1, fill='clear')]
    idle = {'hornL': [(0, 4., 0.)], 'hornR': [(0, -4., 0.)], 'clawL': [(0, -5., 1.)], 'clawR': [(0, 5., 1.)]}
    wind = {'hornL': P(-14), 'hornR': P(14), 'clawL': P(12), 'clawR': P(-12)}
    strike = {'hornL': P(9), 'hornR': P(-9), 'clawL': P(-10), 'clawR': P(10)}
    s = elite_base('space_elite_orbit_reaver', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'hornL': P(1.5), 'hornR': P(-1.5)}, flinch={'hornL': P(6), 'hornR': P(-6), 'clawL': P(-5), 'clawR': P(5)},
                   muzzle_parts=['hornL', 'hornR'])
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .2 * math.sin(2 * math.pi * 2 * t)) if ph == 'idle' else (.9 + .5 * (i + 1) / n) if ph == 'tell' else 1.3 if ph == 'fire' else 1.
    return s


def space_elite_singularity_hauler():
    """The two grab-claws on top open and close (its shots leave their roots); the cage core pulses; 3 live pink flames."""
    cx = 192
    clawL = [(92, 4), (166, 4), (166, 58), (92, 58)]
    parts = [Part('clawL', clawL, (132, 58), z=1, fill='body'), Part('clawR', mirror(clawL, cx), mx((132, 58), cx), z=1, fill='body')]
    idle = {'clawL': [(0, -5., 0.)], 'clawR': [(0, 5., 0.)]}
    wind = {'clawL': P(-22, -2, 0), 'clawR': P(22, 2, 0)}
    strike = {'clawL': P(10), 'clawR': P(-10)}
    s = elite_base('space_elite_singularity_hauler', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'clawL': P(-2), 'clawR': P(2)}, flinch={'clawL': P(8), 'clawR': P(-8)},
                   muzzle_parts=['clawL', 'clawR'])
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.7 + .3 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def space_big():
    """Bastion: 3 live pink thruster flames under its engine cones, antennae sway, side armour pods breathe, the pink
    cage core pulses; tell: the cage charges, the flames gutter; fire: a flash at the cage."""
    # its two lit engine cones ARE painted flames (pink teardrops, dark-outlined): erased whole below the nacelles, the live
    # flames replace them (the unlit middle cone stays)
    s = big_base('space_big')
    s['src'] = erase(s['src'], [[(72, 207), (110, 207), (110, 240), (72, 240)], [(146, 207), (184, 207), (184, 240), (146, 240)]])
    s['ramp'] = [(255, 236, 248), (255, 150, 214), (246, 70, 170), (200, 30, 130), (120, 16, 86)]
    s['flames'] = [dict(x=90, y=203, w=20, len=34), dict(x=166, y=203, w=20, len=34)]
    antL = [(82, 14), (100, 14), (100, 52), (82, 52)]
    podL = [(50, 108), (80, 108), (80, 146), (50, 146)]
    nacL = [(66, 190), (114, 190), (114, 236), (66, 236)]
    parts = [Part('antL', antL, (90, 50), z=-1, fill='clear'), Part('antR', mirror(antL, 128), mx((90, 50), 128), z=-1, fill='clear'),
             Part('podL', podL, (80, 127), z=1, fill='body'), Part('podR', mirror(podL, 128), mx((80, 127), 128), z=1, fill='body')]
    idle = {'antL': [(0, 7., 0.)], 'antR': [(0, -7., .8)], 'podL': [(1, -1., 0., 2)], 'podR': [(1, 1., 0., 2)]}
    wind = {'antL': P(-12), 'antR': P(12), 'podL': P(0, -3, 0), 'podR': P(0, 3, 0)}
    strike = {'antL': P(8), 'antR': P(-8), 'podL': P(0, 1), 'podR': P(0, -1)}
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'antL': P(2), 'antR': P(-2)},
             flinch={'antL': P(10), 'antR': P(-10)}, emissive=GLOW_PINK, muzzles=[(128, 124)])
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .6 * (i + 1) / n) if ph == 'tell' else 1.5 if ph == 'fire' else 1.1
    with_fx(s, 1.2)
    return s


def space_mine():
    import mines
    return dict(world='space', key='space_mine', kind='mine', _renderer=mines.Mine, shell=70, reach=100, core=27, arm_h=26,
                sym=90., rock=4., emissive=GLOW_PINK, cue=anim.cue_pal('space'), material=mines.mat_sparks,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


# ---------------------------------------------------------------------------------------------------------------
# FROST
# ---------------------------------------------------------------------------------------------------------------
GLOW_ICE = (175, 215, .3, .6)


def frost_elite_rimebreaker():
    """The side ice claws flex out and in; the prow's tip charges (its shot); 2 live ice flames."""
    cx = 192
    clawL = [(66, 200), (118, 200), (118, 292), (66, 292)]
    parts = [Part('clawL', clawL, (112, 222), z=1, fill='clear'), Part('clawR', mirror(clawL, cx), mx((112, 222), cx), z=1, fill='clear')]
    idle = {'clawL': [(0, 7., 0.)], 'clawR': [(0, -7., 0.)]}
    wind = {'clawL': P(-22, -3, -4), 'clawR': P(22, 3, -4)}
    strike = {'clawL': P(14, 2), 'clawR': P(-14, -2)}
    s = elite_base('frost_elite_rimebreaker', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'clawL': P(-2), 'clawR': P(2)}, flinch={'clawL': P(10), 'clawR': P(-10)})
    with_fx(s, 1.)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .5 * (i + 1) / n) if ph == 'tell' else 1.3 if ph == 'fire' else 1.
    return s


def frost_elite_whiteout_sentinel():
    """The crown's side ice blades fan out and in round the fixed centre blade; the wing fins flex (their tips fire);
    2 live ice flames."""
    cx = 192
    bladeL = [(80, 100), (150, 100), (150, 200), (80, 200)]
    wingL = [(66, 222), (118, 222), (118, 296), (66, 296)]
    parts = [Part('bladeL', bladeL, (146, 192), z=-1, fill='body'), Part('bladeR', mirror(bladeL, cx), mx((146, 192), cx), z=-1, fill='body'),
             Part('wingL', wingL, (116, 262), z=1, fill='clear'), Part('wingR', mirror(wingL, cx), mx((116, 262), cx), z=1, fill='clear')]
    idle = {'bladeL': [(0, -4., 0.)], 'bladeR': [(0, 4., 0.)], 'wingL': [(0, 5., 1.3)], 'wingR': [(0, -5., 1.3)]}
    wind = {'bladeL': P(-14), 'bladeR': P(14), 'wingL': P(-12, 0, -2), 'wingR': P(12, 0, -2)}
    strike = {'bladeL': P(6), 'bladeR': P(-6), 'wingL': P(8), 'wingR': P(-8)}
    s = elite_base('frost_elite_whiteout_sentinel', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'bladeL': P(-1.5), 'bladeR': P(1.5)}, flinch={'bladeL': P(6), 'bladeR': P(-6), 'wingL': P(6), 'wingR': P(-6)},
                   muzzle_parts=[None, 'wingL', 'wingR'])
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .5 * (i + 1) / n) if ph == 'tell' else 1.3 if ph == 'fire' else 1.
    return s


def frost_big():
    """Glacier Golem: the ice fists swing and pump, the shoulder crystal crowns sway, the four chimneys vent LIVE ice
    vapour (the painted plumes erased); tell: fists draw back and up, the mouth charges ice-white; fire: fists punch down."""
    s = big_base('frost_big')
    src = s['src']
    # (plumes only: the outer chimneys' rims sit at y 42, the middle two's grilles start at y 29)
    plumes = [[(76, 8), (98, 8), (98, 41), (76, 41)], [(99, 8), (124, 8), (124, 28), (99, 28)], [(132, 8), (156, 8), (156, 28), (132, 28)], [(157, 8), (180, 8), (180, 41), (157, 41)]]
    s['ramp'] = [(245, 252, 255), (200, 240, 255), (125, 215, 255), (70, 150, 225), (40, 96, 170)]   # the vapour's own ice ramp
    s['src'] = erase(src, plumes)
    s['flames'] = [dict(x=x, y=y, w=10, len=24, dir_=(0., -1.)) for x, y in ((87, 44), (111, 31), (144, 31), (166, 44))]
    fistL = [(4, 128), (74, 128), (74, 240), (4, 240)]
    crownL = [(8, 34), (78, 34), (78, 126), (8, 126)]
    parts = [Part('fistL', fistL, (60, 132), z=1, fill='clear'), Part('fistR', mirror(fistL, 128), mx((60, 132), 128), z=1, fill='clear'),
             Part('crownL', crownL, (72, 100), z=-1, fill='body'), Part('crownR', mirror(crownL, 128), mx((72, 100), 128), z=-1, fill='body')]
    idle = {'fistL': [(0, 5., 0.), (2, 2., .5)], 'fistR': [(0, -5., 3.1), (2, 2., 3.6)], 'crownL': [(0, -3., .7)], 'crownR': [(0, 3., .7)]}
    wind = {'fistL': P(-20, -6, -14), 'fistR': P(20, 6, -14), 'crownL': P(-8), 'crownR': P(8)}
    strike = {'fistL': P(10, 4, 12), 'fistR': P(-10, -4, 12), 'crownL': P(4), 'crownR': P(-4)}
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'fistL': P(2), 'fistR': P(-2)},
             flinch={'fistL': P(-8), 'fistR': P(8), 'crownL': P(5), 'crownR': P(-5)}, emissive=GLOW_ICE, muzzles=[(128, 166)])
    s['glow_fn'] = lambda ph, t, i, n: (.9 + .15 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.1
    with_fx(s, 1.1)
    return s


def frost_mine():
    import mines
    return dict(world='frost', key='frost_mine', kind='mine', _renderer=mines.Mine, shell=62, reach=98, core=24, arm_h=24,
                sym=60., rock=4., emissive=GLOW_ICE, cue=anim.cue_pal('frost'), material=mines.mat_shards,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


# ---------------------------------------------------------------------------------------------------------------
# VERDANT (no lights strips: the glow pulses by hue)
# ---------------------------------------------------------------------------------------------------------------
GLOW_JADE = (95, 160, .5, .55)


def verdant_elite_thornlash():
    """Both curled vine whips lash (curl: they bend from the root), the leaf fins flap; tell: whips coil back; fire:
    they crack forward; 2 live green flames."""
    cx = 192
    whipL = [(50, 80), (122, 80), (122, 210), (50, 210)]
    leafL = [(24, 214), (112, 214), (112, 310), (24, 310)]
    parts = [Part('whipL', whipL, (116, 176), z=-1, fill='clear', curl=1.4), Part('whipR', mirror(whipL, cx), mx((116, 176), cx), z=-1, fill='clear', curl=1.4),
             Part('leafL', leafL, (112, 236), z=-1, fill='clear'), Part('leafR', mirror(leafL, cx), mx((112, 236), cx), z=-1, fill='clear')]
    idle = {'whipL': [(0, 9., 0.)], 'whipR': [(0, -9., .9)], 'leafL': [(0, -6., 1.6, 2)], 'leafR': [(0, 6., 1.6, 2)]}
    wind = {'whipL': P(-26), 'whipR': P(26), 'leafL': P(-8), 'leafR': P(8)}
    strike = {'whipL': P(24), 'whipR': P(-24), 'leafL': P(6), 'leafR': P(-6)}
    s = elite_base('verdant_elite_thornlash', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'whipL': P(-3), 'whipR': P(3)}, flinch={'whipL': P(10), 'whipR': P(-10)}, emissive=GLOW_JADE)
    with_fx(s, 1.)
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def verdant_elite_leafblade():
    """The scythe leaf-wings flex, the root tendrils sway under it; tell: wings rise; 2 live green flames."""
    cx = 192
    wingL = [(44, 60), (128, 60), (128, 262), (44, 262)]
    rootL = [(84, 236), (148, 236), (148, 300), (84, 300)]
    parts = [Part('wingL', wingL, (122, 226), z=-1, fill='clear'), Part('wingR', mirror(wingL, cx), mx((122, 226), cx), z=-1, fill='clear'),
             Part('rootL', rootL, (146, 246), z=1, fill='clear', curl=1.2), Part('rootR', mirror(rootL, cx), mx((146, 246), cx), z=1, fill='clear', curl=1.2)]
    idle = {'wingL': [(0, -4., 0.)], 'wingR': [(0, 4., 0.)], 'rootL': [(0, 7., .8)], 'rootR': [(0, -7., 2.)]}
    wind = {'wingL': P(10, 0, -4), 'wingR': P(-10, 0, -4), 'rootL': P(-10), 'rootR': P(10)}
    strike = {'wingL': P(-8), 'wingR': P(8), 'rootL': P(8), 'rootR': P(-8)}
    s = elite_base('verdant_elite_leafblade', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'wingL': P(1.5), 'wingR': P(-1.5)}, flinch={'wingL': P(-6), 'wingR': P(6)}, emissive=GLOW_JADE,
                   muzzle_parts=[None, 'wingL', 'wingR'])
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def verdant_big():
    """Bloom Maw: the four blue petal blades and two leaves beat (it keeps its flap), the toothed maw chews, the two top
    vents burn LIVE green (the painted flames erased); tell: petals spread, the maw gapes and charges jade; fire: snap."""
    s = big_base('verdant_big')
    src = s['src']
    plumes = [[(88, 18), (114, 18), (114, 48), (88, 48)], [(142, 18), (168, 18), (168, 48), (142, 48)]]
    s['ramp'] = ramp_of(src, plumes[0])
    s['src'] = erase(src, plumes)
    s['flames'] = [dict(x=101, y=52, w=12, len=24, dir_=(0., -1.)), dict(x=155, y=52, w=12, len=24, dir_=(0., -1.))]
    # the painted flames' base on the vent rims (a pale green strip): the vent's own neutral metal, in shadow
    s['src'], _ = src_cells.clear_baked(s['src'], [dict(x=101, y=56, w=10), dict(x=155, y=56, w=10)], 110, up=10, down=0, side=2,
                                        vmin=.5, smin=.3, hue_tol=40, white=True)
    upL = [(28, 22), (100, 22), (100, 84), (84, 116), (28, 116)]
    loL = [(26, 140), (92, 140), (92, 216), (26, 216)]
    leafL = [(14, 78), (84, 78), (84, 136), (14, 136)]
    jaw = [(104, 198), (152, 198), (152, 234), (104, 234)]
    parts = [Part('jaw', jaw, (128, 200), z=1, fill='maw'),
             Part('upL', upL, (100, 108), z=-1, fill='body'), Part('upR', mirror(upL, 128), mx((100, 108), 128), z=-1, fill='body'),
             Part('loL', loL, (96, 144), z=-1, fill='body'), Part('loR', mirror(loL, 128), mx((96, 144), 128), z=-1, fill='body'),
             Part('leafL', leafL, (88, 112), z=-2, fill='clear'), Part('leafR', mirror(leafL, 128), mx((88, 112), 128), z=-2, fill='clear')]
    idle = {'upL': [(0, -6., 0.)], 'upR': [(0, 6., 0.)], 'loL': [(0, 6., 0.)], 'loR': [(0, -6., 0.)],
            'leafL': [(0, -5., 1.)], 'leafR': [(0, 5., 1.)], 'jaw': [(2, 2., 0., 2)]}
    wind = {'upL': P(-12), 'upR': P(12), 'loL': P(12), 'loR': P(-12), 'leafL': P(-10), 'leafR': P(10), 'jaw': P(0, 0, 7)}
    strike = {'upL': P(5), 'upR': P(-5), 'loL': P(-5), 'loR': P(5), 'jaw': P(0, 0, -1)}
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'jaw': P(0, 0, 1)}, maw_dark=(16, 22, 12),
             flinch={'upL': P(6), 'upR': P(-6), 'jaw': P(0, 0, 3)}, emissive=GLOW_JADE, muzzles=[(128, 222)])
    s['maw_fn'] = lambda ph, i, n: (min(1., .3 + (i + 1) / n), s['cue'][1], (128, 214), 18) if ph in ('tell', 'fire') else None
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.1
    s['idle_flap'] = True
    with_fx(s, 1.)
    return s


def verdant_mine():
    import mines
    return dict(world='verdant', key='verdant_mine', kind='mine', _renderer=mines.Mine, shell=66, reach=104, core=22, arm_h=22,
                sym=0., rock=4., emissive=(55, 150, .45, .5), cue=anim.cue_pal('verdant'), material=mines.mat_embers,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


# ---------------------------------------------------------------------------------------------------------------
# EMBER (Kilnback above)
# ---------------------------------------------------------------------------------------------------------------
GLOW_LAVA = (12, 50, .55, .6)


def ember_elite_brass_vulture():
    """The horned side turrets swivel in on the target, the upper and lower tusks snap; 2 live flames."""
    cx = 192
    turL = [(44, 26), (124, 26), (124, 176), (44, 176)]
    tuskL = [(100, 146), (158, 146), (158, 200), (100, 200)]
    lowL = [(78, 226), (114, 226), (114, 282), (78, 282)]
    parts = [Part('tuskL', tuskL, (150, 162), z=1, fill='clear'), Part('tuskR', mirror(tuskL, cx), mx((150, 162), cx), z=1, fill='clear'),
             Part('lowL', lowL, (110, 236), z=1, fill='clear'), Part('lowR', mirror(lowL, cx), mx((110, 236), cx), z=1, fill='clear'),
             Part('turL', turL, (102, 150), z=-1, fill='body'), Part('turR', mirror(turL, cx), mx((102, 150), cx), z=-1, fill='body')]
    idle = {'turL': [(0, 3., 0.)], 'turR': [(0, -3., .5)], 'tuskL': [(0, -6., 1.)], 'tuskR': [(0, 6., 1.)], 'lowL': [(0, 7., 2.)], 'lowR': [(0, -7., 2.)]}
    wind = {'turL': P(8), 'turR': P(-8), 'tuskL': P(-16), 'tuskR': P(16), 'lowL': P(14), 'lowR': P(-14)}
    strike = {'turL': P(-3), 'turR': P(3), 'tuskL': P(10), 'tuskR': P(-10), 'lowL': P(-10), 'lowR': P(10)}
    s = elite_base('ember_elite_brass_vulture', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'tuskL': P(-2), 'tuskR': P(2)}, flinch={'tuskL': P(8), 'tuskR': P(-8), 'turL': P(-4), 'turR': P(4)})
    with_fx(s, 1.)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def ember_big():
    """Magma Skull: the fang row chomps (a jaw over a lava gullet), the ram horns flex, the cracks and eyes pulse;
    tell: the jaw drops and the maw fills amber; fire: a roar kick."""
    s = big_base('ember_big')
    jaw = [(94, 184), (162, 184), (162, 234), (94, 234)]          # the central fangs: the gullet opens only between them
    tuskL = [(36, 150), (94, 150), (94, 234), (36, 234)]          # the cheek tusks swing out with the bite
    hornL = [(18, 26), (100, 26), (100, 124), (18, 124)]
    parts = [Part('jaw', jaw, (128, 182), z=1, fill='maw'),
             Part('tuskL', tuskL, (88, 160), z=1, fill='clear'), Part('tuskR', mirror(tuskL, 128), mx((88, 160), 128), z=1, fill='clear'),
             Part('hornL', hornL, (92, 80), z=-1, fill='clear'), Part('hornR', mirror(hornL, 128), mx((92, 80), 128), z=-1, fill='clear')]
    idle = {'jaw': [(2, 2.5, 0., 2)], 'tuskL': [(0, 3., 0., 2)], 'tuskR': [(0, -3., 0., 2)], 'hornL': [(0, -2.5, .4)], 'hornR': [(0, 2.5, .4)]}
    wind = {'jaw': P(0, 0, 11, 1., 1.04), 'tuskL': P(10), 'tuskR': P(-10), 'hornL': P(-7), 'hornR': P(7)}
    strike = {'jaw': P(0, 0, 14, 1., 1.06), 'tuskL': P(14), 'tuskR': P(-14), 'hornL': P(4), 'hornR': P(-4)}
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'jaw': P(0, 0, 1)}, maw_dark=(26, 8, 4),
             flinch={'jaw': P(0, 0, 4), 'hornL': P(5), 'hornR': P(-5)}, emissive=GLOW_LAVA, muzzles=[(128, 196)])
    s['maw_fn'] = lambda ph, i, n: (min(1., .3 + (i + 1) / n), s['cue'][1], (128, 192), 26) if ph in ('tell', 'fire') else (.25, s['cue'][0], (128, 192), 26)
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.1
    with_fx(s, 1.2)
    return s


def ember_mine():
    import mines
    return dict(world='ember', key='ember_mine', kind='mine', _renderer=mines.Mine, shell=64, reach=104, core=22, arm_h=22,
                sym=0., rock=4., emissive=GLOW_LAVA, cue=anim.cue_pal('ember'), material=mines.mat_embers, chase_dim=.6,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


# ---------------------------------------------------------------------------------------------------------------
# TIDE
# ---------------------------------------------------------------------------------------------------------------
GLOW_AQUA = (165, 200, .45, .6)


def tide_elite_thunderfin():
    """The manta wings beat (a fold toward the root and back); tell: wings lift and the cells charge aqua; 2 live flames."""
    cx = 192
    wingL = [(48, 112), (128, 112), (128, 240), (48, 240)]
    parts = [Part('wingL', wingL, (128, 160), z=-1, fill='body'), Part('wingR', mirror(wingL, cx), mx((128, 160), cx), z=-1, fill='body')]
    idle = {'wingL': [(0, -4., 0.), (3, -.09, 0.)], 'wingR': [(0, 4., 0.), (3, -.09, 0.)]}
    wind = {'wingL': P(-8, 0, -3, .9), 'wingR': P(8, 0, -3, .9)}
    strike = {'wingL': P(5, 0, 1, 1.04), 'wingR': P(-5, 0, 1, 1.04)}
    s = elite_base('tide_elite_thunderfin', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'wingL': P(-1.5), 'wingR': P(1.5)}, flinch={'wingL': P(5), 'wingR': P(-5)})
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def tide_elite_trawler():
    """The twin hulls bob out of step, the drag-net frame swings under it; tell: the frame hauls back; 2 live flames."""
    cx = 192
    hullL = [(44, 8), (140, 8), (140, 270), (44, 270)]
    net = [(140, 226), (246, 226), (246, 312), (140, 312)]
    parts = [Part('net', net, (192, 228), z=-1, fill='clear'),
             Part('hullL', hullL, (132, 140), z=1, fill='body'), Part('hullR', mirror(hullL, cx), mx((132, 140), cx), z=1, fill='body')]
    idle = {'net': [(0, 5., 0.)], 'hullL': [(2, 1.5, 0.), (0, -1., 0.)], 'hullR': [(2, 1.5, 3.1), (0, 1., 3.1)]}
    wind = {'net': P(0, 0, -6, 1., .9), 'hullL': P(-2, -2), 'hullR': P(2, 2)}
    strike = {'net': P(0, 0, 5, 1., 1.06), 'hullL': P(1, 1), 'hullR': P(-1, -1)}
    s = elite_base('tide_elite_trawler', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'net': P(2)}, flinch={'net': P(8), 'hullL': P(-2), 'hullR': P(2)},
                   muzzle_parts=['hullL', 'hullR', None])
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def tide_big():
    """Nautilus Bulwark: the antenna feelers curl, the side cannons bob, the eyes and mouth pulse aqua; tell: the cannons
    draw back and the mouth charges; fire: the cannons kick."""
    s = big_base('tide_big')
    feelL = [(24, 18), (78, 18), (78, 118), (24, 118)]
    canL = [(16, 122), (66, 122), (66, 200), (16, 200)]
    parts = [Part('feelL', feelL, (72, 110), z=-1, fill='clear', curl=1.3), Part('feelR', mirror(feelL, 128), mx((72, 110), 128), z=-1, fill='clear', curl=1.3),
             Part('canL', canL, (64, 160), z=1, fill='body'), Part('canR', mirror(canL, 128), mx((64, 160), 128), z=1, fill='body')]
    idle = {'feelL': [(0, -9., 0.)], 'feelR': [(0, 9., 1.)], 'canL': [(2, 2., 0.)], 'canR': [(2, 2., 3.1)]}
    wind = {'feelL': P(-16), 'feelR': P(16), 'canL': P(0, -4, -5), 'canR': P(0, 4, -5)}
    strike = {'feelL': P(8), 'feelR': P(-8), 'canL': P(0, 2, 6), 'canR': P(0, -2, 6)}
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'canL': P(0, -1), 'canR': P(0, 1)},
             flinch={'feelL': P(10), 'feelR': P(-10)}, emissive=GLOW_AQUA, muzzles=[(128, 206)])
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.1
    with_fx(s, 1.2)
    return s


def tide_mine():
    import mines
    return dict(world='tide', key='tide_mine', kind='mine', _renderer=mines.Mine, shell=66, reach=104, core=24, arm_h=22,
                sym=0., rock=4., emissive=GLOW_AQUA, cue=anim.cue_pal('tide'), material=mines.mat_sparks,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


# ---------------------------------------------------------------------------------------------------------------
# STORM
# ---------------------------------------------------------------------------------------------------------------
GLOW_VOLT = (250, 275, .35, .55)


def storm_elite_skyhook_harrier():
    """Both anchor hooks swing on their chain mounts out of step; tell: hooks wind back; fire: they lash in; live flames."""
    cx = 192
    hookL = [(56, 30), (128, 30), (128, 142), (56, 142)]
    parts = [Part('hookL', hookL, (92, 140), z=-1, fill='clear'), Part('hookR', mirror(hookL, cx), mx((92, 140), cx), z=-1, fill='clear')]
    idle = {'hookL': [(0, 7., 0.)], 'hookR': [(0, -7., 1.6)]}
    wind = {'hookL': P(-18), 'hookR': P(18)}
    strike = {'hookL': P(14), 'hookR': P(-14)}
    s = elite_base('storm_elite_skyhook_harrier', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'hookL': P(-2), 'hookR': P(2)}, flinch={'hookL': P(9), 'hookR': P(-9)})
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def storm_elite_rod_dancer():
    """The X blade-wings scissor (upper pair and lower pair in counter-phase); tell: blades open; fire: snap shut."""
    cx = 192
    upL = [(44, 80), (132, 80), (132, 184), (44, 184)]
    loL = [(44, 186), (130, 186), (130, 292), (44, 292)]
    parts = [Part('upL', upL, (128, 176), z=-1, fill='clear'), Part('upR', mirror(upL, cx), mx((128, 176), cx), z=-1, fill='clear'),
             Part('loL', loL, (128, 192), z=-1, fill='clear'), Part('loR', mirror(loL, cx), mx((128, 192), cx), z=-1, fill='clear')]
    idle = {'upL': [(0, 5., 0.)], 'upR': [(0, -5., 0.)], 'loL': [(0, -5., 0.)], 'loR': [(0, 5., 0.)]}
    wind = {'upL': P(12), 'upR': P(-12), 'loL': P(-12), 'loR': P(12)}
    strike = {'upL': P(-7), 'upR': P(7), 'loL': P(7), 'loR': P(-7)}
    s = elite_base('storm_elite_rod_dancer', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'upL': P(1.5), 'upR': P(-1.5)}, flinch={'upL': P(-6), 'upR': P(6), 'loL': P(6), 'loR': P(-6)})
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def storm_big():
    """Cloud Whale: the wing-fins beat, the two tesla stacks burn LIVE violet (painted plumes erased), the eye pulses;
    tell: wings lift, the eye charges white-violet; fire: discharge kick."""
    s = big_base('storm_big')
    src = s['src']
    plumes = [[(60, 0), (196, 0), (196, 50), (60, 50)],
              [(64, 50), (80, 50), (80, 78), (64, 78)], [(176, 50), (194, 50), (194, 78), (176, 78)]]
    s['ramp'] = ramp_of(src, [(66, 14), (126, 14), (126, 50), (66, 50)])
    s['src'] = erase(src, plumes)
    s['flames'] = [dict(x=100, y=52, w=16, len=34, dir_=(0., -1.)), dict(x=157, y=52, w=16, len=34, dir_=(0., -1.))]
    s['src'], _ = src_cells.clear_baked(s['src'], [dict(x=100, y=60, w=30), dict(x=157, y=60, w=30), dict(x=128, y=60, w=14)], 275, up=14, down=0, side=4,
                                        vmin=.5, smin=.3, hue_tol=40, white=True)
    wingL = [(16, 60), (80, 60), (80, 176), (16, 176)]
    parts = [Part('wingL', wingL, (78, 120), z=-1, fill='clear'), Part('wingR', mirror(wingL, 128), mx((78, 120), 128), z=-1, fill='clear')]
    idle = {'wingL': [(0, -6., 0.)], 'wingR': [(0, 6., 0.)]}
    wind = {'wingL': P(-14), 'wingR': P(14)}
    strike = {'wingL': P(6), 'wingR': P(-6)}
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'wingL': P(-2), 'wingR': P(2)},
             flinch={'wingL': P(7), 'wingR': P(-7)}, emissive=GLOW_VOLT, muzzles=[(128, 173)])
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.1
    with_fx(s, 1.2)
    return s


def storm_mine():
    import mines
    return dict(world='storm', key='storm_mine', kind='mine', _renderer=mines.Mine, shell=66, reach=106, core=24, arm_h=22,
                sym=0., rock=4., emissive=GLOW_VOLT, cue=anim.cue_pal('storm'), material=mines.mat_arcs,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


# ---------------------------------------------------------------------------------------------------------------
# DESERT
# ---------------------------------------------------------------------------------------------------------------
GLOW_SUN = (35, 58, .45, .6)


def _disc(cx, cy, r, n=20):
    return [(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n)) for i in range(n)]


def desert_elite_scorpion_walker():
    """The big horn-pincers pinch, the side legs step out of phase; tell: pincers rear up; fire: they snap in; live flames."""
    cx = 192
    clawL = [(40, 8), (136, 8), (136, 104), (40, 104)]
    legL = [(40, 106), (86, 106), (86, 172), (40, 172)]
    parts = [Part('clawL', clawL, (96, 100), z=1, fill='clear'), Part('clawR', mirror(clawL, cx), mx((96, 100), cx), z=1, fill='clear'),
             Part('legL', legL, (84, 140), z=-1, fill='clear'), Part('legR', mirror(legL, cx), mx((84, 140), cx), z=-1, fill='clear')]
    idle = {'clawL': [(0, 5., 0.)], 'clawR': [(0, -5., 0.)], 'legL': [(0, 7., 0., 2)], 'legR': [(0, -7., 1.6, 2)]}
    wind = {'clawL': P(-9, 0, 2), 'clawR': P(9, 0, 2), 'legL': P(-6), 'legR': P(6)}
    strike = {'clawL': P(12, 0, 2), 'clawR': P(-12, 0, 2), 'legL': P(4), 'legR': P(-4)}
    s = elite_base('desert_elite_scorpion_walker', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'clawL': P(-2), 'clawR': P(2)}, flinch={'clawL': P(8), 'clawR': P(-8)})
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def desert_elite_dune_stalker():
    """The horn mandibles open and close, the blue wing-shells flex; tell: mandibles spread; fire: they clamp; live flames."""
    cx = 192
    mandL = [(104, 28), (166, 28), (166, 112), (104, 112)]
    wingL = [(44, 130), (150, 130), (150, 272), (44, 272)]
    parts = [Part('mandL', mandL, (162, 106), z=1, fill='clear'), Part('mandR', mirror(mandL, cx), mx((162, 106), cx), z=1, fill='clear'),
             Part('wingL', wingL, (150, 150), z=-1, fill='clear'), Part('wingR', mirror(wingL, cx), mx((150, 150), cx), z=-1, fill='clear')]
    idle = {'mandL': [(0, -6., 0.)], 'mandR': [(0, 6., 0.)], 'wingL': [(0, -3., 1.)], 'wingR': [(0, 3., 1.)]}
    wind = {'mandL': P(-16), 'mandR': P(16), 'wingL': P(-6), 'wingR': P(6)}
    strike = {'mandL': P(10), 'mandR': P(-10), 'wingL': P(3), 'wingR': P(-3)}
    s = elite_base('desert_elite_dune_stalker', parts=parts, idle=idle, wind=wind, strike=strike,
                   tremble={'mandL': P(-2), 'mandR': P(2)}, flinch={'mandL': P(8), 'mandR': P(-8), 'wingL': P(4), 'wingR': P(-4)})
    with_fx(s, .9)
    s['glow_fn'] = lambda ph, t, i, n: (.8 + .25 * math.sin(2 * math.pi * t)) if ph == 'idle' else (.9 + .6 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.
    return s


def desert_big():
    """Sandbarge: the 4 fan rotors SPIN (8 blades, 90 deg a loop), the tusks sway, the sun core pulses; tell: the fans spin
    up and the core charges sun-white; fire: flash + kick."""
    s = big_base('desert_big')
    fans = {'fanTL': (48, 52), 'fanTR': (208, 52), 'fanBL': (48, 183), 'fanBR': (208, 183)}
    tuskL = [(68, 198), (94, 198), (94, 242), (68, 242)]
    parts = [Part(k, _disc(x, y, 25), (x, y), z=1, fill='body') for k, (x, y) in fans.items()]
    parts += [Part('tuskL', tuskL, (82, 200), z=1, fill='clear'), Part('tuskR', mirror(tuskL, 128), mx((82, 200), 128), z=1, fill='clear')]
    idle = {k: [(5, 90. if 'L' in k else -90., 0.)] for k in fans}
    idle.update({'tuskL': [(0, 4., 0.)], 'tuskR': [(0, -4., 0.)]})
    # tell / fire: the fans whirl on (a further 22.5 / 45 deg on top of the loop's rest, a blade-step each frame reads as spin-up)
    wind = {k: P(22.5 if 'L' in k else -22.5) for k in fans}; wind.update({'tuskL': P(-8), 'tuskR': P(8)})
    strike = {k: P(45. if 'L' in k else -45.) for k in fans}; strike.update({'tuskL': P(6), 'tuskR': P(-6)})
    s.update(parts=parts, idle=idle, wind=wind, strike=strike, tremble={'tuskL': P(-2), 'tuskR': P(2)},
             flinch={'tuskL': P(6), 'tuskR': P(-6)}, emissive=GLOW_SUN, muzzles=[(128, 104)])
    s['glow_fn'] = lambda ph, t, i, n: (.85 + .2 * math.sin(2 * math.pi * t)) if ph == 'idle' else (1. + .5 * (i + 1) / n) if ph == 'tell' else 1.4 if ph == 'fire' else 1.1
    with_fx(s, 1.1)
    return s


def desert_mine():
    import mines
    return dict(world='desert', key='desert_mine', kind='mine', _renderer=mines.Mine, shell=64, reach=104, core=30, arm_h=22,
                sym=0., rock=4., emissive=GLOW_SUN, cue=anim.cue_pal('desert'), material=mines.mat_sparks,
                showcase=['idle', 'idle', 'arm', 'arm', 'arm', 'idle'])


SPECS = {k: v for k, v in list(globals().items()) if callable(v) and any(k.startswith(w + '_') for w in anim.WORLDS)}
