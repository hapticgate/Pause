import json, numpy as np, sys
from build_data import *
lab=load('verdant',['jungle','suburb','dense','terrace','water','meadow'])
# THE ROLL: the installed tile is the plan rolled down ROLL texels (install.py rolls the art the same), so that the unbroken jungle straddles the
# top of a run's first view: its lower part is in the opening view (the opening wildfires have ground to burn), its upper part just above it (the first
# launch site has a clearing to stand in). Dealt from the plan's own row 0, the first screen and a half was all city: VerdantBackdropTest counted 122
# pieces over 200 seeded runs, then 200 with the band wholly above the view (a site each, no opening fire).
ROLL=2100
yy,xx=np.mgrid[0:H,0:W]
built=(lab=='built')|(lab=='terrace')
def cell(ys,xs):
    if (lab[ys,xs]=='water').mean()>=.6: return 'W'
    # the open meadows (the school field, the mall's car park) are written B, not O: a launch site may stand on them (VerdantTuning.Clearing takes
    # Built), a wildfire may not (Fire: Canopy | Open) -- grass on a playing field does not carry a canopy fire, and a fire dealt there laid its smoke
    # pall over the opening view's middle (VerdantShotVisibilityTest: the Bloom Queen's thorn at 3 px under it, VshotProbe CI run 46339200536)
    if (lab[ys,xs]=='meadow').mean()>=.9: return 'B'
    if built[ys,xs].mean()>=.25: return 'B'
    return 'C'
# free ground: the unbroken jungle, and the two open meadows that are not the crash field (the school field, the mall's car park).
# Everything else is the swallowed city -- its streets, roofs, highways, rails, the wet low ground it stood on, the suburbs' houses under the canopy.
fair=(yy>2690)&(yy<2890)&(xx>190)&(xx<400)
city=(yy>=790)&(yy<=3070)            # from the turbine interchange to the cloverleaf: the ring road and all inside it, river and banks included
free=((lab=='jungle')|((lab=='meadow')&~fair))&~city
school=(yy>680)&(yy<860)&(xx>140)&(xx<345)     # the school field: open ground, its roofless block and running track with it
free|=school
region=~free
lab=np.roll(lab,ROLL,axis=0); built=np.roll(built,ROLL,axis=0); region=np.roll(region,ROLL,axis=0); free=np.roll(free,ROLL,axis=0)
lines=cells(cell)
discs=cover(region,pad=7,rmin=34,stop=.0002)
def kind(d):
    y=(d['y']-ROLL)%H; x=d['x']
    if 950<y<2330: return 'downtown'
    if 2330<=y<2660: return 'river'
    if 2660<=y<3060: return 'southbank'
    if y>=3060 and y<3860: return 'southsuburb'
    if y<950 and y>240: return 'northsuburb'
    return 'highway'
discs=[dict(x=d['x'],y=d['y'],r=d['r'],kind=kind(d)) for d in discs]
open('verdant_mask.txt','w').write('\n'.join(lines)+'\n')
json.dump(discs,open('verdant_discs.json','w'))
import collections; print(len(discs),'discs',collections.Counter(''.join(lines)),'free share',round(float((free&(lab!='water')).mean()),3))
if len(sys.argv)>1:
    from PIL import Image as _I
    _I.fromarray(np.roll(np.asarray(_I.open(sys.argv[1]).convert('RGB')),ROLL,axis=0)).save('_v_rolled.png'); overlay('verdant','_v_rolled.png',lines,discs,'verdant_overlay.png')
