import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
import concurrent.futures as cf
def L(n): return Image.open(RAW+'/'+n+'.png').convert('RGBA')
col=L('strike_col_c102_0').crop((0,0,128,256)); col.save(RAW+'/src_column.png')
J=[]
J.append(lambda: anim('strike_col_anim',col,'the column of light crackles as it slams down: the ice-white core flares and the cobalt body pulses, forked blue lightning jumps along its edges to new places each frame, rivet studs glint, the shaft keeps exactly the same width and straight shape',6,seed=21))
J.append(lambda: anim('wave_gap_anim',L('wave_gap_src_0'),'the arrow marker blinks: the ice-white glow flashes bright then dims, the wind curls on both sides flutter, the arrow stays still',4,seed=25))
with cf.ThreadPoolExecutor(2) as ex: list(ex.map(lambda j:j(),J))
