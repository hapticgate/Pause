#!/usr/bin/env python3
"""Chest / vault opening sounds. Deterministic, mono 44.1 kHz 16-bit, standard library only.

Something inside the box knocks to get out, then it breaks open (DroneChestOpening / ChestMonster, seconds from the opening's start):
  charge   0 .. charge      a muffled growl under uneven knocks: low wooden / metal thumps with a creak, on ChestMonster's thump table
  break    charge           the crack (splinters), a punchy low thump + clunk + whoosh, as the pieces fly
  tail     charge .. end    warm shimmer (layered band noise), soft mallet plucks, a low swell under
Writes chest_open.wav and vault_open.wav (the vault deeper, longer, heavier, with a warm fanfare swell). sparkle_rare.wav (the rare
extra layer) is not rebuilt unless --sparkle is given.
Rules: round and warm, no sustained pure sine, nothing above 1.5 kHz as a tone, no beep / coin / slot / alarm, soft 2-8 ms attacks,
loudest A-weighted 50 ms at -15 dBFS (vault -13), seeded.   usage: build_chest_open_sounds.py [out_dir] [audition_dir] [--sparkle]
"""
from __future__ import annotations
import cmath, math, random, struct, sys, wave
from pathlib import Path

RATE = 44100
ROOT = Path(__file__).resolve().parent
OUT = ROOT.parent / 'Resources' / 'Audio' / 'ChestOpen'
# The same charges and knocks as the game (DroneChestOpening.ChestStyle / VaultStyle, ChestMonster.ChestThumps / VaultThumps).
CHEST_CHARGE, VAULT_CHARGE = .9, 1.15
CHEST_THUMPS = [(.1, .65), (.38, .9), (.48, .95), (.69, 1.35)]          # (share of the charge, strength)
VAULT_THUMPS = [(.09, .75), (.27, .85), (.47, 1.05), (.56, 1.1), (.73, 1.5)]
STRAIN_FROM = .83
CHEST_TOTAL, VAULT_TOTAL = 1.80, 2.30
LEVELS = {'chest': -15.0, 'vault': -13.0, 'sparkle': -21.0}


# ---- a small FFT (radix 2), so the filters need no packages ----
def _fft(a, inverse=False):
    n = len(a)
    j = 0
    for i in range(1, n):
        bit = n >> 1
        while j & bit:
            j ^= bit
            bit >>= 1
        j |= bit
        if i < j: a[i], a[j] = a[j], a[i]
    size = 2
    sign = 1 if inverse else -1
    while size <= n:
        half = size >> 1
        w = [cmath.exp(sign * 2j * math.pi * k / size) for k in range(half)]
        for start in range(0, n, size):
            for k in range(half):
                u, v = a[start + k], a[start + k + half] * w[k]
                a[start + k], a[start + k + half] = u + v, u - v
        size <<= 1
    if inverse:
        for i in range(n): a[i] /= n
    return a


def _filtered(x, gain):
    """x through the magnitude response gain(frequency), zero phase."""
    n = 1
    while n < len(x): n <<= 1
    s = _fft([complex(v) for v in x] + [0j] * (n - len(x)))
    for i in range(n):
        f = min(i, n - i) * RATE / n
        s[i] *= gain(f)
    return [v.real for v in _fft(s, True)[:len(x)]]


def fft_band(x, lo, hi):
    def gain(f):
        m = 1.0
        if lo > 0: m *= 1 / (1 + (lo / max(f, 1e-3)) ** 4)
        if hi > 0: m *= 1 / (1 + (f / hi) ** 4)
        return m
    return _filtered(x, gain)


def rms(x): return math.sqrt(sum(v * v for v in x) / len(x))


def noise(rng, n, lo, hi):
    y = fft_band([rng.gauss(0, 1) for _ in range(n)], lo, hi)
    k = 1 / (rms(y) + 1e-12)
    return [v * k for v in y]


def env(n, attack, decay):
    a, d = max(attack, 1e-4), max(decay, 1e-3)
    return [min(i / RATE / a, 1) ** 1.5 * math.exp(-i / RATE / d) for i in range(n)]


def mul(a, b): return [p * q for p, q in zip(a, b)]


def add(x, y, at, amp=1.0):
    i = max(0, round(at * RATE))
    for k in range(max(0, min(len(y), len(x) - i))): x[i + k] += amp * y[k]


def band_noise(x, rng, at, dur, lo, hi, amp, attack=.004, decay=None):
    n = round(dur * RATE)
    add(x, mul(noise(rng, n, lo, hi), env(n, attack, decay or dur / 3)), at, amp)


