#!/usr/bin/env python3
"""Chest / vault opening celebration sounds. Deterministic, mono 44.1 kHz 16-bit, NumPy + wave only.

Timeline (matches DroneChestOpening.ChestStyle / VaultStyle, seconds from the opening's start):
  charge   0 .. charge      rising filtered-noise swell, low rumble, small rattles on the shake
  burst    charge           punchy low thump + clunk + whoosh (the lid kicks)
  tail     charge .. end    warm shimmer (layered band noise), soft mallet plucks, a low swell under
Variants: chest.wav (1.55 s), vault.wav (1.95 s, deeper, longer charge, a warm fanfare swell, longer tail),
          sparkle.wav (the rare / epic extra layer, played over the burst).
Rules: round and warm, no sustained pure sine, nothing above 1.5 kHz as a tone, no coin / slot / alarm, soft 2-8 ms attacks,
loudest A-weighted 50 ms at -15 dBFS (vault -13), seeded.   usage: build_chest_open_sounds.py [out_dir] [audition_dir]
"""
from __future__ import annotations
import sys, wave
from pathlib import Path
import numpy as np

RATE = 44100
ROOT = Path(__file__).resolve().parent
OUT = ROOT.parent / 'Resources' / 'Audio' / 'ChestOpen'
CHEST_CHARGE, VAULT_CHARGE = .50, .60
LEVELS = {'chest': -15.0, 'vault': -13.0, 'sparkle': -21.0}


