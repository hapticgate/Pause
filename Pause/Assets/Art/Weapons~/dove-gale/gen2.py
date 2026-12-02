import sys
sys.path.insert(0, '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/sw')
import swlib
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
swlib.START = swlib.gens(); swlib.CAP = 80
R = swlib.RAW + '/DoveGale/'
segA = Image.open(R + 'seg_2.png').convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
segB = Image.open(R + 'seg_3.png').convert('RGBA').transpose(Image.FLIP_TOP_BOTTOM)
shot = Image.open(R + 'shot_0.png').convert('RGBA')
JOBS = [
 ('segA', segA, 'the wind streaks flow along the curved gust from left to right and ripple, the small feathers flutter and drift away, glints slide along the gold edge, looping'),
 ('segB', segB, 'the wind streaks flow along the curved gust from left to right and ripple, the small feathers flutter and drift away, glints slide along the gold edge, looping'),
 ('shotA', shot, 'the teal wind ribbon spirals around the glowing orb, the orb pulses, the feather tail flutters, looping'),
]
def run(j):
    tag, im, act = j
    try: return tag, len(swlib.animate('DoveGale', tag, im, act, frames=8))
    except Exception as e: return tag, 'ERROR ' + str(e)
with ThreadPoolExecutor(3) as ex:
    for r in ex.map(run, JOBS): print(r, flush=True)
print('spent', swlib.spent())
