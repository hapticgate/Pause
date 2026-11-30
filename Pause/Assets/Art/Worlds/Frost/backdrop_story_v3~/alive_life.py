"""Frost v3 "Jernberg": the small LIFE the story names, as 8-frame pixel-art effects for story_sketch/alive_fx.py (registered into fx.KIND):
the caribou grazing on the tailings, the ravens on the headframe, the ducks on the warm lead, the fox mousing at its den, spindrift blowing
off the summit ridge and the pit rim. Each animal is a few hard pixels seen from straight above, at its fixed spot (nothing wanders off its
box); every frame keeps opaque pixels. Hand-set offsets, no random."""
import math, numpy as np
F=8
def _new(fh,fw): return np.zeros((fh,fw)), np.zeros((fh,fw,3))
def _put(a,col,x,y,c,al=1.):
    h,w=a.shape; x,y=int(round(x)),int(round(y))
    if 0<=x<w and 0<=y<h: a[y,x]=max(a[y,x],al); col[y,x]=c
def caribou(c, spots=((.18,.3),(.36,.44),(.52,.26),(.66,.56),(.42,.72),(.8,.4)), body=(.44,.37,.29), pale=(.80,.78,.72), dark=(.20,.17,.15)):
    """a small herd grazing (seen from straight above, light from the upper left): each animal a 5 x 3 brown body (~5 texels: a caribou's
    two metres) with a pale rump and pale neck, a dark head; heads go down to graze and come up in turn; one takes a step and back"""
    fh,fw=c.shape[:2]; out=[]
    for f in range(F):
        a,col=_new(fh,fw)
        for i,(px,py) in enumerate(spots):
            x=px*fw+(1 if (i==3 and 2<=f<6) else 0); y=py*fh
            for dx in range(1,6): _put(a,col,x+dx,y+3,(0,0,0),.35)                              # shadow
            for dx in range(5):
                for dy in range(3): _put(a,col,x+dx,y+dy,body)
            for dy in range(3): _put(a,col,x-1,y+dy,pale)                                       # the pale rump (they face right)
            _put(a,col,x+4,y,pale); _put(a,col,x+4,y+1,pale)                                    # the pale neck
            up=((f+i*3)%F)<3
            if up:                                                                               # head up, looking round, antlers
                _put(a,col,x+5,y,dark); _put(a,col,x+6,y,dark); _put(a,col,x+5,y-1,pale,.8); _put(a,col,x+6,y-1,pale,.8)
            else: _put(a,col,x+5,y+2,dark); _put(a,col,x+6,y+3,dark)                           # head down in the lichen
        out.append(np.dstack([col,a]))
    return out
def ravens(c, spots=((.35,.45),(.6,.4),(.5,.62)), color=(.07,.07,.09), shade=(.20,.20,.24)):
    """ravens perched on the headframe's beams: 2 x 2 black birds; one at a time opens its wings and shuffles"""
    fh,fw=c.shape[:2]; out=[]
    for f in range(F):
        a,col=_new(fh,fw)
        for i,(px,py) in enumerate(spots):
            x,y=px*fw,py*fh
            for dx in (0,1):
                for dy in (0,1): _put(a,col,x+dx,y+dy,color)
            _put(a,col,x+2,y,shade)                                                              # the beak
            if (f-i*3)%F in (1,2):
                for k in (1,2): _put(a,col,x-k,y+(k==2),color); _put(a,col,x+1+k,y+(k==2)+1,color)
        out.append(np.dstack([col,a]))
    return out
def ducks(c, spots=((.3,.25),(.5,.4),(.42,.6),(.6,.75)), body=(.20,.22,.20), cheek=(.78,.80,.78), ripple=(.55,.62,.68)):
    """ducks wintering on the warm lead: dark 2 x 2 bodies paddling against the slow current (a pixel up and back), a pale V ripple behind"""
    fh,fw=c.shape[:2]; out=[]
    for f in range(F):
        a,col=_new(fh,fw)
        for i,(px,py) in enumerate(spots):
            ph=(f+i*2)%F; x=px*fw; y=py*fh-(1 if ph<4 else 0)
            for dx in (0,1):
                for dy in (0,1): _put(a,col,x+dx,y+dy,body)
            _put(a,col,x+1,y-1,cheek)
            r=2+(ph%4)
            _put(a,col,x-r+1,y+1+r,ripple,.6); _put(a,col,x+r,y+1+r,ripple,.6)
        out.append(np.dstack([col,a]))
    return out
def fox(c, den=(.4,.6), body=(.62,.38,.20), dark=(.16,.12,.10), pale=(.86,.84,.80)):
    """a red fox mousing by its den in the spoil heap: it stands, listens, leaps forward and dives nose-first into the snow, backs out
    (a 4 x 2 body, ~3 texels, a long brush with its white tip, dark legs and ears)"""
    fh,fw=c.shape[:2]; out=[]
    pose=[0,0,1,2,3,3,1,0]                                                                       # 0 stand, 1 crouch, 2 leap, 3 dived
    for f in range(F):
        a,col=_new(fh,fw); x,y=den[0]*fw,den[1]*fh; p=pose[f]
        for dx in (-3,-2): _put(a,col,x+dx,y+2,dark); _put(a,col,x+dx,y+3,dark)               # the den mouth
        if p==2: x+=4; y-=1
        if p==3: x+=6
        for dx in range(1,5): _put(a,col,x+dx,y+2,(0,0,0),.3)
        for dx in range(4): _put(a,col,x+dx,y,body); _put(a,col,x+dx,y+1,body)
        _put(a,col,x-1,y,body); _put(a,col,x-2,y+(0 if p<2 else 1),body); _put(a,col,x-3,y+(0 if p<2 else 1),pale)   # brush, white tip
        if p!=3: hy=y-1 if p==0 else y; _put(a,col,x+4,hy,body); _put(a,col,x+5,hy,body); _put(a,col,x+5,hy+1,pale); _put(a,col,x+4,hy-1,dark)
        else: _put(a,col,x+4,y,pale,.8); _put(a,col,x+5,y+1,pale,.8); _put(a,col,x+4,y-1,pale,.6)   # a puff of snow where it dived
        out.append(np.dstack([col,a]))
    return out
def spindrift(c, color=(.88,.92,.96), n=6, ang=0., length=.35, alpha=.7, rows=None):
    """snow blown off a crest: thin pale streaks running downwind across the box, each on its own row, a fixed pattern looping in 8 frames"""
    fh,fw=c.shape[:2]; out=[]; rows=rows or [(.15+.7*i/(n-1)) for i in range(n)]
    for f in range(F):
        a,col=_new(fh,fw)
        for i,ry in enumerate(rows):
            y=ry*fh; L=max(3,int(length*fw)); x0=((f/F+i*.37)%1.)*(fw+L)-L
            for k in range(L):
                al=alpha*(1-k/L)**.7; xx=x0+L-k
                _put(a,col,xx,y+math.sin((xx+i*7)*.25)*.6,color,round(al*4)/4)
        out.append(np.dstack([col,a]))
    return out
def register(fx):
    fx.KIND.update(caribou=caribou, ravens=ravens, ducks=ducks, fox=fox, spindrift=spindrift)
