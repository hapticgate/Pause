#!/usr/bin/env python3
"""Spire (World 8, the tower) elite deaths and attack cues. MACHINES: bronze bells, boilers, canvas, copper cable, iron. No screams.

Elite deaths (EnemyDeath/spire_elite_<name>_0..2.wav, 1.0-1.5 s):
  carillon     a huge cracked bronze bell crashing: inharmonic beating decay (detuned partial pairs, noise-modulated, never a clean ring), girders, brass
  steam_kettle a boiler rupture: heavy steel thump, pressure hiss, rivets popping
  gale_vane    canvas tearing and snapping, a mast splintering, a gust, a light thump
  arc_rigger   a capacitor discharge: rough electrical sizzle (grain crackle, no zap tone), ceramic / glass shatter, a cable whip
  rivet_press  a massive iron collapse: piston slam, rivet stutter, steel plates
Attack cues (Attack/Spire/<cue>_0..2.wav): blast (bell toll), jet (hiss + boiler thump), wave (rising wind + canvas snap), arc (coil charge then sizzle),
strike (iron thud + riveting stutter).

Noise, impacts, damped inharmonic modes and grains only: no sustained pure tone, no sweeps, no chirps. Mono 44.1 kHz 16-bit, deterministic seeds
(crc32 of the name + variant). Loudness is the A-weighted loudest 50 ms (elites -14 dB, attacks -15 dB). Build: python3 build_spire_sounds.py
"""
from __future__ import annotations
import itertools, zlib, sys
from pathlib import Path
import numpy as np
import build_verdant_ember_sounds as b

ROOT = Path(__file__).resolve().parent
RES = ROOT.parent / 'Resources' / 'Audio'
RATE = b.RATE
REVIEW = Path('/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/reviews/spire-elites-wire')
N = b.add_noise
T = lambda x, rng, at, w=1.0, deep=True: b.add_thump(x, rng, at, w, deep)


def grains(x, rng, start, end, count, lo, hi, amp, dur=(.003, .010), skew=1.0):
    for _ in range(count):
        at = start + (end - start) * rng.uniform() ** skew
        d = rng.uniform(*dur)
        N(x, rng, at, d, lo * rng.uniform(.8, 1.25), hi * rng.uniform(.8, 1.2), amp * rng.uniform(.3, 1.2), d * .4, .0025)


def modes(x, rng, at, base, amp, ratios, decays, jitter=.05, beat=0.0, length=1.0):
    """Damped inharmonic partials (optionally detuned pairs that beat). Noise-modulated so it never rings like a pure tone."""
    s = round(at * RATE); n = min(round(length * RATE), len(x) - s)
    if n <= 0: return
    t = np.arange(n) / RATE
    y = np.zeros(n)
    for i, (r, d) in enumerate(zip(ratios, decays)):
        f = base * r * rng.uniform(1 - jitter, 1 + jitter)
        for k, df in enumerate((0.0, beat * rng.uniform(.7, 1.4)) if beat else (0.0,)):
            y += np.sin(2 * np.pi * (f + df) * t + rng.uniform(0, 6.28)) * np.exp(-t / d) / (1 + .12 * i) * (1 if k == 0 else .8)
    y *= .6 + .4 * b.shaped_noise(rng, n, 4, 90)                  # slow random amplitude: breaks any steady ring
    y *= np.minimum(t / .004, 1) ** 2
    x[s:s + n] += amp * y


def swell(n, rise, hold, fall, power=1.0):
    t = np.arange(n) / RATE
    up = np.clip(t / max(rise, 1e-4), 0, 1) ** power
    dn = np.clip((t[-1] - t) / max(fall, 1e-4), 0, 1) if fall else 1
    return up * np.minimum(dn, 1)


def band_noise(x, rng, at, dur, lo, hi, amp, env):
    s = round(at * RATE); n = min(round(dur * RATE), len(x) - s)
    if n <= 0: return
    y = b.shaped_noise(rng, n, lo, hi)
    e = env(n)
    x[s:s + n] += amp * y * e


def rumble(x, rng, at, dur, lo, hi, amp, decay):
    N(x, rng, at, dur, lo, hi, amp, decay, .006)


