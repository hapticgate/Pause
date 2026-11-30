"""Verdant v1 "The Highland Edge" (Autumn Canopy): the story loop's placement data from its class map (verdant1_class.png, the plan in class colours).
mask.txt (64 x 292: W water, O open meadow, B painted feature, C forest) and the keep-out discs: a greedy cover of everything but the FREE ground
(build_data.cover, wrapped both ways), plus the terraces' own 'beasts' disc (the herd's glade). Nothing random.
FREE ground (where the wildfires and the launch sites may stand): the unbroken autumn forest of the plateau (its broadleaf and its evergreen stands)
and of the valley floor. Everything else is the story's painted place: the Edge (cliff, talus, its shadow), the West Ridge, the Crown, the rivers,
the Tarn and its larches, the oxbow, the falls and the pool, the stair, shrine and gatehouse, the intake, channel, aqueduct and Ravine, the terraces.
The installed tile is the plan as drawn (no roll): VerdantTuning.StartV[1] puts the run's first view over the Tarn and the plateau's forest."""
import json, sys, collections, numpy as np
from build_data import *
lab=load('verdant1',['jungle','suburb','dense','water','meadow'])
yy,xx=np.mgrid[0:H,0:W]
def cell(ys,xs):
    if (lab[ys,xs]=='water').mean()>=.6: return 'W'
    if (lab[ys,xs]=='meadow').mean()>=.9: return 'O'
    if (lab[ys,xs]=='built').mean()>=.25: return 'B'
    return 'C'
free=np.isin(lab,['jungle','suburb','dense'])
TERRACES=dict(x=450.0,y=1100.0,r=150.0)
terr=((xx-TERRACES['x'])**2+(yy-TERRACES['y'])**2)<=TERRACES['r']**2
region=~free&~terr
lines=cells(cell)
discs=cover(region,pad=7,rmin=40,stop=.003)
def kind(d):
    x,y=d['x'],d['y']
    if x<200 and not (1500<y<2000): return 'ridge'
    if x>520: return 'edge'
    if 2280<y<2760: return 'crown'
    if 2850<y<3420: return 'tarn'
    if 420<y<880: return 'aqueduct'
    if 880<=y<1330: return 'terraces'
    return 'river'
discs=[dict(x=d['x'],y=d['y'],r=d['r'],kind=kind(d)) for d in discs]
discs.append(dict(kind='beasts',**TERRACES))
open('verdant1_mask.txt','w').write('\n'.join(lines)+'\n')
json.dump(discs,open('verdant1_discs.json','w'))
print(len(discs),'discs',collections.Counter(''.join(lines)),'free share',round(float(free.mean()),3),collections.Counter(d['kind'] for d in discs))
if len(sys.argv)>1: overlay('verdant1',sys.argv[1],lines,discs,'verdant1_overlay.png')
