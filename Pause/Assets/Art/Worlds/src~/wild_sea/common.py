import math
from kit import *
COL={'pad':(255,120,90),'life':(120,220,255),'decal':(150,255,150),'bird':(255,255,255),'trace':(255,170,40),'piece':(230,140,255)}
def site(P,x,y,kind,r=30):
    col=COL[kind]
    P.circle(x,y,r,None,col+(230,),1.6)
    if kind=='pad': P.poly([(x,y-10),(x+10,y),(x,y+10),(x-10,y)],col,(0,0,0),1)
    elif kind=='life': P.circle(x,y,8,col,(0,0,0),1)
    elif kind=='decal': P.poly(box(x,y,14,14),col,(0,0,0),1)
    elif kind=='bird': P.line([(x-10,y-2),(x-4,y-7),(x,y-1),(x+4,y-7),(x+10,y-2)],col,2.4)
    elif kind=='piece': P.poly([(x,y-10),(x+9,y+7),(x-9,y+7)],col,(0,0,0),1)
    else: P.poly(box(x,y,14,14,45),col,(0,0,0),1)
def zone(P,pts,kind):
    P.poly(pts,COL[kind]+(28,)); P.line(pts+[pts[0]],COL[kind]+(230,),2,dash=(10,7))
def arrow(P,x,y,deg,L,col,w=3):
    a=math.radians(deg); ex,ey=x+L*math.cos(a),y+L*math.sin(a)
    P.line([(x,y),(ex,ey)],col,w)
    for s in (150,-150):
        b=a+math.radians(s); P.line([(ex,ey),(ex+14*math.cos(b),ey+14*math.sin(b))],col,w)
KEY=(None,'Placement key',((230,140,255),'dashed area = where the game may deal (purple: pieces / landmarks; blue: whales etc.; red: launch sites); ring + diamond = launch site; blue dot = dealt animals; green square = designed site decal; white wings = alive-pass birds; orange = the one human trace. Everything else stays empty on purpose.'))