def bell(x, rng, at, base, amp, v, length, dark=1.0):
    ratios = [.58, 1.0, 1.19, 1.56, 2.07, 2.52, 3.13, 3.76, 4.4]
    decays = [d * dark for d in (.7, 1.0, .75, .6, .45, .32, .24, .18, .14)]
    modes(x, rng, at, base, amp, ratios, decays, jitter=.035, beat=2.2 + 1.1 * v, length=length)


def finish(x, rng, room, cutoff, low, a50, peak_limit=-1.5, fade=.04, atk=.004):
    x = b.short_room(x, rng, room, .06)
    x = b.fft_filter(x, low, cutoff)
    n = len(x); i = np.arange(n)
    edge = np.sin(np.minimum(i / (RATE * atk), 1) * np.pi / 2) ** 2 * np.sin(np.minimum(i[::-1] / (RATE * fade), 1) * np.pi / 2) ** 2
    x = (x - np.mean(x)) * edge
    g = 1.0
    for _ in range(40):
        y = np.sign(x) * np.abs(x) ** g
        y = y * 10 ** ((a50 - b.short_a_level(y)) / 20)
        if 20 * np.log10(np.max(np.abs(y))) <= peak_limit: break
        g -= .03
    if 20 * np.log10(np.max(np.abs(y))) > peak_limit:
        raise ValueError('cannot hold peak')
    return y


# ---------------------------------------------------------------- elite deaths
def death_carillon(rng, v):
    x = np.zeros(round(1.40 * RATE)); base = (236, 214, 258)[v]
    N(x, rng, 0, .06, 250, 3200, .8, .015, .003); T(x, rng, .002, 1.3)                      # the crack and the hit
    bell(x, rng, .004, base, .55, v, 1.35)                                                   # the great bell, cracked: beating inharmonic partials
    bell(x, rng, .09 + .03 * v, base * 1.42, .22, v, 1.0, .7)                                # a second, smaller bell tumbling
    N(x, rng, .01, .9, 120, 1500, .4, .3, .004)                                               # bronze body (noise bed breaks any ring)
    for k in range(5):                                                                        # girders clanging down
        at = .12 + .14 * k + rng.uniform(0, .04)
        b.add_modal(x, rng, at, .14 * (1 - k * .12), (240, 310, 280)[v] * rng.uniform(.8, 1.3))
        N(x, rng, at, .05, 200, 1800, .1, .02, .003)
    grains(x, rng, .15, .9, 26, 500, 2600, .06, skew=.8)                                      # brass bits
    rumble(x, rng, .0, 1.1, 35, 260, .4, .36)
    return finish(x, rng, .20, 3300, 28, -13.6)


def death_steam_kettle(rng, v):
    x = np.zeros(round(1.30 * RATE))
    T(x, rng, .002, 1.5); T(x, rng, .06 + .02 * v, .8)                                         # the boiler lets go
    N(x, rng, 0, .09, 200, 2800, .8, .02, .003)
    N(x, rng, .02, .34, 70, 800, .55, .09, .005)                                              # steel body
    b.add_modal(x, rng, .02, .2, 190 + 15 * v); b.add_modal(x, rng, .05, .12, 270)
    def hiss(n): t = np.arange(n) / RATE; return np.clip(t / .05, 0, 1) * np.exp(-t / .5) * (.8 + .2 * np.sin(2 * np.pi * (7 + v) * t))
    band_noise(x, rng, .03, 1.1, 900, 3300, .26, hiss)                                         # pressure hiss
    band_noise(x, rng, .03, 1.0, 250, 1100, .22, hiss)
    for k in range(9 + v):                                                                     # rivets popping off
        at = .1 + rng.uniform(0, .75) ** 1.2
        N(x, rng, at, .012, 500, 2600, .3, .004, .002); b.add_modal(x, rng, at, .05, rng.uniform(380, 640))
    rumble(x, rng, 0, .9, 30, 240, .4, .3)
    return finish(x, rng, .16, 3200, 28, -14.0)


