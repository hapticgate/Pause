#!/usr/bin/env python3
"""Spire steam jet atlas v2 (1024 x 384): eight 128 x 256 body frames (apex at the top centre), nozzle x3, tip x3.

The body frames come from PixelLab: steam_first_103 (generate-image-v2, kettle_vent key as the reference) animated by
animate-with-text-v3 (steam_anim_202_0..4, seed 202). Frames 0-4 roll outward; 5-7 are frames 3, 2, 1 mirrored (a ping-pong whose return trip is flipped left to right so no frame repeats;
the biggest step between neighbours, joins included, stays within 1.6 x the median: SpireEliteTest.SteamArt). The brass fitting at the top is cut away (the nozzle flare sits there in game); the dark outline the
generator draws is stripped (no outlines); every pixel snaps to the Spire cue ramp (assemble_spire_attacks.py). The art is authored
at half resolution and up-scaled x2 nearest (the verifier's 64 px rule). The far end is ragged puffs and wisps, never a flat edge, and
every cell keeps >= 6 px of clear alpha at all four borders.
The nozzle flare (x3) and tip splash (x3) cells are the approved ones, re-sliced from spire_attack_jet_before.png.
Run:  python3 build_steam_jet.py [out.png]
"""
import sys, os
import numpy as np
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import assemble_spire_attacks as A

OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, '..', '..', '..', '..', 'Resources', 'Attacks', 'Spire', 'spire_attack_jet.png'))
SEQ = [(0, False), (1, False), (2, False), (3, False), (4, False), (3, True), (2, True), (1, True)]
CUT = 26            # rows of the generated frame that are the brass fitting
FRAMES = 8

def body(i, flip):
    a = np.asarray(Image.open(f'{HERE}/steam_anim_202_{i}.png').convert('RGBA')).copy()
    a[:CUT] = 0
    a = A.erode_dark(a, 2)
    x0, y0, x1, y1 = A.bbox(a)
    c = a[y0:y1, x0:x1]
    b = A.despeckle(A.fit(c, 56, 116), 2)
    if flip: b = np.ascontiguousarray(b[:, ::-1])
    return b

def main():
    at = A.blank(FRAMES * 64, 192)
    for k, (i, flip) in enumerate(SEQ):
        A.put(at[0:128, k * 64:(k + 1) * 64], body(i, flip), 32, 3, 't')
    old = np.asarray(Image.open(f'{HERE}/spire_attack_jet_before.png').convert('RGBA'))
    low = old[256:384]
    at[128:192, 0:384] = low[::2, ::2][:, :384]
    out = A.up2(at)
    Image.fromarray(out, 'RGBA').save(OUT)
    print('wrote', OUT, out.shape[1], 'x', out.shape[0])

if __name__ == '__main__':
    main()
