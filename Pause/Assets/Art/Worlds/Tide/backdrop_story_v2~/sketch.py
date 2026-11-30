"""Tide v2 (story redo): the Greyling Field -- layout sketch. Hand-set coordinates only (no noise, no random).
python3 sketch.py <out.png>   (run with PYTHONPATH=../../src~/story_sketch)"""
import math, sys
from kit import *
from kit import _cm
# (OUTER = SOUND: the Outer Water is the same deep water the Sound runs out into, so the plan draws no edge between them)
SOUND=(6,24,27); OUTER=SOUND; LANE=(10,36,38); EDGE=(20,62,58); BANK=(34,92,80); SHALLOW=(62,134,108); SAND=(150,146,104)
KELP=(52,74,44); REEF=(88,120,84); RUST=(150,78,50); STEEL=(110,112,108); YELLOW=(176,150,64); WHITE=(206,206,196); CONC=(140,140,130)
AMBER=(255,190,70); FLARE=(255,120,40); PIPE=(196,188,150); SHEEN=(132,126,140,140); GUANO=(226,226,214)
P=Plan(OUTER)
# the Sound's centre line: the supply route (and the flight lane); it drifts a little, never a ruler line
cx=periodic([0,500,1000,1500,2000,2500,3000,3500],[452,436,470,486,446,424,462,470])
def hw(y):      # the Sound's half-width: open at the ends, narrowest between Marta and the Kestrel (the Narrows)
    y=y%H
    if 1900<=y<=2500: return 92
    if y<1900: return 92+(1900-y)*.11
    return 92+(y-2500)*.12
