import sys; sys.path.insert(0,'/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Attacks/Spire~/src~')
from plw import *
def L(n): return Image.open(RAW+'/'+n+'.png').convert('RGBA')
b=L('ring_bar_c22_0')
for s in (31,32):
    anim(f'ring_bar2_anim_s{s}',b,'the cobalt energy bar crackles: pale blue sparks flicker and jump along its length, the ice-white core pulses brighter then dimmer, the two pale bronze end caps stay clearly visible and exactly the same, the shape and size stay exactly the same',4,seed=s)
