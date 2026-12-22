import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
import concurrent.futures as cf
ring=key('carillon_toll')
TAIL=' Hi-res pixel art game attack effect on a transparent background, hard pixel edges, no outline, no pink, no red, no green, no yellow.'
jobs=[]
for s in (11,22,33):
    jobs.append(lambda s=s: gen(f'ring_bar_c{s}','one single straight horizontal bar of light seen from above, pointed lens-shaped tapered ends: a thin ice-white core line, a cobalt-blue body, a few small pale bronze rivets and a pale bronze end cap at each tip, a short crackle of pale blue sparks along it, like a segment of a bronze bell shockwave.'+TAIL,(128,64),[ring],seed=s))
for s in (44,55):
    jobs.append(lambda s=s: gen(f'ring_glyph_c{s}','a circular warning rune on the ground seen from above: a thin ring of ice-white and cobalt-blue dashes with eight small pale bronze bell-shaped ticks around it, empty centre, symmetrical.'+TAIL,(128,128),[ring],seed=s))
for s in (66,77):
    jobs.append(lambda s=s: gen(f'ring_gap_c{s}','a small bracket-shaped chevron marker pointing down, pale bronze with an ice-white inner edge and a cobalt-blue glow, marking the gap in a ring, symmetrical.'+TAIL,(128,128),[ring],seed=s))
with cf.ThreadPoolExecutor(3) as ex: list(ex.map(lambda j:j(),jobs))
