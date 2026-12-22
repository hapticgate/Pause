import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
def L(n): return Image.open(RAW+'/'+n+'.png').convert('RGBA')
r=edit('jet_flare_src',L('src_steamtip'),'a round burst of steam seen from above: a ring of billowing white and pale-grey steam puffs radiating outward from a bright ice-white centre, with cobalt-blue shading in the shadows, roughly circular and symmetrical, crisp pixel art',(128,128),seed=41)
if r: anim('jet_flare_anim',r[0],'the burst of steam grows: the puffs swell and push outward from the centre, the bright ice-white core flares, the shape stays roughly circular',6,seed=42)
