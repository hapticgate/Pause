"""Verdant v4 "Night Forest" (wild redo): The Sinkhole Forest -- the layout sketch of the 896 x 4096 loop, every shape hand-placed from the
story (no noise, no random). Old-growth forest on a limestone plateau at night: no river on the surface -- one runs underground, and its
course shows as a chain of sinkholes (cenotes) where the cave roof fell in, one stretch where it runs in the open, and shallow dells along
the rock's joints.   python3 sketch.py <out layout png>   (CLEAN_PLAN=<png> writes the bare plan)"""
import math, sys, os
sys.path.insert(0, os.environ.get('KIT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src~', 'story_sketch')))
from kit import *
CANOPY=(30,58,56); TONES=[(34,66,60),(26,52,52),(40,74,64),(30,60,62),(22,46,48),(36,70,58)]; CROWN_E=(14,30,32)
WATER=(36,86,104); WATER_D=(18,46,60); WALL=(120,126,118); WALL_D=(70,76,74); MOSS=(52,86,62); FUNGUS=(120,230,200)
MEADOW=(66,92,70); DELL=(22,42,44); STONE=(150,156,146); STONE_D=(80,86,82); LAMP=(255,196,110); MOON=(190,214,220)
P=Plan(CANOPY)
u=periodic([0,600,1200,1800,2400,3000,3600],[520,470,500,470,540,450,500])          # the underground river's course (it flows south)
# ---- the canopy: closed old-growth crowns, moonlit on their upper-left -----------------------------------------------------------
if CLASSMAP is None:
    for y in range(-20,H+20,18):
        for x in range(-10+(9 if (y//18)%2 else 0),910,18):
            c=TONES[(x*3+y*7)//18%6]; P.circle(x,y,8.6,c,CROWN_E,1); P.circle(x-2.6,y-2.6,3.2,tuple(min(255,v+22) for v in c))
# ---- the Stone Forest: a band of bare limestone pinnacles where the soil is gone (west, lower half) ------------------------------
SF=spline([(80,2960),(200,2990),(230,3300),(190,3640),(90,3660),(60,3300)],True)
P.poly(SF,STONE_D)
for y in range(2990,3640,22):
    for x in range(78+(11 if (y//22)%2 else 0),228,22):
        xs=[a for a,b in SF]
        if 70<x<215 and 2990<y<3640: P.poly([(x,y-12),(x+7,y+6),(x-7,y+6)],STONE,(50,56,54),1)
# ---- the dells: shallow sinks along the rock's joints (two straight fracture lines), forest dipping into each -------------------
for (a,b,n) in (((140,380),(380,1240),4),((650,2650),(830,3250),3),((300,3700),(150,4300),3)):
    for i in range(n):
        t=(i+.5)/n; x=a[0]+(b[0]-a[0])*t; y=a[1]+(b[1]-a[1])*t; r=26+(i*7)%12
        P.circle(x,y,r,DELL,(10,24,26),1.2); P.circle(x-r*.25,y-r*.25,r*.45,(30,56,56))
# ---- the blowdowns: two clearings where a storm from the west felled the trees in rows (open ground) ----------------------------
for (x,y) in ((360,700),(380,3350)):
    P.poly(oval(x,y,70,46,-8),(58,70,58),(20,32,30),1.2)
    for k in range(-3,4): P.line([(x-40,y+k*11),(x+40,y+k*11+12)],(96,84,66),2.6)
# ---- the glade: an old sinkhole that filled with soil -- the one meadow ------------------------------------------------------
G=(240,1700)
P.poly(oval(*G,96,130,6),MEADOW,(20,36,30),1.4); P.poly(oval(G[0]-20,G[1]-24,50,70,6),(84,112,84))
# ---- the cenotes along the river: cave roofs fallen in, sheer walls, water far down ---------------------------------------------
def cenote(y,r,ry=None):
    x=u(y); ry=ry or r
    P.poly(oval(x+6,y+8,r+10,ry+10),(8,18,20,150))
    P.poly(oval(x,y,r+8,ry+8),MOSS); P.poly(oval(x,y,r,ry),WALL_D)
    P.poly(oval(x-r*.12,y-ry*.12,r*.98,ry*.98,0,40,-20,110),WALL)                                # the moonlit inner wall (lower right faces the moon)
    P.poly(oval(x+r*.08,y+ry*.08,r*.72,ry*.72),WATER,WATER_D,1.2)
    for k in range(5): a=math.radians(20+k*30); P.circle(x+r*.86*math.cos(a),y+ry*.86*math.sin(a),2.6,FUNGUS)   # glow fungus on the shaded wall
for (y,r,ry) in ((300,38,38),(900,54,50),(1500,112,104),(3600,44,44)): cenote(y,r,ry)
cenote(2880,58,52); cenote(2960,46,42)                                                          # the uvala: two cenotes run together
# the karst window: the river runs in the open for a stretch -- out of a cave mouth in a cliff, south to a swallow hole
kw=[(u(y),y) for y in range(2160,2521,10)]
a=offset(kw,30); b=offset(kw,-30); P.poly(a+b[::-1],WALL_D); a=offset(kw,22); b=offset(kw,-22); P.poly(a+b[::-1],MOSS)
a=offset(kw,12); b=offset(kw,-12); P.poly(a+b[::-1],WATER)
P.poly(oval(u(2160),2156,26,12),(12,14,16)); P.poly(oval(u(2525),2528,18,10),(12,14,16))       # the cave mouth (rising) and the swallow hole (sinking)
P.line([(u(y)-4,y) for y in range(2200,2500,10)],(120,170,180),1.2)
# ---- the Old Mother: one emergent giant tree on the Great Cenote's rim --------------------------------------------------------
OM=(u(1500)+142,1400)
P.circle(OM[0]+10,OM[1]+12,62,(6,14,16,150)); P.circle(*OM,60,(44,82,64),(14,30,26),1.4)
for k in range(7): a=math.radians(k*51); P.circle(OM[0]+30*math.cos(a)-6,OM[1]+30*math.sin(a)-6,18,(56,98,74))
# ---- the one human trace: a cave explorers' camp on the Great Cenote's west rim, a lantern, a rope ladder down the wall ----------
CP=(u(1500)-150,1470)
P.poly(box(CP[0],CP[1],22,16,-10),(120,104,78),(30,26,20),1.2); P.circle(CP[0]+18,CP[1]+4,4,LAMP)
P.line([(CP[0]+20,CP[1]+10),(u(1500)-96,1500)],(180,160,120),1.6,dash=(4,3))
P.snapshot()
# ---- annotations ---------------------------------------------------------------------------------------------------------------
for x in (299,597): P.line([(x,0),(x,H)],(255,225,60,120),1.4,dash=(16,14))
P.line([(u(y),y) for y in range(-120,H+121,16)],(120,200,230,150),1.4,dash=(10,10))               # the hidden river's course (not painted)
def site(x,y): P.circle(x,y,36,None,(255,120,90,220),1.4); P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],(255,120,90),(0,0,0),1)
for x,y in ((360,700),(380,3350)): site(x,y)
def life(x,y,t,r=30): P.circle(x,y,r,(120,255,170,30),(120,255,170),1.4); P.name(t,x,y,13,(170,255,200))
life(G[0],G[1]+60,'FIREFLIES',50); life(u(2340)+60,2340,'FIREFLIES',40); life(u(1500),1640,'MIST + BATS',44); life(u(2880),2800,'MIST',30)
life(CP[0],CP[1]-40,'LANTERN',22); life(G[0],G[1]-60,'HERD',36); life(u(900)+80,900,'FUNGUS GLOW',30)
for pts in (spline([(620,200),(860,200),(860,1100),(620,1100)],True),spline([(560,3000),(860,3000),(860,3900),(600,3900)],True),spline([(120,500),(260,500),(260,1350),(120,1350)],True)):
    P.poly(pts,(255,120,40,30),(255,140,60),1.4)
for n,x,y in ((1,u(1500)+20,1560),(2,u(2340)+46,2400),(3,u(2920)+90,2920),(4,u(900)-80,900),(5,G[0]+110,G[1]),(6,OM[0]+70,OM[1]),(7,CP[0]-40,CP[1]+20),(8,150,3300),(9,260,800),(10,360,640)):
    P.mark(n,x,y)
P.name('HIDDEN RIVER (dashed, not painted)',u(3200)+40,3200,12,(160,220,240),90)
leg=[(1,'The Great Cenote.','The biggest sinkhole on the river: a sheer round shaft of pale limestone, mossy rim, dark water far below, a cave mouth in its wall where the bats live. Moonlight falls on its lower-right inner wall.'),
(2,'The karst window.','The one stretch where the river runs in the open: it comes out of a cave mouth in the rock, runs south between mossy walls and sinks again into a swallow hole.'),
(3,'The uvala.','Two cenotes run together into one long sink.'),
(4,'The cenote chain.','Smaller cenotes along the river\'s course, wherever the cave roof fell in. Every hole of water in the picture is on the river\'s line; nowhere else.'),
(5,'The glade.','An old sinkhole that filled with soil long ago: the forest\'s one meadow, moonlit. The herd grazes here at night.'),
(6,'The Old Mother.','One emergent giant tree on the Great Cenote\'s rim, its crown far above the canopy (its roots drink from the cenote).'),
(7,'The explorers\' camp.','The one human trace: a small tent and a lit lantern on the Great Cenote\'s west rim, a rope ladder down the wall. Someone is down in the caves.'),
(8,'The Stone Forest.','A patch of bare limestone pinnacles where the soil has washed into the caves: pale, sharp, moonlit.'),
(9,'The dells.','Shallow sinks lined up along the rock\'s straight joints (three lines); the forest dips into each.'),
(10,'The blowdowns.','Two clearings where a storm from the west laid the trees down in rows: the only open ground in the forest.'),
(None,'Canopy',(CANOPY,'closed old-growth crowns, blue-green under the moon.')),
(None,'Water',(WATER,'only in the cenotes and the window.')),
(None,'Flight lane',((255,225,60),'the middle third (dashed): canopy, the cenote chain, the Great Cenote.')),
(None,'Launch sites',((255,120,90),'the two blowdowns.')),
(None,'Wildfire range',((255,140,60),'unbroken canopy away from every sinkhole.')),
(None,'Life sites',((120,255,170),'where the alive pass lives (reasons in the story\'s placement table).'))]
notes=['Natural logic: on limestone the water goes underground. One hidden river; every opening onto it (cenotes, the window, the uvala) lies on its one course; the dells follow the rock\'s joints; nothing else breaks the canopy.',
       'Night: a moon from the upper left; the only warm light is the camp\'s lantern; the cold glows are fireflies and fungus.',
       'No ruined towers, waterfalls, crashed ship, karst stamp or outposts (the old tile\'s motifs are gone). The dark side strips are hidden under the game\'s side rails.']
P.save(sys.argv[1],'VERDANT v4  Night Forest: the Sinkhole Forest  -  layout sketch v1','Top-down plan of the whole 896 x 4096 loop, at night. A plan, not the art.',leg,notes,lanecol=(150,230,200))
