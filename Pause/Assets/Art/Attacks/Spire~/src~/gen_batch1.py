import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
import concurrent.futures as cf
def L(n): return Image.open(RAW+'/'+n+'.png').convert('RGBA')
TAIL=' Hi-res pixel art game attack effect on a transparent background, hard pixel edges, no outline, no pink, no red, no green, no yellow.'
ps=key('press_stamp'); ring=key('carillon_toll')
J=[]
for s in (101,102):
    J.append(lambda s=s: gen(f'strike_col_c{s}','a vertical column of light dropping straight down, seen from the side: a straight shaft with a bright ice-white core and a cobalt-blue body, thin pale-blue crackle sparks along its edges, a few small pale bronze rivet studs flashing along the shaft, the lower end narrows to a rivet point; the shaft is about 56 pixels wide, centred, filling the image from the very top to the very bottom, no ground, no background.'+TAIL,(128,384),[ps,ring],seed=s))
J.append(lambda: anim('strike_burst_a',ps,'the rivet slams into the ground: a white flash explodes, the shockwave rings and radial cracks spread outward fast, debris flies, then the flash fades and only cracks and drifting dust remain; the brass rivet head sinks away',6,seed=7))
J.append(lambda: anim('strike_burst_b',ps,'impact: a bright ice-white flash blooms from the centre and a cobalt shockwave expands in a ring with sparks, then it thins out and fades to faint cracks',6,seed=8))
J.append(lambda: edit('strike_glyph_src',Image.open(RAW+'/ring_glyph_c55_0.png').convert('RGBA'),'turn this ring into a square lane warning marker seen from above: four corner brackets of ice-white and cobalt-blue light, a thin dotted cobalt ring inside them, and a small pale bronze rivet head in the middle with a down arrow; keep it symmetrical and crisp',(128,128),seed=9))
J.append(lambda: anim('jet_body',L('src_steam'),'the jet of steam blasts down and billows: the white-hot core streak shimmers, the puffy edges roll and boil outward, the cone keeps the same shape and width',6,seed=10))
J.append(lambda: anim('jet_nozzle',L('src_nozzle'),'the steam pressure builds: the jet from the nozzle gets thicker and larger, bigger puffs burst out of it, the brass nozzle stays still',6,seed=11))
J.append(lambda: anim('jet_tip',L('src_steamtip'),'the cloud of steam rolls and spreads out: puffs billow outward and thin into wisps that drift apart',6,seed=12))
J.append(lambda: anim('wave_body',L('src_wind'),'the wind streaks flow rightward: the long light lines slide and ripple along the band, the eddy curls spin and drift, scraps of canvas flutter; the band keeps the same shape and size',6,seed=13))
J.append(lambda: anim('gap_blink',L('src_gap'),'the chevron arrow marker blinks: its ice-white glow flashes bright then dims, the shape stays still',4,seed=14))
J.append(lambda: anim('arc_bolt',L('src_bolt'),'the lightning arc crackles: the zig-zag bolt jumps to a new jagged path each frame, sparks flicker, the ice-white core flares, the bolt stays inside the same area',6,seed=15))
J.append(lambda: edit('post_src',L('src_post'),'a tall upright electrical pylon post seen from the front and above, planted on the ground: a wide pale bronze brass foot plate with rivets at the bottom, a slim gunmetal steel mast, a ceramic ice-white insulator stack with rings, and a small glowing cobalt-blue lamp on top; symmetrical, crisp.',(96,128),seed=16))
with cf.ThreadPoolExecutor(3) as ex: list(ex.map(lambda j:j(),J))
