#!/usr/bin/env python3
"""Build the Altitude Change ground-cannon cues (Resources/Audio/Altitude), played by AltitudeSfx.

The project's authored cues usually come from ElevenLabs sound effects; its quota was spent when these were made, so these
are procedural, in the same idiom as EnemyDeathSrc~ (filtered noise, pitch-dropping thumps, modal partials, a short dark
room), deterministic, mono 44.1 kHz 16-bit. An ElevenLabs take can replace any file one for one (same name, same level).

    boom_v1 .. v4     one cannon shot: low thump, crack, short tail (0.55-0.85 s). Fired several a second, so the tail is
                      short and dark and the crack carries the hit, not the sub.
    whistle_v1 .. v2  an incoming shell: a rising whistle over an air whoosh, ending at the top of its rise (impact follows)
    crump_v1 .. v3    a shell bursting near the camera: duller than the boom, a dirt/debris spray (0.45-0.55 s)
    denied_v1         the denied-climb hit: huge sub impact, crack, a long metal groan (1.4 s)
    klaxon_v1         three alarm-horn pulses (1.0 s), layered over denied_v1

Level, like the ultimates: the loudest A-weighted 50 ms window at the cue's target, the peak never above -1 dBFS (a bass-heavy
take stops at the peak cap and reads a little quieter on A50, as the ult detonates do). Leading silence < 3 ms, fades so a
cut never clicks.

    python3 build_altitude_sounds.py
"""
from __future__ import annotations

import wave
from pathlib import Path

import numpy as np
from scipy.signal import bilinear, butter, lfilter, sosfilt

ROOT = Path(__file__).resolve().parent
OUT = ROOT.parent / 'Resources' / 'Audio' / 'Altitude'
RATE = 44100
PEAK_CAP = 10 ** (-1 / 20)
WHISTLE_A50 = -19.0


def t_axis(n):
    return np.arange(n) / RATE


def band(x, lo, hi, order=2):
    nyq = RATE / 2
    lo = max(lo, 10) / nyq
    hi = min(hi, nyq * .95) / nyq
    return sosfilt(butter(order, [lo, hi], 'band', output='sos'), x)


def low(x, hz, order=2):
    return sosfilt(butter(order, hz / (RATE / 2), 'low', output='sos'), x)


def high(x, hz, order=2):
    return sosfilt(butter(order, hz / (RATE / 2), 'high', output='sos'), x)


def env(n, attack, tau, start=0):
    t = t_axis(n) - start
    e = np.where(t < 0, 0, np.minimum(1, np.maximum(t, 0) / max(attack, 1e-4)) * np.exp(-np.maximum(t, 0) / tau))
    return e


def thump(n, f0, f1, sweep, tau, attack=.002, start=0):
    t = np.maximum(t_axis(n) - start, 0)
    f = f1 + (f0 - f1) * np.exp(-t / sweep)
    ph = 2 * np.pi * np.cumsum(f) / RATE
    return np.sin(ph) * env(n, attack, tau, start)


def noise(rng, n):
    return rng.standard_normal(n)


def room(x, rng, tau, mix, lp=1800):
    """A short dark room: exponentially decaying lowpassed noise impulse."""
    m = int(tau * 5 * RATE)
    ir = low(noise(rng, m), lp) * np.exp(-t_axis(m) / tau)
    ir /= np.sqrt((ir ** 2).sum())
    wet = np.convolve(x, ir)[:len(x)]
    return x + wet * mix


def debris(n, rng, start, end, count, lo, hi, level):
    out = np.zeros(n)
    for _ in range(count):
        at = int(rng.uniform(start, end) * RATE)
        ln = int(rng.uniform(.004, .018) * RATE)
        if at + ln >= n:
            continue
        g = noise(rng, ln) * np.exp(-np.arange(ln) / (ln / 4)) * rng.uniform(.3, 1)
        out[at:at + ln] += g
    return band(out, lo, hi) * level


def fade(x, fin=.002, fout=.06):
    a = max(1, int(fin * RATE))
    b = max(1, int(fout * RATE))
    x = x.copy()
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b) ** 1.5
    return x


def a_weight():
    f1, f2, f3, f4, a1000 = 20.598997, 107.65265, 737.86223, 12194.217, 1.9997
    num = [(2 * np.pi * f4) ** 2 * 10 ** (a1000 / 20), 0, 0, 0, 0]
    den = np.polymul([1, 4 * np.pi * f4, (2 * np.pi * f4) ** 2], [1, 4 * np.pi * f1, (2 * np.pi * f1) ** 2])
    den = np.polymul(np.polymul(den, [1, 2 * np.pi * f3]), [1, 2 * np.pi * f2])
    return bilinear(num, den, RATE)


