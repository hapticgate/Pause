import json, numpy as np, sys
from build_data import *
lab=load('tide',['sea','channel','bay','mud','shallow'])
yy=np.mgrid[0:H,0:W][0]
# open water where something may lie at anchor: the bay and the lagoon (one water, over the wrap), the Crescent's bay, the dock basin.
# (the plan's sea colour inside the city is the gaps between its banks -- the moat's reaches, the delta's side channels: not a roadstead)
roads=(yy>3575)|(yy<300)
water=(lab=='bay')|((lab=='sea')&roads)
# the mask's W is every texel that IS water (the roadstead, the bays, the channel, the drowned streets over the shallows): what may lie where is
# decided by the keep-out discs, which cover the whole city but the channel
maskw=(lab=='sea')|(lab=='bay')|(lab=='channel')|(lab=='shallow')
maskw|=(yy>3590)|(yy<300)      # the roadstead, bank to bank
# STORY ZONES (2026-11-30): the shipping channel through the city STAYS open water (mask W): it is the harbour city's road -- craft lie
# moored along it, the low pass's gun platforms float in it (GroundCannons: Tide's water fallback) and the Altitude dive needs pinned pieces
# on water in view (AltitudeChangeTest; Ember v2 failed exactly this with its water cut). The dealt clusters are what makes it story-driven:
# sea only (vessels at anchor, buoys, a slick, an eddy), no vents or flare stacks (TideTuning.ClusterWeights v3).
delta=~roads
def cell(ys,xs):
    return 'W' if maskw[ys,xs].mean()>=.9 else 'C'
lines=cells(cell)
# keep-outs: everything of the drowned city (the shallows, the mudbanks, every roof, quay and mole) -- all but the open water and the channel
region=~(water|(lab=='channel')|((lab=='sea')&roads))
region&=~((yy>3590)|(yy<300))      # the roadstead is open water from bank to bank: nothing is painted in it (the plan's channel buoys were stamped out of the art)
from scipy.ndimage import binary_opening
region=binary_opening(region,iterations=2)     # hairlines of the plan (construction ticks, the weirs' stake lines) are not structures
discs=cover(region,pad=8,rmin=18,stop=.0002)
def kind(d):
    y=d['y']; x=d['x']
    if y<840 and y>300: return 'delta'
    if y<1560: return 'terraces' if x<448 else 'towers'
    if y<2400: return 'oldtown' if x<448 else 'newquarter'
    if y<3440: return 'crescent' if x<448 else 'docklands'
    return 'mole'
for i,d in enumerate(discs): d['i']=i; d['kind']=kind(d)
discs=[dict(i=d['i'],kind=d['kind'],x=d['x'],y=d['y'],r=d['r']) for d in discs]
open('tide_mask.txt','w').write('\n'.join(lines)+'\n')
json.dump(discs,open('tide_discs.json','w'))
import collections; print(len(discs),'discs',collections.Counter(''.join(lines)))
if len(sys.argv)>1: overlay('tide',sys.argv[1],lines,discs,'tide_overlay.png')