def swell_noise(x, rng, at, dur, lo0, hi0, lo1, hi1, amp, peak=.85):
    """Filtered noise whose band slides up while its level builds (and falls away after 'peak' of its length)."""
    n = round(dur * RATE)
    out = [0.0] * n
    steps = 12
    for k in range(steps):
        a, b = k * n // steps, (k + 1) * n // steps
        u = k / (steps - 1)
        out[a:b] = noise(rng, b - a + 2000, lo0 + (lo1 - lo0) * u, hi0 + (hi1 - hi0) * u)[:b - a]
    for i in range(n):
        t = i / max(1, n - 1)
        shape = (t / peak) ** 2.2 if t < peak else max(0, 1 - (t - peak) / (1 - peak)) ** 1.5
        out[i] *= shape * min(i / (RATE * .006), 1)
    add(x, out, at, amp)


def thump(x, rng, at, amp, f0, f1, dur):
    n = round(dur * RATE)
    ph, body = 0.0, []
    for i in range(n):
        ph += 2 * math.pi * (f1 + (f0 - f1) * math.exp(-i / RATE / (dur / 5))) / RATE
        body.append(math.sin(ph))
    body = mul(body, env(n, .003, dur / 3))
    skin = mul(noise(rng, n, 50, 420), env(n, .002, dur / 6))
    add(x, [b * .9 + s * .5 for b, s in zip(body, skin)], at, amp)


def modal(x, rng, at, freqs, amps, dur, amp):
    n = round(dur * RATE)
    y = [0.0] * n
    for f, a in zip(freqs, amps):
        ph = rng.uniform(0, 6.28)
        for i in range(n):
            t = i / RATE
            y[i] += a * math.sin(2 * math.pi * f * t + ph) * math.exp(-t / (dur / (4 + f / 400)))
    add(x, [v * min(i / RATE / .003, 1) for i, v in enumerate(y)], at, amp)


def mallet(x, rng, at, f, amp, dur=.42):
    """A soft mallet pluck: fundamental with a quick-dying 4th and 2nd harmonic, 6 ms attack, wood-warm."""
    n = round(dur * RATE)
    knock = mul(noise(rng, n, 200, 1400), env(n, .003, .02))
    y = []
    for i in range(n):
        t = i / RATE
        v = (math.sin(2 * math.pi * f * t) * math.exp(-t / (dur / 3.2)) +
             .35 * math.sin(2 * math.pi * f * 2 * t) * math.exp(-t / (dur / 7)) +
             .12 * math.sin(2 * math.pi * f * 4 * t) * math.exp(-t / (dur / 14)))
        y.append(v * min(t / .006, 1) ** 1.2 + .08 * knock[i])
    add(x, y, at, amp)


def pad(x, rng, at, dur, notes, amp, lp=900):
    """Warm fanfare swell: detuned saw stack through a low-pass, slow attack, soft release (no pure tone)."""
    n = round(dur * RATE)
    y = [0.0] * n
    for f in notes:
        for d in (-.004, 0, .005):
            ff = f * (1 + d)
            for i in range(n): y[i] += 2 * ((i / RATE * ff) % 1) - 1
    y = fft_band(y, 90, lp)
    k = 1 / (max(abs(v) for v in y) + 1e-9)
    out = []
    for i in range(n):
        t = i / RATE
        shape = min(t / (dur * .45), 1) ** 2 * max(0, min((dur - t) / (dur * .5), 1)) ** 1.5
        out.append(y[i] * k * shape)
    add(x, out, at, amp)


def shimmer(x, rng, at, dur, amp, centers=(520, 790, 1180, 1650)):
    n = round(dur * RATE)
    y = [0.0] * n
    for k, c in enumerate(centers):
        band = noise(rng, n, c * .82, c * 1.22)
        ph = rng.uniform(0, 6.28)
        for i in range(n):
            y[i] += band[i] * (.55 + .45 * math.sin(2 * math.pi * (4.5 + k * 1.3) * i / RATE + ph)) * (1 - k * .12)
    add(x, [v * min(i / RATE / .05, 1) ** 1.6 * math.exp(-i / RATE / (dur / 2.4)) for i, v in enumerate(y)], at, amp)


def growl(x, rng, at, dur, amp, lo, hi, rough):
    """Something alive and muffled: low noise roughened by an uneven flutter, its level swelling and falling."""
    n = round(dur * RATE)
    body, throat = noise(rng, n, lo, hi), noise(rng, n, 380, 950)
    ph, y = 0.0, []
    wobble = rng.uniform(0, 6.28)
    for i in range(n):
        u = i / max(1, n - 1)
        ph += 2 * math.pi * rough * (1 + .35 * math.sin(2 * math.pi * 3.1 * i / RATE + wobble)) / RATE
        flutter = (.5 + .5 * math.sin(ph)) ** 2
        y.append((body[i] + 1.1 * throat[i]) * (.2 + .8 * flutter) * math.sin(math.pi * u) ** 1.3)
    add(x, y, at, amp)