def death_gale_vane(rng, v):
    x = np.zeros(round(1.20 * RATE))
    T(x, rng, .003, .8)                                                                        # light hull thump
    def gust(n): t = np.arange(n) / RATE; return np.sin(np.pi * np.clip(t / (n / RATE), 0, 1) ** 1.3) ** 1.5
    band_noise(x, rng, .02, 1.1, 90, 1100, .5, gust)                                          # wind rushing through
    band_noise(x, rng, .10, .9, 300, 1600, .12, gust)
    for k in range(3 + v % 2):                                                                 # canvas snaps and tears
        at = .02 + k * .13 + rng.uniform(0, .05)
        N(x, rng, at, .035, 500, 3000, .8, .008, .002)
        grains(x, rng, at, at + .22, 34, 700, 3200, .28, dur=(.0015, .005), skew=1.3)
    grains(x, rng, .08, .95, 30 + 4 * v, 250, 1700, .24, dur=(.004, .016), skew=.9)             # the mast splintering
    for k in range(3):
        at = .05 + .2 * k + rng.uniform(0, .05)
        N(x, rng, at, .05, 200, 900, .45, .015, .003)
    rumble(x, rng, .0, .7, 40, 300, .3, .25)
    band_noise(x, rng, .0, 1.2, 500, 3200, .09, lambda n: np.exp(-np.arange(n) / RATE / .6))   # airy floor: keeps the spectrum from sloping into one 1 kHz line
    return finish(x, rng, .15, 3300, 28, -14.2, fade=.08)


def death_arc_rigger(rng, v):
    x = np.zeros(round(1.10 * RATE))
    T(x, rng, .002, 1.3)                                                                       # the capacitor goes
    N(x, rng, 0, .05, 500, 3800, 1.0, .01, .0025)
    grains(x, rng, .004, .55, 90 + 10 * v, 500, 3200, .45, dur=(.0015, .005), skew=1.6)       # rough sizzle, dense then thinning
    N(x, rng, .01, .4, 90, 1000, .35, .1, .004)
    for k in range(3):                                                                         # insulators shatter
        at = .08 + .12 * k + rng.uniform(0, .04)
        grains(x, rng, at, at + .12, 22, 1200, 3800, .24, dur=(.002, .006))
        b.add_modal(x, rng, at, .05, rng.uniform(420, 720))
    def whip(n): t = np.arange(n) / RATE; return np.sin(np.pi * np.clip(t / .3, 0, 1)) ** 2 * (t < .3)
    band_noise(x, rng, .5 + .05 * v, .3, 250, 2400, .38, whip)                                  # the cable whips
    N(x, rng, .8 + .02 * v, .02, 500, 2800, .5, .005, .002)                                    # its crack
    rumble(x, rng, 0, .9, 30, 260, .4, .3)
    return finish(x, rng, .14, 3300, 28, -14.0)


def death_rivet_press(rng, v):
    x = np.zeros(round(1.45 * RATE))
    T(x, rng, .002, 1.7); N(x, rng, 0, .09, 150, 2200, .8, .02, .003)                         # the collapse
    rumble(x, rng, 0, 1.2, 28, 220, .65, .4)
    N(x, rng, .02, .5, 60, 700, .5, .13, .005)
    T(x, rng, .30 + .03 * v, 1.9)                                                              # piston slam
    N(x, rng, .30 + .03 * v, .07, 120, 1500, .7, .02, .003)
    b.add_modal(x, rng, .03, .2, 150 + 20 * v); b.add_modal(x, rng, .32, .2, 210)
    t = .62 + .02 * v; gap = .09
    for k in range(11):                                                                        # the rivet stutter, accelerating
        N(x, rng, t, .015, 450, 2400, .42, .005, .002); b.add_modal(x, rng, t, .07, rng.uniform(300, 520))
        t += gap; gap *= .88
    grains(x, rng, .1, 1.2, 28, 500, 2800, .12, skew=.7)                                       # steel plates settling
    return finish(x, rng, .22, 2800, 26, -13.8)


# ---------------------------------------------------------------- attack cues
def cue_blast(rng, v):
    x = np.zeros(round(1.40 * RATE)); base = (200, 182, 222)[v]
    N(x, rng, 0, .05, 200, 2600, .6, .012, .003); T(x, rng, .002, 1.2)
    bell(x, rng, .004, base, .6, v, 1.35)
    N(x, rng, .01, .9, 120, 1400, .4, .3, .004)
    rumble(x, rng, 0, .9, 35, 220, .3, .3)
    return finish(x, rng, .2, 2800, 28, -15.0, fade=.12)


