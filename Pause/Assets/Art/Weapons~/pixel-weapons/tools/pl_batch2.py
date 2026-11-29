"""Batch 2: dormant indicator (edit) + shot flight loop (animate, 4 frames) for picked drawings.
usage: pl_batch2.py Ship:var:ind_idx:shot_idx ..."""
import sys, os
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
import swlib
from pl_ships import SHIPS
swlib.CAP = 1000

def centred(im, size=64):
    bb = im.getbbox(); a = im.crop(bb); out = Image.new('RGBA', (size, size))
    out.alpha_composite(a, ((size - a.width) // 2, (size - a.height) // 2)); return out

def jobs(spec):
    ship, var, ind, shot = spec.split(':')
    s = SHIPS[ship]; R = f'{swlib.RAW}/{ship}'
    out = []
    if not os.path.exists(f'{R}/dormant_{ind}_0.png'):
        out.append(('edit', ship, f'dormant_{ind}', Image.open(f'{R}/ind_full_{ind}.png').convert('RGBA'), s['dormant']))
    if not os.path.exists(f'{R}/shotloop_{shot}_f0.png'):
        out.append(('anim', ship, f'shotloop_{shot}', centred(Image.open(f'{R}/shot_{shot}.png').convert('RGBA')), s['shot_anim'] + ', seamless loop, same size and position'))
    return out

def run(j):
    kind, ship, tag, im, text = j
    try:
        if kind == 'edit': r = swlib.edit(ship, tag, [im], text)
        else: r = swlib.animate(ship, tag, im, text, frames=4)
        return f'{ship} {tag}: {len(r)}'
    except Exception as e:
        return f'{ship} {tag}: ERROR {e}'

if __name__ == '__main__':
    js = [j for sp in sys.argv[1:] for j in jobs(sp)]
    with ThreadPoolExecutor(4) as ex:
        for r in ex.map(run, js): print(r, flush=True)
