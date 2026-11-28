#!/usr/bin/env python3
"""Enemy anim renderer (elites, bigs, rail mines) on the boss part-rig (Bosses/src~/anim/rig.py, unchanged).

    python3 anim.py <spec> --review       SP/pl/out2/anim_<world>_<name>/r<round>_0.gif + r<round>_1.png

A spec (specs.py) gives: the source cell (+ its lights cell), the parts, the idle oscillators, the attack (wind / strike),
the flames (bells: auto-found or listed, which part they ride), FX per phase, the glow pulse, and the layout.
Frame order: idle 0..I-1 | tell 0..T-1 | fire 0..F-1 | recoil 0..R-1 [| hit]  (mines: idle | arm).
"""
import argparse, math, os, sys
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'Bosses', 'src~', 'anim'))
sys.path.insert(0, HERE)
import rig
from rig import compose
import flames as FL

OUT2 = os.path.normpath(os.path.join(HERE, '..', 'out2'))
REST = (0., 0., 0., 1., 1.)

WORLDS = ['space', 'frost', 'verdant', 'ember', 'tide', 'storm', 'desert']
CUE_HUE = [318, 195, 135, 32, 188, 258, 45]
CUE_SAT = [.70, .45, .60, .85, .45, .38, .33]


def hsv(h, s, v):
    import colorsys
    return tuple(int(round(c * 255)) for c in colorsys.hsv_to_rgb(h / 360., s, v))


def cue_pal(world):
    """(outer, mid, core) of the world's hostile cue (WorldCue.Body -> Core): pink only in Space."""
    w = WORLDS.index(world)
    body = hsv(CUE_HUE[w], min(1., CUE_SAT[w] + .15), 1.)
    mid = tuple(int(b + (255 - b) * .35) for b in body)
    core = tuple(int(b + (255 - b) * .8) for b in body)
    return body, mid, core


# ---- poses -----------------------------------------------------------------------------------------------

def P(rot=0., dx=0., dy=0., sx=1., sy=1.):
    return (rot, dx, dy, sx, sy)


def scale(p, s):
    return {k: (v[0] * s, v[1] * s, v[2] * s, 1 + (v[3] - 1) * s, 1 + (v[4] - 1) * s) for k, v in p.items()}


def add(a, b):
    out = {}
    for k in set(a) | set(b):
        x = a.get(k, REST); y = b.get(k, REST)
        out[k] = (x[0] + y[0], x[1] + y[1], x[2] + y[2], x[3] * y[3], x[4] * y[4])
    return out


def mix(a, b, t):
    return {k: tuple(x + (y - x) * t for x, y in zip(a.get(k, REST), b.get(k, REST))) for k in set(a) | set(b)}


def ease(t):
    return t * t * (3 - 2 * t)


def idle_pose(osc, t):
    """osc: {part: [(comp, amp, phase[, cycles])]} -> pose at loop phase t (seamless)."""
    pose = {}
    for part, terms in osc.items():
        v = list(REST)
        for term in terms:
            comp, amp, ph = term[:3]
            fq = term[3] if len(term) > 3 else 1
            if comp == 5:      # a spin: amp degrees per loop, linear (seamless when amp is a multiple of the part's symmetry)
                v[0] += amp * fq * t
                continue
            v[comp] += amp * math.sin(2 * math.pi * fq * t + ph)
        pose[part] = tuple(v)
    return pose


def attack_seq(wind, strike, tremble, nt, nf, nr):
    """-> [(phase, i, n, pose)] tell (eased to wind, the last 2 trembling), fire (strike decaying toward a hold),
    recoil (hold -> rest, a small overshoot)."""
    seq = []
    for i in range(nt):
        t = (i + 1) / nt
        p = scale(wind, ease(t))
        if tremble and i >= nt - 2:
            p = add(p, scale(tremble, 1 if i % 2 == 0 else -1))
        seq.append(('tell', i, nt, p))
    hold = mix(strike, wind, .45)
    for i in range(nf):
        t = i / max(1, nf - 1)
        seq.append(('fire', i, nf, mix(strike, hold, 1 - (1 - t) ** 2)))
    for i in range(nr):
        t = (i + 1) / nr
        k = 1 - ease(min(1, t * 1.25))
        k = k - .15 * math.sin(math.pi * t) * (t > .5)
        seq.append(('recoil', i, nr, scale(hold, k)))
    return seq


# ---- the renderer ---------------------------------------------------------------------------------------------

