#!/usr/bin/env python3
"""Cuts the home intro's two gate doors out of industrial_gate_v3.png.

The source holds the left and the right leaf side by side with a gap between
them. Each leaf is cropped to its own bounding box (from the mask), so the two
sprites meet edge to edge at the seam when HomeIntro places them:

    Assets/Resources/HapticGate/gate_door_left.png
    Assets/Resources/HapticGate/gate_door_right.png

Run from anywhere:  python3 Assets/Art/HapticGate~/build_gate_doors.py   (needs Pillow)
The red seam is not baked in: it is a live sprite (IntroView) that travels to the logo.
"""
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Resources", "HapticGate"))


def main():
    art = Image.open(os.path.join(HERE, "industrial_gate_v3.png")).convert("RGBA")
    mask = Image.open(os.path.join(HERE, "industrial_gate_v3_mask.png")).convert("L")
    # nothing outside the mask ships
    art.putalpha(Image.composite(art.getchannel("A"), Image.new("L", art.size, 0), mask))
    half = art.width // 2
    for name, x0, x1 in (("gate_door_left", 0, half), ("gate_door_right", half, art.width)):
        side = art.crop((x0, 0, x1, art.height))
        box = side.getchannel("A").getbbox()
        leaf = side.crop(box)
        leaf.save(os.path.join(OUT, name + ".png"), optimize=True)
        print(name, leaf.size, "from x", x0 + box[0], "y", box[1])


if __name__ == "__main__":
    main()
