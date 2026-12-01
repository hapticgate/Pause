"""Verdant v2 "Hullhaven, the Landing Delta": the story loop's placement data from its class map (verdant2_class.png, the plan in class colours).
mask.txt (64 x 292: W water, O open meadow, B painted feature, C forest) and the keep-out discs: a greedy cover of everything but the FREE ground
(build_data.cover, wrapped both ways), plus the commons' own 'beasts' disc (the herd's glade). Nothing random.
FREE ground (where the wildfires -- peat fires -- and the launch sites may stand): the low peat BACKSWAMP forest away from the river (class 'dense'),
and the one natural clearing in the levee forest of Hullhaven Island's tail. Everything else is the story's painted place: the river and its arms,
the levees, the marshes, the mere, the karst and its post, the paddies, the commons, the Furrow, the wreck, Hullhaven, the dyke, the splay, the
drowned polders, the pump house, the fishing camp and the weir.
The installed tile is the plan as drawn (no roll): VerdantTuning.StartV[2] puts the run's first view over the Narrows and the delta's head."""
import json, sys, collections, numpy as np
from build_data import *
lab=load('verdant2',['jungle','suburb','dense','water','meadow','terrace'])
yy,xx=np.mgrid[0:H,0:W]
def cell(ys,xs):
    if (lab[ys,xs]=='water').mean()>=.6: return 'W'
    if (lab[ys,xs]=='meadow').mean()>=.9: return 'O'
    if (lab[ys,xs]=='built').mean()>=.25: return 'B'
    return 'C'
peat=(lab=='dense')
tail=((xx-470)/120.)**2+((yy-2160)/110.)**2<=1                     # the island tail's clearing (a launch site's room), levee forest there
free=peat|(tail&np.isin(lab,['jungle','suburb']))
# the peat that lies inside a painted feature's surroundings is not free: the karst's foot, the fishing camp's walk, the weir
for cx,cy,rx,ry in ((240,500,190,210),(350,3650,70,110),(650,3625,70,60)):
    free&=~(((xx-cx)/rx)**2+((yy-cy)/ry)**2<=1)
COMMONS=dict(x=397.0,y=1160.0,r=122.0)
commons=((xx-COMMONS['x'])**2+(yy-COMMONS['y'])**2)<=COMMONS['r']**2
region=~free&~commons
lines=cells(cell)
discs=cover(region,pad=7,rmin=30,stop=.0002)   # rmin 30 (was 34): the ragged lagoon shores (2026-11-30) need many small discs; 34 px ones ate the peat round them
def kind(d):
    x,y=d['x'],d['y']
    if y<780 and x<470: return 'karst'
    if y<900 or y>3330: return 'river'
    if y<1300: return 'paddies'
    if y<2050 and 260<x<720: return 'hullhaven'
    if y<2450: return 'river'
    if x>470: return 'polders'
    if x<330: return 'mere'
    return 'river'
discs=[dict(x=d['x'],y=d['y'],r=d['r'],kind=kind(d)) for d in discs]
discs.append(dict(kind='beasts',**COMMONS))
open('verdant2_mask.txt','w').write('\n'.join(lines)+'\n')
json.dump(discs,open('verdant2_discs.json','w'))
print(len(discs),'discs',collections.Counter(''.join(lines)),'free share',round(float(free.mean()),3),collections.Counter(d['kind'] for d in discs))
if len(sys.argv)>1: overlay('verdant2',sys.argv[1],lines,discs,'verdant2_overlay.png')