class Anim:
    def __init__(self, spec):
        self.s = spec
        src = spec['src']
        self.pad = spec.get('pad', 0)
        self.rig = rig.Rig(Image.fromarray(src), spec['parts'], base=spec.get('base', src.shape[0]),
                           maw_dark=spec.get('maw_dark', (18, 10, 12)), pad=self.pad,
                           body_shadow=spec.get('body_shadow', .5))
        self.k = self.rig.k
        # each flame rides the part its bell is drawn on (the hull pixels just above its root), so engine and flame move together
        for n in spec.get('flames', []):
            if 'part' in n:
                continue
            x = int(n['x'] * self.k + self.pad)
            for dy in range(2, 14):
                y = int(n['y'] * self.k + self.pad) - dy
                hit = [p.name for p in self.rig.parts if 0 <= y < self.rig.size and p.mask[y, max(0, x - 2):x + 3].any()]
                if hit:
                    n['part'] = hit[0]
                    break
        self.lrig = None
        if spec.get('lights') is not None:
            import copy
            parts = copy.deepcopy(spec['parts'])
            for p in parts:
                p.fill = 'clear'
            self.lrig = rig.Rig(Image.fromarray(spec['lights']), parts, base=spec.get('base', src.shape[0]), pad=self.pad,
                                body_shadow=0., fill_reach=0)
            # the lights rig cuts its OWN pixels; the parts' masks must match the hull's (a light pixel belongs to the part its hull pixel does)
            for p, q in zip(self.lrig.parts, self.rig.parts):
                lm = q.mask & (self.lrig.src[..., 3] > 0)
                p.mask = lm
                layer = np.zeros_like(self.lrig.src); layer[lm] = self.lrig.src[lm]
                p.up = rig.upscale(layer)
            claimed = np.zeros(self.lrig.src.shape[:2], bool)
            for q in self.rig.parts:
                claimed |= q.mask
            core = self.lrig.src.copy(); core[claimed] = 0
            self.lrig.core = core
            self.lrig.fill_body = np.zeros_like(core)

    def part_xform(self, name, pose, pt):
        """Where base-px point pt on part `name` lands (cell px) under pose (parent chain, as the rig does)."""
        r = self.rig
        k = self.k; P_ = self.pad
        x = np.array([pt[0] * k + P_, pt[1] * k + P_], float)
        chain = r.world_xform(name, pose)
        for p in reversed(chain):
            v = pose.get(p.name, REST)
            rot, dx, dy = v[0], v[1], v[2]
            sx, sy = v[3], v[4]
            piv = np.array(p.piv)
            d = x - piv
            d = np.array([d[0] * sx, d[1] * sy])
            a = math.radians(rot)
            d = np.array([math.cos(a) * d[0] - math.sin(a) * d[1], math.sin(a) * d[0] + math.cos(a) * d[1]])
            x = piv + d + np.array([dx, dy]) * k
        return x

    def frame(self, pose, t, fi, phase='idle', pi=0, pn=1):
        s = self.s
        k = self.k; P_ = self.pad
        size = self.rig.size
        body = self.rig.render(pose, fx=None, maw=s.get('maw_fn', lambda *a: None)(phase, pi, pn))
        under = np.zeros((size, size, 4), np.uint8)
        over = np.zeros((size, size, 4), np.uint8)
        # flames: under the hull (their roots tuck into the bells)
        fs = s.get('flame_strength', {}).get(phase)
        st = fs(pi, pn) if callable(fs) else (fs if fs is not None else 1.)
        for j, n in enumerate(s.get('flames', [])):
            x, y = n['x'], n['y']
            if n.get('part'):
                x, y = self.part_xform(n['part'], pose, (x, y))
            else:
                x, y = x * k + P_, y * k + P_
            nn = dict(n, x=x, y=y, w=n['w'] * k, len=n['len'] * k)
            lay = FL.draw(under, nn, s['ramp'], t, fi, strength=st * n.get('k', 1.), grain=s.get('grain', 2), seed=j * 11 + 3,
                          wobble=n.get('wobble', 1.), dir_=n.get('dir_', (0., 1.)))
            under = compose(under, lay)
        out = compose(under, body)
        lights = None
        if self.lrig is not None:
            lights = self.lrig.render(pose)
            lights[(lights[..., :3].max(-1) < 4)] = 0
            g = s.get('glow_fn')
            if g:
                m = g(phase, t, pi, pn)
                lights = lights.astype(np.float32); lights[..., 3] *= m
                lights = np.clip(lights, 0, 255).astype(np.uint8)
        pre = out.copy()      # the approved body as posed: the pink clamp never touches it (Tide's coral is approved art)
        em = s.get('emissive')
        if em is not None:
            out = emissive(out, em, s['glow_fn'](phase, t, pi, pn))
        mp = s.get('muzzle_parts')
        if mp:
            s['_mz'] = [((self.part_xform(p, pose, m) - P_) / k) if p else m for p, m in zip(mp, s['muzzles'])]
        fx = s.get('fx')
        if fx:
            v = out[P_:size - P_, P_:size - P_] if P_ else out
            r = fx(v, k, phase, t, pi, pn)
            if P_:
                out[P_:size - P_, P_:size - P_] = r
            else:
                out = r
        if s['world'] != 'space':
            added = np.abs(out.astype(int) - pre.astype(int)).max(-1) > 0
            cl = rig.clamp_pink(out)
            out[added] = cl[added]
            if lights is not None:
                lights = rig.clamp_pink(lights)
        return out, lights

    def sequence(self):
        """[(phase, i, n, frame rgba, lights rgba|None, ticks)] in atlas order."""
        s = self.s
        L = s['layout']
        res = []
        I = L['idle']
        for i in range(I):
            t = i / I
            pose = idle_pose(s['idle'], t)
            f, l = self.frame(pose, t, i, 'idle', i, I)
            res.append(('idle', i, I, f, l, L['idle_ticks']))
        if 'tell' in L:
            seq = attack_seq(s['wind'], s['strike'], s.get('tremble'), L['tell'], L['fire'], L['recoil'])
            base_t = 0.
            for n, (ph, i, cnt, p) in enumerate(seq):
                t = (n + 1) / len(seq)
                # the idle sway keeps breathing under the attack at a reduced amplitude
                pose = add(p, scale(idle_pose(s['idle'], t), .35))
                f, l = self.frame(pose, t, I + n, ph, i, cnt)
                tk = L['tell_ticks'] if ph == 'tell' else L['fire_ticks'][i] if ph == 'fire' else L['recoil_ticks'][i]
                res.append((ph, i, cnt, f, l, tk))
        if 'arm' in L:
            A = L['arm']
            for i in range(A):
                t = i / A
                pose = idle_pose(s.get('arm_osc', s['idle']), t)
                f, l = self.frame(pose, t, I + i, 'arm', i, A)
                res.append(('arm', i, A, f, l, L['arm_ticks']))
        if L.get('hit'):
            pose = add(s.get('flinch', {}), {})
            s.pop('_mz', None)
            f, l = self.frame(pose, 0., 99, 'hit', 0, 1)
            fl = f.astype(np.float32)
            fl[..., :3] = fl[..., :3] * .35 + 255 * .65
            res.append(('hit', 0, 1, fl.astype(np.uint8), l, 2))
        return res