def fft_band(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    s = np.fft.rfft(x)
    m = np.ones_like(f)
    if lo > 0: m *= 1 / (1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi > 0: m *= 1 / (1 + (f / hi) ** 4)
    return np.fft.irfft(s * m, n=len(x))


def noise(rng, n, lo, hi):
    y = fft_band(rng.standard_normal(n), lo, hi)
    return y / (np.sqrt(np.mean(y * y)) + 1e-12)


def env(n, attack, decay, rng=None):
    t = np.arange(n) / RATE
    return np.minimum(t / max(attack, 1e-4), 1) ** 1.5 * np.exp(-t / max(decay, 1e-3))


def add(x, y, at, amp=1.0):
    i = round(at * RATE)
    if i >= len(x): return
    j = min(len(x), i + len(y))
    x[i:j] += amp * y[:j - i]


def band_noise(x, rng, at, dur, lo, hi, amp, attack=.004, decay=None):
    n = round(dur * RATE)
    add(x, noise(rng, n, lo, hi) * env(n, attack, decay or dur / 3), at, amp)


def swell_noise(x, rng, at, dur, lo0, hi0, lo1, hi1, amp, peak=.85):
    """Filtered noise whose band slides up while its level builds (and falls away after 'peak' of its length)."""
    n = round(dur * RATE)
    out = np.zeros(n)
    steps = 12
    for k in range(steps):
        a, b = k * n // steps, (k + 1) * n // steps
        u = k / (steps - 1)
        seg = noise(rng, b - a + 2000, lo0 + (lo1 - lo0) * u, hi0 + (hi1 - hi0) * u)[:b - a]
        out[a:b] = seg
    t = np.linspace(0, 1, n)
    shape = np.where(t < peak, (t / peak) ** 2.2, np.maximum(0, 1 - (t - peak) / (1 - peak)) ** 1.5)
    shape = shape * np.minimum(np.arange(n) / (RATE * .006), 1)
    add(x, out * shape, at, amp)


def thump(x, rng, at, amp, f0, f1, dur):
    n = round(dur * RATE)
    t = np.arange(n) / RATE
    f = f1 + (f0 - f1) * np.exp(-t / (dur / 5))
    ph = 2 * np.pi * np.cumsum(f) / RATE
    body = np.sin(ph) * env(n, .003, dur / 3)
    skin = noise(rng, n, 50, 420) * env(n, .002, dur / 6)
    add(x, body * .9 + skin * .5, at, amp)


def modal(x, rng, at, freqs, amps, dur, amp):
    n = round(dur * RATE)
    t = np.arange(n) / RATE
    y = np.zeros(n)
    for f, a in zip(freqs, amps):
        y += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t / (dur / (4 + f / 400)))
    y *= np.minimum(t / .003, 1)
    add(x, y, at, amp)


def mallet(x, rng, at, f, amp, dur=.42):
    """A soft mallet pluck: fundamental with a quick-dying 4th and 2nd harmonic, 6 ms attack, wood-warm."""
    n = round(dur * RATE)
    t = np.arange(n) / RATE
    y = (np.sin(2 * np.pi * f * t) * np.exp(-t / (dur / 3.2)) +
         .35 * np.sin(2 * np.pi * f * 2 * t) * np.exp(-t / (dur / 7)) +
         .12 * np.sin(2 * np.pi * f * 4 * t) * np.exp(-t / (dur / 14)))
    y *= np.minimum(t / .006, 1) ** 1.2
    y += .08 * noise(rng, n, 200, 1400) * env(n, .003, .02)   # the mallet's own knock
    add(x, y, at, amp)


def pad(x, rng, at, dur, notes, amp, lp=900):
    """Warm fanfare swell: detuned saw stack through a low-pass, slow attack, soft release (no pure tone)."""
    n = round(dur * RATE)
    t = np.arange(n) / RATE
    y = np.zeros(n)
    for f in notes:
        for d in (-.004, 0, .005):
            ff = f * (1 + d)
            y += 2 * ((t * ff) % 1) - 1
    y = fft_band(y, 90, lp)
    y /= np.max(np.abs(y)) + 1e-9
    shape = np.minimum(t / (dur * .45), 1) ** 2 * np.minimum((dur - t) / (dur * .5), 1) ** 1.5
    add(x, y * shape, at, amp)


def shimmer(x, rng, at, dur, amp, centers=(520, 790, 1180, 1650)):
    n = round(dur * RATE)
    t = np.arange(n) / RATE
    y = np.zeros(n)
    for i, c in enumerate(centers):
        band = noise(rng, n, c * .82, c * 1.22)
        trem = .55 + .45 * np.sin(2 * np.pi * (4.5 + i * 1.3) * t + rng.uniform(0, 6.28))
        y += band * trem * (1 - i * .12)
    shape = np.minimum(t / .05, 1) ** 1.6 * np.exp(-t / (dur / 2.4))
    add(x, y * shape, at, amp)


def a_weighted(x):
    f = np.fft.rfftfreq(len(x), 1 / RATE); f2 = f * f
    ra = 12194 ** 2 * f2 * f2 / ((f2 + 20.6 ** 2) * np.sqrt((f2 + 107.7 ** 2) * (f2 + 737.9 ** 2)) * (f2 + 12194 ** 2) + 1e-30)
    return np.fft.irfft(np.fft.rfft(x) * ra * 10 ** (2 / 20), n=len(x))


def short_a_level(x):
    y = a_weighted(x)
    size, hop = round(.050 * RATE), round(.025 * RATE)
    fr = np.lib.stride_tricks.sliding_window_view(y, size)[::hop]
    return 20 * np.log10(np.max(np.sqrt(np.mean(fr * fr, axis=1))) + 1e-30)


def centroid(x):
    s = np.abs(np.fft.rfft(x * np.hanning(len(x)))) ** 2
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    return float(np.sum(f * s) / np.sum(s))


def finish(x, key):
    n = len(x)
    x = fft_band(x, 28, 0)
    fade = np.minimum(np.arange(n) / (RATE * .004), 1) * np.minimum(np.arange(n)[::-1] / (RATE * .06), 1)
    x = x * fade
    for _ in range(6):   # level to target; a soft limiter takes the burst's low thump down so the perceived level, not the peak, sets the gain
        x *= 10 ** ((LEVELS[key] - short_a_level(x)) / 20)
        if np.max(np.abs(x)) <= 10 ** (-3 / 20): break
        L = 10 ** (-4 / 20)
        x = L * np.tanh(x / L)
    peak = np.max(np.abs(x))
    if peak > 10 ** (-1.5 / 20): raise SystemExit(f'{key}: peak {20*np.log10(peak):.1f} dBFS too hot, reshape the layers')
    return x


def render_chest(seed=4401, vault=False):
    rng = np.random.default_rng(seed + (7 if vault else 0))
    charge = VAULT_CHARGE if vault else CHEST_CHARGE
    total = 1.95 if vault else 1.55
    x = np.zeros(round(total * RATE))
    # 1. charge: building swell + low rumble + rattles on the shake (30 Hz ticks, every other one)
    swell_noise(x, rng, 0, charge + .02, 140, 520, 420, 1900, 1.0 if not vault else 1.15, peak=.96)
    n = round(charge * RATE)
    rum = noise(rng, n, 38, 190) * (np.linspace(.12, 1, n) ** 1.7) * (.75 + .25 * np.sin(2 * np.pi * np.linspace(5, 14, n) * np.arange(n) / RATE))
    add(x, rum, 0, .45 if not vault else .55)
    for k in range(0, int(charge * 30), 2):
        at = k / 30
        a = .10 + .35 * (at / charge) ** 1.4
        modal(x, rng, at, (640 + rng.uniform(-60, 60), 1010 + rng.uniform(-90, 90)), (1, .6), .028, a)
    # 2. the lid burst: thump + clunk + whoosh
    b = charge
    thump(x, rng, b, 1.0 if not vault else 1.25, 150 if not vault else 120, 48 if not vault else 38, .20 if not vault else .26)
    modal(x, rng, b + .004, (190, 310, 520), (1, .7, .35), .16, .9)
    swell_noise(x, rng, b - .01, .34 if not vault else .46, 200, 900, 300, 2300, .9, peak=.25)
    # 3. the tail: low swell underneath, shimmer, mallet plucks (a rising major arpeggio), vault gets a fanfare pad
    tail_start = b + .05
    swell_noise(x, rng, tail_start, total - tail_start - .02, 55, 240, 70, 300, .30 if not vault else .42, peak=.3)
    shimmer(x, rng, tail_start, total - tail_start - .05, .17 if not vault else .21)
    notes = [261.6, 329.6, 392.0, 523.3] if not vault else [196.0, 261.6, 329.6, 392.0, 523.3, 659.3]
    for i, f in enumerate(notes):
        mallet(x, rng, b + .09 + i * (.085 if not vault else .075), f, .42 if not vault else .46)
    if vault:
        pad(x, rng, b + .05, 1.15, (130.8, 196.0, 261.6, 329.6), .55)
        modal(x, rng, b + .62, (98.0 * 2, 98.0 * 3, 98.0 * 4), (1, .5, .25), .6, .35)   # a soft low bell under the fanfare
    return finish(x, 'vault' if vault else 'chest')


def render_sparkle(seed=4499):
    rng = np.random.default_rng(seed)
    x = np.zeros(round(1.1 * RATE))
    shimmer(x, rng, 0, 1.0, .5, centers=(900, 1300, 1750, 2300))
    for i, f in enumerate((587.3, 740.0, 880.0, 1174.7, 1480.0)):
        mallet(x, rng, .05 + i * .07 + rng.uniform(0, .02), f, .22 - i * .02, dur=.5)
    for i in range(14):   # soft grains of air, never pings
        band_noise(x, rng, rng.uniform(.04, .85), rng.uniform(.012, .03), 800, 2600, .10 * rng.uniform(.4, 1), attack=.004)
    return finish(x, 'sparkle')


def write_wav(path, x):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes(np.round(np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    aud = Path(sys.argv[2]) if len(sys.argv) > 2 else None
    clips = {'chest_open': render_chest(), 'vault_open': render_chest(vault=True), 'sparkle_rare': render_sparkle()}
    for k, v in clips.items():
        write_wav(out / (k + '.wav'), v)
        print(f'{k}: {len(v)/RATE:.2f} s  A-level {short_a_level(v):.1f} dB  peak {20*np.log10(np.max(np.abs(v))):.1f} dBFS  centroid {centroid(v):.0f} Hz')
    if aud:
        gap = np.zeros(round(.9 * RATE))
        rare = clips['chest_open'].copy()
        sp = clips['sparkle_rare']; at = round(CHEST_CHARGE * RATE)
        pad_ = np.zeros(max(len(rare), at + len(sp))); pad_[:len(rare)] += rare; pad_[at:at + len(sp)] += sp
        seq = np.concatenate([clips['chest_open'], gap, clips['vault_open'], gap, pad_ * .9])
        write_wav(aud / 'chest_audition_elite_vault_rare.wav', seq)


if __name__ == '__main__':
    main()
