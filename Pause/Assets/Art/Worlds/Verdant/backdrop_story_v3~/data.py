import json, numpy as np, sys
from build_data import *
lab=load('verdant',['jungle','suburb','dense','terrace','water','meadow'])
yy,xx=np.mgrid[0:H,0:W]
built=(lab=='built')|(lab=='terrace')
def cell(ys,xs):
    if (lab[ys,xs]=='water').mean()>=.6: return 'W'
    if (lab[ys,xs]=='meadow').mean()>=.9: return 'O'
    if built[ys,xs].mean()>=.25: return 'B'
    return 'C'
lines=cells(cell)
# free ground: the unbroken jungle, and the two open meadows that are not the crash field (the school field, the mall's car park).
# Everything else is the swallowed city -- its streets, roofs, highways, rails, the wet low ground it stood on, the suburbs' houses under the canopy.
fair=(yy>2690)&(yy<2890)&(xx>190)&(xx<400)
city=(yy>=790)&(yy<=3070)            # from the turbine interchange to the cloverleaf: the ring road and all inside it, river and banks included
free=((lab=='jungle')|((lab=='meadow')&~fair))&~city
school=(yy>680)&(yy<860)&(xx>140)&(xx<345)     # the school field: open ground, its roofless block and running track with it
free|=school
region=~free
discs=cover(region,pad=7,rmin=34,stop=.0002)
def kind(d):
    y=d['y']; x=d['x']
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
if len(sys.argv)>1: overlay('verdant',sys.argv[1],lines,discs,'verdant_overlay.png')
