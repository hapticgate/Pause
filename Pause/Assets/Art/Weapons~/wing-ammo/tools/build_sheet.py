"""Picked PixelLab munitions (picks.json, <Ship>/ammo_<n>.png) -> Resources/Weapons/WingAmmo.png (WingAmmoArt's layout).
usage: build_sheet.py <wing-ammo dir> <out png>"""
import json, sys, os
from PIL import Image
KEYS=["NeonComet","VoltViper","SolarFang","CrimsonHalo","IonLancer","JadePhantom","GoldWarden","Lightning","Ligher","Paranoid","Ninja","Saboteur","UFO","Dove","Turtle","Paragon"]
C=72; COLS=10
GHOST_EDGE=(118,128,176,255); GHOST_FILL=(34,38,66,200)
def solid(px,x,y,w,h): return 0<=x<w and 0<=y<h and px[x,y][3]>=128
def prep(im):
    im=im.convert('RGBA'); px=im.load()
    for y in range(im.height):          # hard alpha: no soft edges at the cell's pixel density
        for x in range(im.width):
            r,g,b,a=px[x,y]; px[x,y]=(r,g,b,255) if a>=128 else (0,0,0,0)
    bb=im.getbbox(); art=im.crop(bb)
    assert art.width<=C-4 and art.height<=C-4, (art.size)
    cell=Image.new('RGBA',(C,C),(0,0,0,0)); cell.alpha_composite(art,((C-art.width)//2,(C-art.height)//2)); return cell
def edge(px,x,y):
    return any(not solid(px,x+dx,y+dy,C,C) for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)))
def ghost(cell):
    px=cell.load(); g=Image.new('RGBA',(C,C),(0,0,0,0)); q=g.load()
    for y in range(C):
        for x in range(C):
            if solid(px,x,y,C,C): q[x,y]=GHOST_EDGE if edge(px,x,y) else GHOST_FILL
    return g
def fill(cell,k):
    bb=cell.getbbox(); top=bb[3]-round((bb[3]-bb[1])*k)
    g=ghost(cell); px=cell.load(); q=g.load()
    for y in range(top,C):
        for x in range(C):
            if px[x,y][3]: q[x,y]=px[x,y]
    return g
def glint(cell,i):
    """a 2 px white band at -45 degrees, stepping down the body (three positions)"""
    bb=cell.getbbox(); h=bb[3]-bb[1]; o=cell.copy(); px=o.load(); src=cell.load()
    c=bb[1]+h*(.22+.28*i)
    for y in range(C):
        for x in range(C):
            if src[x,y][3] and not edge(src,x,y):
                d=(y-c)+(x-C/2)*.6
                if -1.<=d<1.: px[x,y]=(255,255,255,255)
                elif 1.<=d<2.:
                    r,g,b,a=px[x,y]; px[x,y]=((r+255)//2,(g+255)//2,(b+255)//2,255)
    return o
def white(cell):
    o=Image.new('RGBA',(C,C),(0,0,0,0)); px=cell.load(); q=o.load()
    for y in range(C):
        for x in range(C):
            if px[x,y][3]: q[x,y]=(255,255,255,255)
    return o
def glow(cell):
    """two hard rings just outside the silhouette: full white, then half"""
    px=cell.load(); o=Image.new('RGBA',(C,C),(0,0,0,0)); q=o.load()
    def near(x,y,r):
        return any(solid(px,x+dx,y+dy,C,C) for dx in range(-r,r+1) for dy in range(-r,r+1) if abs(dx)+abs(dy)<=r)
    for y in range(C):
        for x in range(C):
            if px[x,y][3]: continue
            if near(x,y,1): q[x,y]=(255,255,255,255)
            elif near(x,y,2): q[x,y]=(255,255,255,130)
    return o
def main(d,out):
    picks=json.load(open(f'{d}/picks.json'))
    sheet=Image.new('RGBA',(C*COLS,C*len(KEYS)),(0,0,0,0))
    for r,k in enumerate(KEYS):
        cell=prep(Image.open(f'{d}/{k}/ammo_{picks[k]}.png'))
        cells=[cell,glint(cell,0),glint(cell,1),glint(cell,2),ghost(cell),fill(cell,.25),fill(cell,.5),fill(cell,.75),white(cell),glow(cell)]
        for c,im in enumerate(cells): sheet.alpha_composite(im,(c*C,r*C))
    sheet.save(out)
if __name__=='__main__': main(sys.argv[1],sys.argv[2])
