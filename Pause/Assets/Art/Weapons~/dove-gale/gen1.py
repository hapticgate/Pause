"""Dove Gale Wings FX: PixelLab drawings (generate-image-v2, Dove weapon art as style reference)."""
import sys
sys.path.insert(0, '/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/sw')
import swlib
from concurrent.futures import ThreadPoolExecutor
from PIL import Image
swlib.START = swlib.gens(); swlib.CAP = 120
STYLE = Image.open(__import__('os').path.join(__import__('os').path.dirname(__import__('os').path.abspath(__file__)), '..', 'pixel-weapons', 'Dove', 'ind_full_9.png'))
T = (' Crisp neon pixel art for a 2D space shooter, glowing light, hard stepped glow bands, thin elegant strokes, no thick dark outline,'
     ' palette: white and silver, pale teal and turquoise, warm gold, a little cyan. No pink, no magenta, no purple, no green. Transparent background.')
JOBS = [
 ('seg', (128, 64), 'A sweeping crescent gust of wind arcing left to right across the image like the leading edge of a great bird wing:'
  ' three layered thin translucent curved wind bands of white and pale teal, the front band with a bright white leading edge and a fine gold hairline,'
  ' swirling wind streak lines curling off the ends, two small glowing white feathers peeling off the trailing edge. Mostly empty inside, airy.' + T),
 ('shot', (64, 64), 'A deflected energy bullet flying straight UP: a small glowing white-gold orb at the top wrapped in a spiralling teal wind ribbon,'
  ' a slim tapering tail of white and teal wind streak lines and one small white feather trailing below it. Vertical, slim, centred.' + T),
 ('deflect', (64, 64), 'A wind deflection shimmer: a thin circular whirl of swirling teal and white wind lines spiralling round an empty centre,'
  ' bright gold glints and four small white feather ticks around it, like a gust catching and turning a bullet. Centred.' + T),
]
def run(j):
    tag, size, prompt = j
    try: return tag, len(swlib.gen('DoveGale', tag, prompt, size, style=STYLE))
    except Exception as e: return tag, 'ERROR ' + str(e)
with ThreadPoolExecutor(3) as ex:
    for r in ex.map(run, JOBS): print(r, flush=True)
print('spent', swlib.spent())
