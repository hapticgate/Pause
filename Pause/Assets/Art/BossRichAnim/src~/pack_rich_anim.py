#!/usr/bin/env python3
"""Packs the PixelLab boss animation strips into the atlases the fight loads.

  python3 pack_rich_anim.py [--src DIR] [--only Space,Frost]

Reads  <src>/<Key>/<Key>_<anim>.png  (one strip per animation, square cells left to right; 384 px, Ember and Desert 576)
Writes Assets/Art/Resources/Bosses/Anim/<Key>/rich<N>.png     (pages: cols x cols cells, cols = 4096 // cell)
       Assets/Art/Resources/Bosses/Anim/<Key>/index.json      (cell size, columns, pages, every animation's first frame + count)
and a .meta for each new page (point filter, no mips, CompressedHQ like the other boss sheets).

Frames are packed in ANIM order below: idle, drift_left, drift_right, lunge, hurt, enrage, then every attack's
windup / fire / recover in the boss's attack order. A fix pass that regenerates frames under the same filenames only needs
this script re-run (no code change). The strips live outside the repo (.claude/boss-anim); they are not committed.
"""
import argparse, glob, json, os, sys, uuid
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ASSETS, "Art", "Resources", "Bosses", "Anim")
BOSSES = ["Space", "Frost", "Verdant", "Ember", "Tide", "Storm", "Desert"]
BASE = ["idle", "drift_left", "drift_right", "lunge", "hurt", "enrage"]
MAX_TEX = 4096
TEMPLATE = os.path.join(ASSETS, "Art", "Resources", "Bosses", "Space_anim0.png.meta")


def attacks_of(key, src):
    names = set()
    for f in glob.glob(os.path.join(src, key, key + "_*_windup.png")):
        names.add(os.path.basename(f)[len(key) + 1:-len("_windup.png")])
    return sorted(names)


def write_meta(png):
    meta = png + ".meta"
    if os.path.exists(meta):
        return
    text = open(TEMPLATE).read().splitlines()
    out = []
    for line in text:
        if line.startswith("guid:"):
            line = "guid: " + uuid.uuid4().hex
        if line.strip().startswith("filterMode:"):
            line = line.replace("filterMode: 1", "filterMode: 0")
        out.append(line)
    open(meta, "w").write("\n".join(out) + "\n")


def write_simple_meta(path, importer, folder=False):
    meta = path + ".meta"
    if os.path.exists(meta):
        return
    lines = ["fileFormatVersion: 2", "guid: " + uuid.uuid4().hex]
    if folder:
        lines.append("folderAsset: yes")
    lines += [importer, "  externalObjects: {}", "  userData: ", "  assetBundleName: ", "  assetBundleVariant: "]
    open(meta, "w").write("\n".join(lines) + "\n")


def pack(key, src):
    anims = list(BASE)
    for a in attacks_of(key, src):
        anims += [a + "_windup", a + "_fire", a + "_recover"]
    cells, entries = [], []
    cell = None
    for name in anims:
        path = os.path.join(src, key, "%s_%s.png" % (key, name))
        if not os.path.exists(path):
            print("  missing", path)
            sys.exit(1)
        im = Image.open(path).convert("RGBA")
        h = im.height
        cell = cell or h
        if h != cell or im.width % cell:
            print("  bad strip", path, im.size)
            sys.exit(1)
        n = im.width // cell
        entries.append({"n": name, "f": len(cells), "c": n})
        for i in range(n):
            cells.append(im.crop((i * cell, 0, (i + 1) * cell, cell)))
    cols = MAX_TEX // cell
    per = cols * cols
    pages = (len(cells) + per - 1) // per
    d = os.path.join(OUT, key)
    os.makedirs(d, exist_ok=True)
    for p in range(pages):
        chunk = cells[p * per:(p + 1) * per]
        rows = (len(chunk) + cols - 1) // cols
        sheet = Image.new("RGBA", (cols * cell, rows * cell), (0, 0, 0, 0))
        for i, c in enumerate(chunk):
            sheet.paste(c, ((i % cols) * cell, (i // cols) * cell))
        png = os.path.join(d, "rich%d.png" % p)
        sheet.save(png, optimize=True)
        write_meta(png)
    for stale in glob.glob(os.path.join(d, "rich*.png")):   # a repack that needs fewer pages must not leave the old ones shipping
        if int(os.path.basename(stale)[4:-4]) >= pages:
            os.remove(stale)
            if os.path.exists(stale + ".meta"):
                os.remove(stale + ".meta")
    idx = {"cell": cell, "cols": cols, "pages": pages, "frames": len(cells), "anims": entries}
    open(os.path.join(d, "index.json"), "w").write(json.dumps(idx, separators=(",", ":")))
    write_simple_meta(os.path.join(d, "index.json"), "TextScriptImporter:")
    write_simple_meta(d, "DefaultImporter:", folder=True)
    write_simple_meta(OUT, "DefaultImporter:", folder=True)
    print(key, cell, "px,", len(cells), "frames,", pages, "page(s)")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default=os.environ.get("BOSS_ANIM_SRC"), required=not os.environ.get("BOSS_ANIM_SRC"),
                    help="the folder of <Key>/<Key>_<anim>.png strips (or set BOSS_ANIM_SRC)")
    ap.add_argument("--only", default=",".join(BOSSES))
    a = ap.parse_args()
    for k in a.only.split(","):
        pack(k, a.src)