AW = a_weight()


def a50(x):
    y = lfilter(AW[0], AW[1], x)
    w = int(.05 * RATE)
    e = np.convolve(y * y, np.ones(w) / w, 'valid')
    return 10 * np.log10(e.max() + 1e-12)


def limit(x, ceiling, release=.06, look=.002):
    """A look-ahead peak limiter (instant attack over `look`, exponential release): the transient is held at the ceiling
    instead of the whole cue being turned down for it."""
    need = np.minimum(1, ceiling / np.maximum(np.abs(x), 1e-9))
    la = int(look * RATE)
    # the gain must already be down when the peak arrives: running minimum over the look-ahead window
    padded = np.concatenate([need, np.ones(la)])
    ahead = np.lib.stride_tricks.sliding_window_view(padded, la + 1).min(axis=1)[:len(x)]
    g = np.empty_like(ahead)
    k = np.exp(-1 / (release * RATE))
    cur = 1.0
    for i, a in enumerate(ahead):
        cur = a if a < cur else a + (cur - a) * k
        g[i] = cur
    return x * g


def level(x, target, max_limit_db=8.0):
    """Loudest A-weighted 50 ms at `target`, peak <= -1 dBFS; at most `max_limit_db` of peak limiting to get there (past that
    the cue just reads quieter, like the bass-heavy ult detonates)."""
    x = x / np.abs(x).max()
    g = 10 ** ((target - a50(x)) / 20)
    g = min(g, PEAK_CAP * 10 ** (max_limit_db / 20))
    x = limit(x * g, PEAK_CAP * .98)
    for _ in range(4):                         # the limiter moved A50 a little: settle it
        d = target - a50(x)
        if abs(d) < .2 or np.abs(x).max() >= PEAK_CAP * .97 and d > 0:
            break
        x = limit(x * 10 ** (d / 20), PEAK_CAP * .98)
    return x * min(1, PEAK_CAP / np.abs(x).max())


# ---- cues

def boom(v):
    rng = np.random.default_rng(1100 + v)
    dur = [.62, .78, .55, .85][v]
    n = int(dur * RATE)
    f0 = [130, 115, 150, 105][v]
    f1 = [56, 52, 62, 50][v]
    x = thump(n, f0, f1, .035, [.11, .14, .09, .16][v]) * 1.0
    x += thump(n, f0 * 2.1, f1 * 2, .02, .05) * .25
    crack = high(noise(rng, n), [1600, 1300, 2000, 1400][v]) * env(n, .0005, [.007, .009, .006, .010][v])
    x += crack * [.75, .65, .85, .7][v]
    x += band(noise(rng, n), 250, 2600) * env(n, .001, .035) * .8
    x += band(noise(rng, n), 110, 900) * env(n, .002, [.07, .09, .06, .10][v]) * .8
    x += low(noise(rng, n), 380) * env(n, .003, [.10, .13, .08, .15][v]) * .9
    x += band(noise(rng, n), 70, 700) * env(n, .02, [.16, .22, .13, .25][v], .03) * .22
    x = np.tanh(x * 1.6) / np.tanh(1.6)
    x = room(x, rng, .07, .25, 1400)
    return level(fade(x, .0015, .12), -15.0)


def whistle(v):
    rng = np.random.default_rng(1200 + v)
    dur = [.72, .66][v]
    n = int(dur * RATE)
    t = t_axis(n)
    u = t / dur
    f_lo, f_hi = [(620, 1650), (540, 1450)][v]
    f = f_lo * (f_hi / f_lo) ** (u ** 1.3)
    f *= 1 + .006 * np.sin(2 * np.pi * 7.5 * t)
    ph = 2 * np.pi * np.cumsum(f) / RATE
    tone = np.sin(ph) + .18 * np.sin(2 * ph) + .06 * np.sin(3 * ph)
    amp = .2 + .8 * u ** 1.7
    x = tone * amp * .55
    air = noise(rng, n)
    # an air whoosh whose band rises with the tone (filtered in short blocks)
    blk = 512
    whoosh = np.zeros(n)
    for i in range(0, n, blk):
        c = f[min(i, n - 1)]
        seg = band(air[max(0, i - 2048):i + blk], c * .6, c * 2.4)[-min(blk, n - i):]
        whoosh[i:i + len(seg)] = seg
    x += whoosh * (.15 + .85 * u ** 1.4) * .9
    x += low(noise(rng, n), 300) * u ** 2 * .25
    return level(fade(x, .008, .012), WHISTLE_A50)


