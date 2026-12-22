import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
import concurrent.futures as cf
def L(n): return Image.open(RAW+'/'+n+'_0.png').convert('RGBA')
bar=L('ring_bar_c33'); glyph=L('ring_glyph_c55'); gap=L('ring_gap_c77')
jobs=[lambda: anim('ring_bar_anim',bar,'the cobalt energy bar crackles: pale blue sparks flicker along its length and jump to new places, the ice-white core pulses brighter then dimmer, the shape and size stay exactly the same',4,seed=5),
      lambda: anim('ring_glyph_anim',glyph,'the ring rune pulses: the ice-white ring brightens and dims, the bronze bell ticks stay still, the shape and size stay exactly the same',4,seed=6)]
with cf.ThreadPoolExecutor(2) as ex: list(ex.map(lambda j:j(),jobs))
