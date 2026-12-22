import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
import concurrent.futures as cf
def L(n): return Image.open(RAW+'/'+n+'.png').convert('RGBA')
J=[]
J.append(lambda: anim('strike_col_anim',L('strike_col_c102_0'),'the column of light crackles as it slams down: the ice-white core flares and the cobalt body pulses, forked blue lightning jumps along its edges to new places each frame, rivet studs glint, the shaft keeps exactly the same width and straight shape',6,seed=21))
J.append(lambda: anim('strike_glyph_anim',L('strike_glyph_src_0'),'the lane warning marker blinks: the ice-white corner brackets flash bright then dim, the dotted ring pulses, the bronze rivet and arrow stay still; shape and size stay exactly the same',4,seed=22))
J.append(lambda: anim('post_anim',L('post_src_0'),'the little cobalt-blue lamp on top of the pylon blinks on bright and glowing then dims nearly dark; everything else stays perfectly still',4,seed=23))
J.append(lambda: edit('wave_gap_src',L('src_gap'),'a down-pointing arrow chevron in ice-white and cobalt-blue with two curling gusts of wind swirling either side of it, symmetrical, a marker for the gap in a band of wind; crisp pixel art',(96,96),seed=24))
with cf.ThreadPoolExecutor(3) as ex: list(ex.map(lambda j:j(),J))
