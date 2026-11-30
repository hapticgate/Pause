#!/usr/bin/env python3
"""Turn the PixelLab takes kept untouched in pixellab/ into the in-game Altitude cues (Resources/Audio/Altitude).
See README.md for which take became which file and the prompt each was made from.

    boom_v1..v4  the four cannon takes, one each (field gun, tank cannon, howitzer, distant artillery)
    crump_v1     the impact take;  crump_v2 / v3 derived from it (pitched down + darker / pitched up + leaner and shorter)
    rumble_v1    the barrage bed, made loopable: the take's tail is crossfaded (equal power) into its head

Same treatment as build_altitude_sounds.py (whose helpers it uses): mono 44.1 kHz 16-bit, leading silence trimmed to the
onset, a few-ms fade-in, a fade on the tail, loudest A-weighted 50 ms at the cue's target with the peak <= -1 dBFS. The
whistles, the denied hit and the klaxon stay procedural (build_altitude_sounds.py).

    python3 process_pixellab_takes.py      (after build_altitude_sounds.py, which it overwrites for these files)
"""
from __future__ import annotations

import wave
from pathlib import Path

import numpy as np
from scipy.signal import resample_poly

import build_altitude_sounds as b

ROOT = Path(__file__).resolve().parent
RAW = ROOT / 'pixellab'
RATE = b.RATE

# (take, file, crack): boom_v2 (the tank take, approved by ear) has a clear crack -- about 12% of its first 30 ms above 1.5 kHz
# -- and is left exactly as made; its siblings came out at about 1%, so each gets a crack shaped from its own onset (crack_to
# that share; the distant gun a little less) so rapid fire reads as one gun family.
BOOMS = [('boom_field', 'boom_v1', 11.0), ('boom_tank', 'boom_v2', None), ('boom_howitzer', 'boom_v3', 11.0),
         ('boom_distant', 'boom_v4', 8.0)]
WHISTLE_START, WHISTLE_HP = .17, 450.0
BOOM_A50, CRUMP_A50, RUMBLE_A50 = -16.0, -16.0, -21.0
ONSET_DB = -40.0          # the take starts where it first crosses this
TAIL_DB = -48.0           # and ends (before its fade) where its 20 ms level last crosses this


def load(name):
    w = wave.open(str(RAW / (name + '.wav')))
    assert w.getframerate() == RATE and w.getsampwidth() == 2
    x = np.frombuffer(w.readframes(w.getnframes()), '<i2').reshape(-1, w.getnchannels()).astype(float) / 32768
    return x.mean(1)


def trim(x, keep_lead=.002):
    on = int(np.argmax(np.abs(x) > 10 ** (ONSET_DB / 20)))
    x = x[max(0, on - int(keep_lead * RATE)):]
    blk = int(.02 * RATE)
    lv = np.array([np.sqrt((x[i:i + blk] ** 2).mean()) for i in range(0, len(x) - blk, blk)])
    loud = np.nonzero(lv > 10 ** (TAIL_DB / 20))[0]
    end = min(len(x), (loud[-1] + 2) * blk) if len(loud) else len(x)
    return x[:end]


def repitch(x, ratio):
    """Play `ratio` times faster (pitch up, shorter); ratio < 1 is down and longer."""
    up, down = int(round(1000 / ratio)), 1000
    return resample_poly(x, up, down)


def loopable(x, xfade=.8, skip=.12):
    x = x[int(skip * RATE):]
    n = int(xfade * RATE)
    body = x[:len(x) - n].copy()
    t = np.linspace(0, np.pi / 2, n)
    body[:n] = x[:n] * np.sin(t) + x[len(x) - n:] * np.cos(t)
    return body


def crack_share(x):
    a = x[:int(.03 * RATE)]
    S = np.abs(np.fft.rfft(a)) ** 2
    f = np.fft.rfftfreq(len(a), 1 / RATE)
    return S[f > 1500].sum() / S.sum() * 100


def add_crack(x, share):
    """A crack from the take's own onset: its first 40 ms high-passed at 1.5 kHz under a fast decay (8 ms), mixed in until
    the first 30 ms carry `share` percent above 1.5 kHz."""
    n = int(.04 * RATE)
    t = np.arange(n) / RATE
    burst = b.high(x[:n], 1500, 4) * np.exp(-t / .008) * np.minimum(1, t / .0008)
    burst /= np.abs(burst).max()
    lo, hi = 0.0, 12.0
    for _ in range(40):
        g = (lo + hi) / 2
        y = x.copy()
        y[:n] += burst * g * np.abs(x[:n]).max()
        if crack_share(y) < share: lo = g
        else: hi = g
    return y


def save(name, x):
    b.save(name + '.wav', x)


def main():
    for raw, out, crack in BOOMS:
        x = trim(load(raw))
        if crack is None:
            save(out, b.level(b.fade(x, .002, .25), BOOM_A50))
            continue
        aim = crack                                    # the peak limiter in level() shaves some crack: aim past it
        for _ in range(4):
            y = b.level(b.fade(add_crack(x, aim), .002, .25), BOOM_A50)
            got = crack_share(y)
            if abs(got - crack) < .5:
                break
            aim += crack - got
        save(out, y)

    # the whistle: the take's tone (about 2.6 kHz easing to 2.2 kHz, louder toward the end) without the roar under it
    w = b.high(load('whistle2')[int(WHISTLE_START * RATE):], WHISTLE_HP, 4)
    save('whistle_v1', b.level(b.fade(w, .008, .012), b.WHISTLE_A50))
    w2 = b.low(repitch(w, 1.06), 5000)
    w2 = w2[:int(len(w2) * .94)]
    save('whistle_v2', b.level(b.fade(w2, .008, .012), b.WHISTLE_A50))

    c = trim(load('crump'))
    save('crump_v1', b.level(b.fade(c, .002, .25), CRUMP_A50))
    c2 = b.low(repitch(c, .94), 3200)
    save('crump_v2', b.level(b.fade(c2, .002, .25), CRUMP_A50))
    c3 = b.high(repitch(c, 1.06), 55)
    c3 = c3[:int(len(c3) * .85)]
    save('crump_v3', b.level(b.fade(c3, .002, .2), CRUMP_A50))

    r = loopable(load('rumble'))
    save('rumble_v1', b.level(r, RUMBLE_A50))


if __name__ == '__main__':
    main()