def knock(x, rng, at, strength, vault):
    """One knock from inside: a low wooden thud, the metal frame's dull clank and a short creak."""
    deep = .82 if vault else 1.0
    thump(x, rng, at, .55 * strength, 165 * deep, 55 * deep, .14 + .05 * strength)
    modal(x, rng, at + .002, (212 * deep, 343 * deep, 571 * deep), (1, .6, .3), .085, .34 * strength)
    band_noise(x, rng, at, .08, 600, 1800, .24 * strength, attack=.002, decay=.02)
    band_noise(x, rng, at + .018, .09, 800, 1500, .10 * strength, attack=.006, decay=.03)


def a_weighted(x):
    def gain(f):
        f2 = f * f
        ra = 12194 ** 2 * f2 * f2 / ((f2 + 20.6 ** 2) * math.sqrt((f2 + 107.7 ** 2) * (f2 + 737.9 ** 2)) * (f2 + 12194 ** 2) + 1e-30)
        return ra * 10 ** (2 / 20)
    return _filtered(x, gain)


def short_a_level(x):
    y = a_weighted(x)
    size, hop = round(.050 * RATE), round(.025 * RATE)
    return 20 * math.log10(max(rms(y[i:i + size]) for i in range(0, len(y) - size + 1, hop)) + 1e-30)


def finish(x, key):
    n = len(x)
    x = fft_band(x, 28, 0)
    x = [v * min(i / (RATE * .004), 1) * min((n - 1 - i) / (RATE * .06), 1) for i, v in enumerate(x)]
    for _ in range(6):   # level to target; a soft limiter takes the burst's low thump down so the perceived level, not the peak, sets the gain
        k = 10 ** ((LEVELS[key] - short_a_level(x)) / 20)
        x = [v * k for v in x]
        if max(abs(v) for v in x) <= 10 ** (-3 / 20): break
        L = 10 ** (-4 / 20)
        x = [L * math.tanh(v / L) for v in x]
    peak = max(abs(v) for v in x)
    if peak > 10 ** (-1.5 / 20): raise SystemExit(f'{key}: peak {20*math.log10(peak):.1f} dBFS too hot, reshape the layers')
    return x


def render_chest(seed=4401, vault=False):
    rng = random.Random(seed + (7 if vault else 0))
    charge = VAULT_CHARGE if vault else CHEST_CHARGE
    total = VAULT_TOTAL if vault else CHEST_TOTAL
    table = VAULT_THUMPS if vault else CHEST_THUMPS
    x = [0.0] * round(total * RATE)
    # 1. the thing inside: muffled growls between the knocks, the knocks, then the straining creak before it gives
    growl(x, rng, .02, table[1][0] * charge, .10, 90, 300, 23)
    growl(x, rng, table[-1][0] * charge - .12, .34 if not vault else .46, .17 if not vault else .21, 70, 280, 27)
    band_noise(x, rng, .02, charge - .02, 450, 1300, .022 if not vault else .03, attack=.12, decay=2.0)   # its breath, under everything
    for at, strength in table: knock(x, rng, at * charge, strength, vault)
    swell_noise(x, rng, STRAIN_FROM * charge, (1 - STRAIN_FROM) * charge + .01, 260, 800, 600, 1900, .34 if not vault else .42, peak=.96)
    growl(x, rng, STRAIN_FROM * charge - .03, (1 - STRAIN_FROM) * charge + .05, .2 if not vault else .25, 80, 320, 31)
    # 2. the break: splinters, thump + clunk + whoosh
    b = charge
    for _ in range(9 if not vault else 14):
        band_noise(x, rng, b + rng.uniform(0, .09), rng.uniform(.008, .025), 500, 2400, .42 * rng.uniform(.4, 1), attack=.002)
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
        pad(x, rng, b + .05, 1.1, (130.8, 196.0, 261.6, 329.6), .55)
        modal(x, rng, b + .55, (98.0 * 2, 98.0 * 3, 98.0 * 4), (1, .5, .25), .6, .35)   # a soft low bell under the fanfare
    return finish(x, 'vault' if vault else 'chest')


def render_sparkle(seed=4499):
    rng = random.Random(seed)
    x = [0.0] * round(1.1 * RATE)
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
        w.writeframes(struct.pack('<%dh' % len(x), *[round(max(-1, min(1, v)) * 32767) for v in x]))


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    out = Path(args[0]) if args else OUT
    aud = Path(args[1]) if len(args) > 1 else None
    clips = {'chest_open': render_chest(), 'vault_open': render_chest(vault=True)}
    if '--sparkle' in sys.argv: clips['sparkle_rare'] = render_sparkle()
    for k, v in clips.items():
        write_wav(out / (k + '.wav'), v)
        print(f'{k}: {len(v)/RATE:.2f} s  A-level {short_a_level(v):.1f} dB  peak {20*math.log10(max(abs(s) for s in v)):.1f} dBFS')
    if aud:
        gap = [0.0] * round(.9 * RATE)
        write_wav(aud / 'chest_audition_elite_vault.wav', clips['chest_open'] + gap + clips['vault_open'])


if __name__ == '__main__':
    main()