def cue_jet(rng, v):
    x = np.zeros(round((.85, .80, .90)[v] * RATE)); dur = len(x) / RATE
    T(x, rng, .004, 1.2); N(x, rng, 0, .12, 60, 600, .5, .05, .005)                           # boiler thump
    def env(n): t = np.arange(n) / RATE; return np.clip(t / .06, 0, 1) * np.clip((dur - .03 - t) / .22, 0, 1) * (.85 + .15 * np.sin(2 * np.pi * (9 + 2 * v) * t))
    band_noise(x, rng, .02, dur - .03, 800, 3200, .3, env)
    band_noise(x, rng, .02, dur - .03, 250, 1100, .3, env)
    return finish(x, rng, .08, 3200, 28, -15.0, fade=.1)


def cue_wave(rng, v):
    x = np.zeros(round(1.05 * RATE))
    def rise(n): t = np.arange(n) / RATE; return np.clip(t / .7, 0, 1) ** 1.7 * np.clip((1.0 - t) / .1, 0, 1)
    band_noise(x, rng, 0, 1.0, 90, 800, .5, rise)
    band_noise(x, rng, .1, .9, 350, 2000, .3, lambda n: rise(n + 0) * (.7 + .3 * np.sin(2 * np.pi * (5 + v) * np.arange(n) / RATE)))
    band_noise(x, rng, 0, 1.0, 500, 3000, .08, rise)                                           # airy floor (flat spectrum, no 1 kHz line)
    at = .72 + .02 * v
    N(x, rng, at, .03, 600, 3000, .9, .007, .002)                                             # canvas snap
    grains(x, rng, at, at + .15, 24, 600, 3000, .3, dur=(.0015, .005), skew=1.5)
    T(x, rng, at, .5)
    return finish(x, rng, .1, 3000, 40, -15.0, fade=.12)


def cue_arc(rng, v):
    x = np.zeros(round(1.15 * RATE))
    ch = .55
    def charge(n): t = np.arange(n) / RATE; return (t / ch) ** 2 * (.8 + .2 * np.sin(2 * np.pi * (31 + 8 * v) * t))
    band_noise(x, rng, 0, ch, 120, 1100, .28, charge)                                          # coil charging, rough not tonal
    grains(x, rng, .1, ch, 40, 600, 2400, .15, skew=.4)
    at = ch + .01
    T(x, rng, at, 1.0); N(x, rng, at, .05, 500, 3600, .9, .01, .003)
    grains(x, rng, at, at + .5, 80 + 8 * v, 500, 3200, .4, dur=(.0015, .005), skew=1.6)       # rough sizzle
    N(x, rng, at, .3, 90, 900, .3, .1, .004)
    return finish(x, rng, .1, 3200, 35, -15.0, fade=.08)


def cue_strike(rng, v):
    x = np.zeros(round((.80, .75, .84)[v] * RATE))
    T(x, rng, .002, 1.6); N(x, rng, 0, .07, 120, 1600, .8, .02, .003)
    b.add_modal(x, rng, .005, .18, 160 + 18 * v); N(x, rng, .01, .3, 60, 600, .4, .09, .004)
    t = .22; gap = .075
    for k in range(7):
        N(x, rng, t, .014, 450, 2400, .4, .005, .002); b.add_modal(x, rng, t, .07, rng.uniform(300, 520)); t += gap; gap *= .88
    rumble(x, rng, 0, .5, 30, 220, .5, .2)
    return finish(x, rng, .12, 2800, 30, -15.0, fade=.1)


ELITES = {'carillon': death_carillon, 'steam_kettle': death_steam_kettle, 'gale_vane': death_gale_vane,
          'arc_rigger': death_arc_rigger, 'rivet_press': death_rivet_press}
CUES = {'blast': cue_blast, 'jet': cue_jet, 'wave': cue_wave, 'arc': cue_arc, 'strike': cue_strike}


def seed(name, v): return np.random.default_rng(zlib.crc32(('spire_' + name).encode()) + 7919 * v + 818181)


def tonal_unity(x):
    """The same autocorrelation test StormSoundTest.Beepy runs on the imported clip (longest run of periodic 20 ms windows, ms)."""
    size = hop = 882; run = best = 0
    e = [float(np.sum(x[i:i + size] ** 2)) for i in range(0, len(x) - size + 1, hop)]
    pk = max(e)
    for k, i in enumerate(range(0, len(x) - size + 1, hop)):
        if e[k] < pk * 1e-3: run = 0; continue
        w = x[i:i + size]; r0 = e[k]
        r = max(float(np.dot(w[:size - lag], w[lag:])) for lag in range(20, 400, 3))
        if r / r0 > .85: run += 1; best = max(best, run)
        else: run = 0
    return best * hop / RATE * 1000