def emissive(img, em, m):
    """The drawn glow (pixels in hue band em = (lo, hi, smin, vmin)) brightened / dimmed by m in hard steps (no lights strip)."""
    import colorsys
    a = img.astype(np.float32) / 255.
    mxv = a[..., :3].max(-1); mnv = a[..., :3].min(-1); d = mxv - mnv + 1e-6
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    h = np.where(mxv == r, ((g - b) / d) % 6, np.where(mxv == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    sat = d / np.maximum(mxv, 1e-6)
    lo, hi, smin, vmin = em
    inb = (h >= lo) & (h <= hi) if lo <= hi else (h >= lo) | (h <= hi)
    msk = inb & (sat > smin) & (mxv > vmin) & (img[..., 3] > 0)
    m = round(m * 8) / 8.
    out = img.copy().astype(np.float32)
    if m >= 1:
        out[msk, :3] = out[msk, :3] + (255 - out[msk, :3]) * min(.6, (m - 1) * .8)
    else:
        out[msk, :3] *= m
    return np.clip(out, 0, 255).astype(np.uint8)


# ---- review ---------------------------------------------------------------------------------------------------

BG = (22, 20, 34)


def additive(f, l):
    a = f.astype(np.float32)
    if l is not None:
        la = l[..., 3:4].astype(np.float32) / 255.
        a[..., :3] = np.minimum(255, a[..., :3] + l[..., :3] * la)
    return a.astype(np.uint8)


def on_bg(f, l, z=2):
    im = Image.fromarray(additive(f, l))
    b = Image.new('RGBA', im.size, BG + (255,)); b.alpha_composite(im)
    return b.resize((im.width * z, im.height * z), Image.NEAREST)


def review(spec, name, rnd=1, z=2, show=None):
    an = spec.get('_renderer', Anim)(spec)
    seq = an.sequence()
    d = os.path.join(OUT2, f"anim_{spec['world']}_{name}")
    os.makedirs(d, exist_ok=True)
    by = {}
    for ph, i, n, f, l, tk in seq:
        by.setdefault(ph, []).append((f, l, tk))
    clip = []
    order = spec.get('showcase', ['idle', 'idle', 'tell', 'fire', 'recoil', 'idle', 'hit', 'idle'])
    for ph in order:
        clip += by.get(ph, [])
    frames = [on_bg(f, l, z).convert('RGB').convert('P', palette=Image.ADAPTIVE, colors=255) for f, l, tk in clip]
    gif = os.path.join(d, f'r{rnd}_0.gif')
    frames[0].save(gif, save_all=True, append_images=frames[1:], duration=[int(tk * 1000 / 24) for f, l, tk in clip],
                   loop=0, disposal=2)
    # the frame sheet: one row per phase, 1x, labelled
    from PIL import ImageDraw
    C = seq[0][3].shape[1]
    phases = [p for p in ['idle', 'tell', 'fire', 'recoil', 'arm', 'hit'] if p in by]
    cols = max(len(by[p]) for p in phases)
    sheet = Image.new('RGB', (cols * C + 70, len(phases) * (C + 4)), (0, 0, 0))
    dr = ImageDraw.Draw(sheet)
    for j, p in enumerate(phases):
        dr.text((4, j * (C + 4) + 4), p, fill=(255, 255, 160))
        for i, (f, l, tk) in enumerate(by[p]):
            sheet.paste(on_bg(f, l, 1).convert('RGB'), (70 + i * C, j * (C + 4)))
    png = os.path.join(d, f'r{rnd}_1.png')
    sheet.save(png)
    return gif, png, seq