def crump(v):
    rng = np.random.default_rng(1300 + v)
    dur = [.50, .45, .56][v]
    n = int(dur * RATE)
    x = thump(n, [95, 110, 85][v], [36, 40, 33][v], .03, [.09, .08, .11][v]) * .9
    x += low(noise(rng, n), 900) * env(n, .002, [.06, .05, .07][v]) * 1.1
    x += band(noise(rng, n), 120, 1400) * env(n, .004, [.12, .10, .14][v], .01) * .8
    x += band(noise(rng, n), 300, 2200) * env(n, .001, .03) * .6
    x += high(noise(rng, n), 900) * env(n, .001, .012) * .35
    x += debris(n, rng, .03, dur * .8, [26, 20, 32][v], 900, 4500, .5)
    x = np.tanh(x * 1.4) / np.tanh(1.4)
    x = room(x, rng, .06, .3, 1200)
    return level(fade(x, .0015, .1), -16.0)


def denied():
    rng = np.random.default_rng(1400)
    dur = 1.45
    n = int(dur * RATE)
    t = t_axis(n)
    x = thump(n, 90, 34, .06, .38) * .8
    x += thump(n, 170, 55, .03, .09) * .35
    x += high(noise(rng, n), 1200) * env(n, .0005, .012) * .8
    x += low(noise(rng, n), 450) * env(n, .003, .22) * 1.0
    x += band(noise(rng, n), 60, 900) * env(n, .03, .4, .04) * .35
    x += band(noise(rng, n), 150, 1800) * env(n, .002, .12) * .8
    # metal groan: inharmonic partials bending down, beating, swelling in after the hit
    groan = np.zeros(n)
    for hz, lv, beat in ((92, 1, .7), (139, .8, 1.3), (207, .6, 2.1), (281, .45, 1.7), (433, .25, 2.9)):
        fr = hz * (1 - .07 * np.minimum(t / 1.2, 1)) * (1 + .004 * np.sin(2 * np.pi * beat * t))
        groan += np.sin(2 * np.pi * np.cumsum(fr) / RATE + rng.uniform(0, 6.28)) * lv * (.75 + .25 * np.sin(2 * np.pi * beat * .5 * t))
    gen = np.clip((t - .08) / .25, 0, 1) * np.exp(-np.maximum(t - .33, 0) / .45)
    x += groan * gen * .32
    scrape = band(noise(rng, n), 500, 1500) * gen * (.6 + .4 * np.sin(2 * np.pi * 3.3 * t)) * .18
    x += scrape
    x = np.tanh(x * 1.4) / np.tanh(1.4)
    x = room(x, rng, .18, .45, 1100)
    return level(fade(x, .0015, .3), -14.0, 12.0)


def klaxon():
    rng = np.random.default_rng(1500)
    dur = 1.0
    n = int(dur * RATE)
    t = t_axis(n)
    x = np.zeros(n)
    on, period = .26, .33
    for k in range(3):
        s = k * period
        lt = t - s
        m = (lt >= 0) & (lt < on)
        g = np.where(m, np.minimum(1, np.maximum(lt, 0) / .012) * np.minimum(1, np.maximum(on - lt, 0) / .025), 0)
        f = 392 * (1 + .05 * np.minimum(np.maximum(lt, 0) / .05, 1))
        ph = 2 * np.pi * np.cumsum(f) / RATE
        tone = np.zeros(n)
        for h in range(1, 12):                      # band-limited buzzy horn: saw-ish, odd harmonics stronger
            tone += np.sin(h * ph) / h * (1.0 if h % 2 else .55)
        tone2 = np.sin(ph * 1.26) * .35             # a sour second horn a major third up
        x += (tone + tone2) * g
    x = low(x, 2600, 2)
    x = band(x, 200, 3500)
    x = np.tanh(x * 1.2)
    x = room(x, rng, .05, .2, 2500)
    return level(fade(x, .002, .04), -16.0)


def save(name, x):
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / name), 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())


def main():
    for v in range(4):
        save(f'boom_v{v + 1}.wav', boom(v))
    for v in range(2):
        save(f'whistle_v{v + 1}.wav', whistle(v))
    for v in range(3):
        save(f'crump_v{v + 1}.wav', crump(v))
    save('denied_v1.wav', denied())
    save('klaxon_v1.wav', klaxon())


if __name__ == '__main__':
    main()
