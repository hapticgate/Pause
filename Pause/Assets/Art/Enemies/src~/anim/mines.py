import os
"""Rail-mine anim: the ball (shell + lugs) rocks on its clamp, the core turns by its symmetry, the cue lights chase round the
shell; arming: the core charges in steps, a halo ring pulses out, the world's material crackles. The clamp never moves."""
import math
import numpy as np
from PIL import Image
import sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Bosses', 'src~', 'anim'))
import rig
from rig import compose, orb, ring, spark, bolt, shard
import anim, src_cells

CORE_PX = {'space': (51.7, 1.5), 'frost': (43.5, -.5), 'verdant': (26.3, -6.6), 'ember': (46.3, 2.9), 'tide': (42., 7.5),
           'storm': (23.9, -1.1), 'desert': (32.2, 1.9)}
MINE_LAYOUT = dict(idle=12, idle_ticks=3, arm=8, arm_ticks=2)


def rotate(layer_up, size, centre, deg):
    return rig.affine_layer(layer_up, size, centre, deg, 0, 0, 1, 1)


class Mine:
    def __init__(self, spec):
        s = self.s = spec
        m = src_cells.mine(s['world'])
        self.cell = C = m['cell']
        cx, cy = C / 2 + CORE_PX[s['world']][0], C / 2 - CORE_PX[s['world']][1]
        self.c = (cx + s.get('centre_dx', 0), cy + s.get('centre_dy', 0))
        ys, xs = np.mgrid[0:C, 0:C]
        r = np.hypot(xs + .5 - self.c[0], ys + .5 - self.c[1])
        self.layers = {}
        for name in ('dormant', 'waking'):
            src = m[name]
            op = src[..., 3] > 0
            arm = (xs < self.c[0] - s['shell'] * .9) & (np.abs(ys + .5 - self.c[1]) < s['arm_h'])
            ball = op & (r < s['reach']) & ~arm
            core = op & (r < s['core'])
            shell = ball & ~core
            static = src.copy(); static[ball] = 0
            sh = np.zeros_like(src); sh[shell] = src[shell]
            co = np.zeros_like(src); co[core] = src[core]
            self.layers[name] = (static, rig.upscale(sh), rig.upscale(co), src)
        self.r = r
        self.ang = np.degrees(np.arctan2(ys + .5 - self.c[1], xs + .5 - self.c[0]))

    def frame(self, name, rock, spin, t, phase, i, n):
        s = self.s
        static, sh, co, src = self.layers[name]
        C = self.cell
        out = static.copy()
        out = compose(out, rotate(sh, C, self.c, rock))
        out = compose(out, rotate(co, C, self.c, spin))
        # the cue lights chase round the shell: lit in a travelling 120-deg window, dimmed elsewhere (hard steps)
        em = s['emissive']
        lit = anim.emissive(out, em, 1.)       # (identity, but finds the mask)
        a = out.astype(np.float32) / 255.
        mx = a[..., :3].max(-1); mn = a[..., :3].min(-1); d = mx - mn + 1e-6
        rr, gg, bb = a[..., 0], a[..., 1], a[..., 2]
        h = np.where(mx == rr, ((gg - bb) / d) % 6, np.where(mx == gg, (bb - rr) / d + 2, (rr - gg) / d + 4)) * 60
        lo, hi, smin, vmin = em
        inb = (h >= lo) & (h <= hi) if lo <= hi else (h >= lo) | (h <= hi)
        msk = inb & (d / np.maximum(mx, 1e-6) > smin) & (mx > vmin) & (out[..., 3] > 0) & (self.r > s['core'])
        rel = (self.ang - 360 * (t * s.get('chase_turns', 1)) - rock) % 360
        win = rel < 120
        o = out.astype(np.float32)
        boost = s.get('chase_boost', .45) if phase == 'idle' else .7
        o[msk & win, :3] += (255 - o[msk & win, :3]) * (boost * (1 - rel[msk & win] / 120.))[:, None]
        o[msk & ~win, :3] *= s.get('chase_dim', .7) if phase == 'idle' else .85
        out = np.clip(o, 0, 255).astype(np.uint8)
        pre = out.copy()
        k = 1.
        cx, cy = self.c
        pal = s['cue']
        if phase == 'idle':
            # the core breathes: one small stepped glint on the loop's beat
            g = .5 + .5 * math.sin(2 * math.pi * t)
            if g > .7:
                orb(out, k, cx, cy, s['core'] * .25 * (g - .4), pal, strength=.6 * g)
        else:
            u = (i + 1) / n
            step = [.35, .5, .65, .8, .9, 1., .85, 1.][i % 8]
            orb(out, k, cx, cy, s['core'] * (.45 + .45 * step), pal, strength=.55 + .45 * step)
            # the halo ring travels out and fades, twice over the loop
            for q in range(2):
                ph = (t * 2 + q * .5) % 1.
                ring(out, k, cx, cy, s['shell'] * (.95 + .5 * ph), 2.2, pal[0], strength=.85 * (1 - ph))
            s['material'](out, k, cx, cy, s, t, i, pal)
        if s['world'] != 'space':
            added = np.abs(out.astype(int) - pre.astype(int)).max(-1) > 0
            cl = rig.clamp_pink(out)
            out[added] = cl[added]
        return out

    def sequence(self):
        s = self.s
        L = MINE_LAYOUT
        res = []
        for i in range(L['idle']):
            t = i / L['idle']
            rock = s.get('rock', 6.) * math.sin(2 * math.pi * t)
            spin = s['sym'] * t
            res.append(('idle', i, L['idle'], self.frame('dormant', rock, spin, t, 'idle', i, L['idle']), None, L['idle_ticks']))
        for i in range(L['arm']):
            t = i / L['arm']
            rock = 2.5 * math.sin(2 * math.pi * 2 * t)
            spin = s['sym'] * t * 2
            res.append(('arm', i, L['arm'], self.frame('waking', rock, spin, t, 'arm', i, L['arm']), None, L['arm_ticks']))
        return res


def mat_sparks(out, k, cx, cy, s, t, i, pal):
    spark(out, k, cx, cy, 6, s['shell'] * .9, pal[2], seed=40 + i, strength=.8, spread=360)


def mat_arcs(out, k, cx, cy, s, t, i, pal):
    for q in range(2):
        a = math.radians(i * 77 + q * 180)
        R = s['shell'] * 1.15
        bolt(out, k, cx + math.cos(a) * s['core'], cy + math.sin(a) * s['core'], cx + math.cos(a) * R, cy + math.sin(a) * R,
             pal[2], seed=i * 5 + q, strength=.9, jag=5)


def mat_shards(out, k, cx, cy, s, t, i, pal):
    for q in range(5):
        a = q * 72 + i * 15
        r = s['shell'] * (1.25 - .35 * ((i % 4) / 4))
        shard(out, k, cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * r, 6, a + 180, pal[1], pal[2], .9)


def mat_embers(out, k, cx, cy, s, t, i, pal):
    for q in range(6):
        a = q * 60 + i * 23
        r = s['shell'] * (1.0 + .3 * ((i + q) % 3) / 3)
        orb(out, k, cx + math.cos(math.radians(a)) * r, cy + math.sin(math.radians(a)) * r - 4 * (i % 3), 2., pal, .9)


def review(spec, rnd=1):
    """Mine review: the same files as anim.review (r1_0.gif, r1_1.png)."""
    m = Mine(spec)
    seq = m.sequence()
    return seq