def cw(y,d=0): return cx(y)-hw(y)-d
def ce(y,d=0): return cx(y)+hw(y)+d
# ---- swell of the Outer Water (Tide's own sea paint; the loop's seam lies in it)
for y in list(range(3700,4096,46))+list(range(10,620,46)):
    for x0 in (60,300,560,760):
        k=(y//46+x0)%3*30
        P.line(spline([(x0+k,y),(x0+k+50,y-10),(x0+k+110,y+2)]),(40,92,86),1.6)
# ---- the banks, by depth: each bank is ONE smooth outline (rounded tips, never a ruler cut where it ends in the open sea), and its
#      depth bands are that outline's own insets (distance inside it): the drop-off, then the bank, then the pale bank top
from scipy.ndimage import distance_transform_edt as _edt
def bank(outline, top):
    m=Image.new('L',P.im.size,0); md=ImageDraw.Draw(m)
    for q in P._each(outline): md.polygon(q,fill=255)
    a=np.asarray(m)>0
    d=_edt(np.pad(a,((0,0),(40,40)),mode='edge'))[:,40:-40]/S        # texels inside the outline (the side edges run on under the rails)
    lay=np.asarray(P.im).copy()
    for lo,col in ((0,EDGE),(26,BANK),(top,SHALLOW)):
        lay[d>lo]=_cm(col)[:3]
    P.im=Image.fromarray(lay); P.d=ImageDraw.Draw(P.im,'RGBA')
# the West Bank (640 .. 3650): its south tip curls round toward the Sound's mouth, its north tip ends in a rounded spit
west=[(cw(y),y) for y in range(700,3561,20)]+spline([(cw(3580),3580),(cw(3610)-26,3612),(196,3640),(110,3650),(30,3632),(-40,3600)])[1:]
west+=[(-40,700)]+spline([(-40,690),(40,640),(130,628),(cw(660)-14,650),(cw(700),700)])[1:-1]
bank(west,64)
# the sandbar Tern grounded on (awash at low water)
P.poly(spline([(110,2960),(230,2930),(320,3020),(330,3150),(250,3230),(130,3210),(80,3100)],True),SAND)
# the East Shoal (1380 .. 3440)
east=[(ce(y),y) for y in range(1440,3381,20)]+spline([(ce(3400),3400),(ce(3420)+30,3428),(760,3446),(860,3440),(940,3420)])[1:]
east+=[(940,1380)]+spline([(940,1370),(860,1360),(770,1372),(ce(1410)+8,1404),(ce(1440),1440)])[1:-1]
bank(east,70)
# ---- deep water: the Anchorage (the Sound and the Outer Water are the plan's ground colour)
P.poly(spline([(ce(1350,-4),1350),(760,1340),(908,1320),(908,640),(700,600),(ce(800,-10),800),(ce(1100,-6),1100)],True),SOUND)
# sand waves across the banks, square to the tidal stream (which runs along the Sound)
for y in range(900,3460,70):
    for x0,x1 in ((10,cw(y,40)),(ce(y,40),890)):
        if x1-x0<60 or (x0>500 and not 1500<y<3300): continue
        P.line(spline([(x0,y),((x0+x1)/2,y-8),(x1,y+2)]),(90,150,118) if x0<400 else (84,140,112),1.1)
# the Kelp Flats: the West Bank's north end, a natural reef of kelp
for (a,b,r) in ((70,930,46),(150,1010,40),(80,1110,52),(200,1150,36),(120,1250,44),(60,1370,38),(190,1340,30),(110,1480,40)):
    P.poly(oval(a,b,r,r*.7,(a*7)%40),KELP)
# ---- 2  Tern: the jack-up that never got there, on the sandbar, legs up; its tow wire to the tug Brisk, sunk in the Sound
tx,ty=205,3080
tern=[(tx,ty-70),(tx+78,ty+52),(tx-78,ty+52)]
P.poly([(x+6,y+8) for x,y in tern],(10,30,30,150)); P.poly(tern,YELLOW,(30,30,30),1.2)
P.poly(box(tx-8,ty+4,60,36),STEEL,(30,30,30),.8); P.poly(box(tx+26,ty+30,30,22),(196,190,170),(30,30,30),.8)
for (lx,ly) in tern: P.circle(lx,ly,11,RUST,(20,20,20),1); P.circle(lx,ly,4,(30,30,30))
for (a,b) in ((tx-40,ty+40),(tx-20,ty+46),(tx+50,ty+40)): P.poly(oval(a,b,6,3,10),(120,110,96),(40,40,40),.5)   # seals on the deck
tug=(cx(3330)-30,3330)
P.line(spline([(tx+60,ty+60),(300,3200),(360,3270),(tug[0]-20,tug[1]-10)]),(170,170,150),1.2,dash=(6,4))
P.poly(rot([(tug[0]-30,tug[1]-10),(tug[0]+22,tug[1]-10),(tug[0]+34,tug[1]),(tug[0]+22,tug[1]+10),(tug[0]-30,tug[1]+10)],tug[0],tug[1],-30),(22,56,56),(60,110,104),1)
# ---- 3  Marta (production, the flare still burning) and the Quarters, joined by a bridge
mx,my=690,2560
P.poly(box(mx+10,my+12,128,96,-8),(10,30,30,160)); P.poly(box(mx,my,128,96,-8),STEEL,(30,30,30),1.2)
for (a,b) in rot([(mx-56,my-40),(mx+56,my-40),(mx+56,my+40),(mx-56,my+40)],mx,my,-8): P.circle(a,b,8,RUST,(20,20,20),1)
P.poly(box(mx-20,my-6,40,40,-8),(120,120,112),(30,30,30),1); P.line([(mx-38,my-24),(mx-2,my+12)],(90,90,86),1.2); P.line([(mx-2,my-24),(mx-38,my+12)],(90,90,86),1.2)  # the derrick
P.poly(box(mx+36,my-20,34,26,-8),YELLOW,(30,30,30),.8); P.line([(mx+36,my-20),(mx+80,my-60)],YELLOW,3)                                 # crane
boom=[(mx+52,my+40),(mx+112,my+128)]; P.line(boom,(150,150,140),4); P.circle(*boom[1],12,FLARE,(120,40,10),1); P.circle(*boom[1],5,(255,220,120))
qx,qy=704,2300
P.poly(box(qx+8,qy+10,96,80,-4),(10,30,30,160)); P.poly(box(qx,qy,96,80,-4),(150,150,140),(30,30,30),1.2)
for (a,b) in rot([(qx-40,qy-32),(qx+40,qy-32),(qx+40,qy+32),(qx-40,qy+32)],qx,qy,-4): P.circle(a,b,7,RUST,(20,20,20),1)
P.circle(qx-10,qy-10,24,(96,118,84),(220,220,200),1.4); P.circle(qx-10,qy-10,9,None,(220,220,200),1)       # the helideck, grown over, the H fading
P.poly(box(qx+26,qy+16,34,30,-4),(176,88,60),(30,30,30),.8)
for (a,b) in ((qx-30,qy+22),(qx+28,qy-22),(qx+4,qy+30),(qx-36,qy-26),(qx+36,qy+34),(qx+16,qy-34)): P.circle(a,b,4,GUANO)   # the gull colony
P.line([(mx-6,my-48),(qx+4,qy+40)],(160,156,146),5); P.line([(mx-6,my-48),(qx+4,qy+40)],(90,90,86),1.4)     # the bridge
# ---- 4  the export pipeline: from Marta's riser north along the East Shoal, broken at the Kink, off the east edge to the shore
pipe=spline([(mx-50,my+30),(612,2440),(600,2200),(616,2040),(642,1990)])
pipe2=spline([(652,1968),(690,1800),(760,1620),(840,1520),(910,1480)])
for seg in (pipe,pipe2):
    P.line(seg,(30,40,36),5.5); P.line(seg,PIPE,3)
for i in range(4,len(pipe)-2,6): a=pipe[i]; P.poly(box(a[0],a[1],12,7,0),CONC,(30,30,30),.5)      # concrete mattresses
for i in range(3,len(pipe2)-2,6): a=pipe2[i]; P.poly(box(a[0],a[1],12,7,0),CONC,(30,30,30),.5)
P.poly(box(646,1980,24,18,30),(10,30,30,190))                              # the scour hole round the break
# anchor drag scar that broke it: from the Sound edge across the shoal to the Kink
P.line(spline([(ce(2080,-6),2080),(590,2040),(630,2000)]),(18,50,48),2.5,dash=(5,4))
# ---- 5  the Kestrel: toppled in the storm, lying on the West Bank, a reef now
kx,ky=cw(2060,6),2060
for k in range(4): P.circle(kx-10+(k%2)*22,ky-14+(k//2)*26,6,RUST,(20,20,20),1)        # its stumps at the bank edge
jk=rot([(kx-300,ky-28),(kx-30,ky-28),(kx-30,ky+28),(kx-300,ky+28)],kx-30,ky,38)
P.poly([(x+6,y+8) for x,y in jk],(10,30,30,150)); P.poly(jk,(70,96,76),(30,30,30),1.2)
for t in range(1,9):                                                            # the jacket's lattice
    a=rot([(kx-30-t*30,ky-28),(kx-30-t*30,ky+28)],kx-30,ky,38); P.line(a,RUST,1.6)
    a=rot([(kx-30-t*30,ky-28),(kx-60-t*30,ky+28)],kx-30,ky,38); P.line(a,(120,70,50),1)
dk=rot([(kx-360,ky-44),(kx-292,ky-44),(kx-292,ky+44),(kx-360,ky+44)],kx-30,ky,38)
P.poly(dk,(110,104,92),(30,30,30),1.2)                                          # the deck at its foot, broken off and tilted
for (a,b,r) in ((kx-160,ky-110,30),(kx-230,ky-180,34),(kx-100,ky-20,24),(kx-250,ky-120,26),(kx-60,ky-80,20)):
    P.poly(oval(a,b,r,r*.7,20),REEF)                                           # reef and kelp grown over it
# ---- 6  the storage tanker Merrow at its mooring buoy in the Anchorage; the fisher's home
bx,by=692,1310
P.circle(bx,by,12,(200,80,50),(20,20,20),1.2); P.circle(bx,by,4,AMBER)
tk=rot([(bx-30,by-360),(bx+30,by-360),(bx+30,by-60),(bx,by-34),(bx-30,by-60)],bx,by,10)
P.poly([(x+7,y+9) for x,y in tk],(4,18,20,160)); P.poly(tk,(120,62,48),(20,20,20),1.2)
P.line(rot([(bx,by-36),(bx,by-12)],bx,by,10),(40,40,40),3)                     # the hawser and hose to the buoy
for k in range(1,7): P.line(rot([(bx-22,by-60-k*38),(bx+22,by-60-k*38)],bx,by,10),(96,56,44),1.2)
P.poly(box(*rot([(bx,by-320)],bx,by,10)[0],52,34,10),WHITE,(30,30,30),1)        # the deckhouse at the stern
sx,sy=rot([(bx,by-320)],bx,by,10)[0]; P.circle(sx+10,sy,3,AMBER)
P.poly(oval(sx-30,sy-48,6,13,10),(196,184,150),(20,20,20),.6)                 # the fisher's boat at the stern ladder
# ---- 1  the supply route: channel buoy pairs (red west, green east), one red adrift on the West Bank at the Narrows
for y in (3640,3150,2700,1460,700):
    P.circle(cw(y,-8),y,5,(200,70,50),(20,20,20),.8); P.circle(ce(y,-8),y,5,(60,160,90),(20,20,20),.8)
P.circle(ce(2080,-8),2080,5,(60,160,90),(20,20,20),.8); P.circle(cw(2140,40),2190,5,(200,70,50),(20,20,20),.8)
# ---- 7  the gun barges: whoever holds the field now has moored four floating gun pontoons in the open water, where the field has no deck --
#      off the field's entrance (two, either side of the way in), in the Sound's south reach below Tern, in its north mouth inside the
#      buoys (holding the way into the Narrows), and on the north approach. Each is a
#      rusted steel pontoon (its deck clear in the middle for the gun), moored fore and aft
BARGES=[(300,3830,-8),(610,3890,6),(470,3000,4),(470,1600,3),(470,300,-5)]
for (gx,gy,ga) in BARGES:
    P.poly([(x+5,y+7) for x,y in box(gx,gy,96,72,ga)],(4,18,20,160)); P.poly(box(gx,gy,96,72,ga),STEEL,(30,30,30),1.2)
    P.poly(box(gx,gy,82,58,ga),(96,92,86),None,0)
P.snapshot()
# ---- sketch-only marks (not in the plan the painter gets): the sheen (a live overlay) and the flood's arrows
for k,(a,b) in enumerate(((636,1950),(628,1900),(612,1850),(596,1790),(584,1730))):   # the sheen, carried north by the flood
    P.poly(oval(a,b,10+k*5,16+k*6,-12),SHEEN)
# current arrows: the flood running north up the Sound
for y in (3420,2850,2240,1650,1000):
    a=(cx(y)-50,y+30); b=(cx(y)-50,y-30); P.line([a,b],(90,150,140),1.4); P.line([(b[0]-6,b[1]+10),b,(b[0]+6,b[1]+10)],(90,150,140),1.4)
# ---- the flight lane
P.line([(cx(y),y) for y in range(0,H+1,20)],(255,225,60,210),2.2,dash=(16,14))
def site(x,y,kind):
    col={'life':(120,220,255),'pad':(255,120,90),'piece':(255,255,255)}[kind]
    P.circle(x,y,34,None,col+(200,),1.2)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    elif kind=='life': P.poly(oval(x,y,12,6),col,(0,0,0),1)
    else: P.poly(box(x,y,16,16),col,(0,0,0),1)
for x,y,k in ((260,3800,'life'),(640,3900,'life'),(420,180,'life'),(200,420,'pad'),(700,3760,'pad'),(600,4040,'piece'),(160,3980,'piece'),
              (700,360,'piece'),(300,560,'life'),(cx(2900)+40,2900,'piece')):
    site(x,y,k)
for n,x,y in ((1,cx(3500)+60,3500),(2,205,2970),(3,690,2660),(4,700,1760),(5,140,1890),(6,780,1100),(7,110,1180),(8,450,3900)):
    P.mark(n,x,y)
P.name('OUTER WATER',448,3980,26,(170,220,210)); P.name('THE SOUND  (the supply route)',cx(2700)-10,2860,17,(255,225,60),90)
P.name('WEST BANK',120,2560,22); P.name('EAST SHOAL',800,2900,20); P.name('THE ANCHORAGE',660,700,20); P.name('KELP FLATS',130,1580,20)
P.name('TERN',205,3190,18); P.name('MARTA',600,2620,18); P.name('THE QUARTERS',704,2380,16); P.name('THE KINK',560,2000,16)
P.name('KESTREL',150,1950,18); P.name('MERROW',780,960,18); P.name('THE NARROWS',cx(2200),2120,16,(255,225,60)); P.name('to the shore',840,1440,15,(220,210,170))
leg=[(1,'The supply route (the Sound).','The deep channel the supply boats ran, between the West Bank and the East Shoal: the deepest, darkest, emptiest water, buoyed red and green. One red buoy has dragged onto the bank at the Narrows. The flood tide runs north up it.'),
(2,'Tern + the tug Brisk.','A jack-up being towed out when the storm came: the tow parted, the tug sank in the Sound (a dim shape on the bed), Tern drove onto the sandbar and stuck, legs up. Seals haul out on its deck.'),
(3,'Marta + the Quarters.','The production platform: derrick, crane, the flare boom. One well never quite died; the flare still burns (the set\'s one fire). A bridge runs to the Quarters, whose grown-over helideck is a gull colony.'),
(4,'The export pipeline + the Kink.','From Marta\'s riser north along the shoal under concrete mattresses, off the east edge to the shore. At the Kink a dragged anchor broke it: a scour hole and a thin sheen carried north by the flood.'),
(5,'The Kestrel.','Toppled by the storm: its stumps at the bank edge, its lattice lying across the West Bank, the deck broken off at its foot. Reef and kelp have taken it; fish school in it; the fisher works it.'),
(6,'The Merrow at the Anchorage.','The storage tanker, still on its mooring buoy, swung north by the flood. An old hand of the field lives in its deckhouse: one lit window, his boat at the stern ladder.'),
(7,'The Kelp Flats.','The West Bank\'s north end: a natural kelp reef on the shallow sand.'),
(8,'The Outer Water.','Open deep sea at both ends: the loop closes in it. The whales, mantas and launch sites stay out here.'),
(None,'Flight lane',((255,225,60),'the Sound: the route the supply boats ran.')),
(None,'Depth',(SHALLOW,'pale jade = bank top, shallow;')),(None,'',(BANK,'mid = bank;')),(None,'',(EDGE,'dark = the drop-off;')),(None,'',(SOUND,'black-green = the Sound, the Anchorage, the Outer Water.')),
(None,'',(SAND,'pale sand = the sandbar, awash at low water.')),
(None,'Prop sites',((255,255,255),'ringed: oval = whale / manta water; diamond = elite launch pad; square = a lone piece (buoy, vent, wreck). All on open deep water, each ring its keep-out.')),
]
notes=['Nothing is stamped: every rig is a different rig with its own story; the pipeline, buoys and wire are single connected lines.',
'Live (the alive pass): Marta\'s flare; red aircraft-warning lights on Marta\'s derrick and crane, the Quarters and Tern\'s legs; the buoys and the mooring buoy blinking; surf at the rig legs; gulls over the Quarters; the sheen at the Kink; the fisher\'s boat at the Kestrel.',
'The dark side strips are hidden under the game\'s side rails: nothing important sits there.']
P.save(sys.argv[1],'TIDE v2  The Greyling Field  -  layout sketch v1','Top-down plan of the whole 896 x 4096 ground loop at GroundZoom .49 (tile .98). A plan, not the art: the art will be painted in Tide\'s palette from this.',leg,notes,cut=1600)
