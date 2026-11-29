"""Batch 1: key drawings per ship (16 variants each at 64 px, trail at 32 px). usage: pl_batch1.py Ship [Ship...]"""
import sys, os
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
import swlib
from pl_ships import SHIPS, COMMON
swlib.CAP = 600
SW = swlib.SW
P = lambda n: Image.open(f'{SW}/refs/pcell/{n}_64.png')

def jobs(ship):
    s = SHIPS[ship]; hull = Image.open(f'{SW}/refs/hullcrop_{ship}.png')
    pal = f' Colours: {s["pal"]}.'
    out = []
    if not os.path.exists(f'{swlib.RAW}/{ship}/ind_full_0.png'):
        out.append(('ind_full', s['ind'] + pal + COMMON, (64, 64), P('charge15'), [(hull, f'colour palette only: {s["pal"]}')]))
    out += [
        ('shot', s['shot'] + pal + COMMON, (64, 64), P('shot0'), [(hull, f'colour palette only: {s["pal"]}')]),
        ('impact', s['impact'] + pal + COMMON, (64, 64), P('impact2'), []),
        ('flash', s['flash'] + pal + COMMON, (64, 64), P('muzzle1'), []),
        ('ring', s['ring'] + pal + COMMON, (64, 64), P('ring3'), []),
        ('trail', s['trail'] + pal + COMMON, (32, 32), P('trail0').resize((32, 32), Image.BOX), []),
    ]
    return [(ship,) + j for j in out if not os.path.exists(f'{swlib.RAW}/{ship}/{j[0]}_0.png')]

def run(j):
    ship, tag, prompt, size, style, refs = j
    try:
        ims = swlib.gen(ship, tag, prompt, size, style=style, refs=refs)
        return f'{ship} {tag}: {len(ims)}'
    except Exception as e:
        return f'{ship} {tag}: ERROR {e}'

if __name__ == '__main__':
    all_jobs = [j for sh in sys.argv[1:] for j in jobs(sh)]
    with ThreadPoolExecutor(4) as ex:
        for r in ex.map(run, all_jobs): print(r, flush=True)