def measure(x):
    f = np.fft.rfftfreq(len(x), 1 / RATE); p = np.abs(np.fft.rfft(x)) ** 2
    return dict(dur=len(x) / RATE, peak=20 * np.log10(np.abs(x).max()), a50=b.short_a_level(x), cen=float((p * f).sum() / p.sum()),
                hf=float(p[f > 4000].sum() / p.sum() * 100), tonal=tonal_unity(x))


def main():
    jobs = [('EnemyDeath', f'spire_elite_{k}', fn, True) for k, fn in ELITES.items()] + [(f'Attack/Spire', k, fn, False) for k, fn in CUES.items()]
    print(f"{'file':34} {'s':>5} {'peak':>6} {'A50':>6} {'cent':>5} {'>4k%':>5} {'tonalU':>6} xcorr")
    fails = []; gen = {}; notes = []
    for folder, name, fn, elite in jobs:
        xs = []
        for v in range(3):
            x = fn(seed(name, v), v)
            b.write_wav(RES / folder / f'{name}_{v}.wav', x)
            xs.append(b.read_wav(RES / folder / f'{name}_{v}.wav'))
        corr = max(b.max_xcorr(xs[i], xs[j]) for i, j in itertools.combinations(range(3), 2))
        gen[name] = xs
        lens = [len(z) for z in xs]
        for v, x in enumerate(xs):
            m = measure(x)
            tgt = -14.0 if elite else -15.0
            lo, hi = (1.0, 1.5) if elite else (.35, 1.4)
            ok = (abs(m['a50'] - tgt) <= 1.5 and m['cen'] < 1800 and m['hf'] < 12 and m['tonal'] <= 100 and lo <= m['dur'] <= hi
                  and corr < .6 and max(lens) <= 1.2 * min(lens) + 1 and m['peak'] < -1)
            if not ok: fails.append(f'{name}_{v}')
            line = f"{name + '_' + str(v):34} {m['dur']:5.2f} {m['peak']:6.1f} {m['a50']:6.1f} {m['cen']:5.0f} {m['hf']:5.1f} {m['tonal']:6.0f} {corr:.2f}" + ('' if ok else '  <-- FAIL')
            print(line); notes.append(f"| {name}_{v} | {m['dur']:.2f} | {m['peak']:.1f} | {m['a50']:.1f} | {m['cen']:.0f} | {m['hf']:.1f} | {m['tonal']:.0f} | {corr:.2f} |")
    if fails: raise SystemExit('FAIL: ' + ', '.join(fails))
    REVIEW.mkdir(parents=True, exist_ok=True)
    gap = np.zeros(round(1.0 * RATE)); parts = []
    for name in gen:
        parts += [gen[name][0], gap]
    b.write_wav(REVIEW / 'spire_audition.wav', np.concatenate(parts[:-1]))
    (ROOT / 'sound_notes_spire.md').write_text('\n'.join(['# Spire sounds', '',
        'Rebuild: python3 build_spire_sounds.py (NumPy + build_verdant_ember_sounds). Mono 44.1 kHz 16-bit, deterministic.', '',
        'Elite deaths are machines (no screams); attack cues blast/jet/wave/arc/strike under Attack/Spire. Backdrop/ambient/music are the user\'s and are not authored here.', '',
        'Audition order (variant 0): ' + ', '.join(gen) + ' (1 s silences) at reviews/spire-elites-wire/spire_audition.wav.', '',
        '| clip | s | peak dBFS | A50 dB | centroid Hz | >4 kHz % | tonal ms (Unity autocorr) | max xcorr |', '|---|---:|---:|---:|---:|---:|---:|---:|'] + notes +
        ['', 'Ear-tune first: carillon death + blast (is the bell a bell, or a muddy clang?), steam_kettle hiss (hiss vs rain), arc / arc_rigger sizzle (crackle vs static), wave (wind vs surf).', '']))
    print('PASS')


if __name__ == '__main__':
    main()
