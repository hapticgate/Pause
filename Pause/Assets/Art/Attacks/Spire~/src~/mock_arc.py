# quick mock of AttackArcSpan's painted drawing (tiles of 1.6 u, thickness .8, posts lifted) for the review sheet
import sys
from PIL import Image
RES='/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Resources/Attacks/Spire'; BG='/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/Pause/Assets/Art/Backgrounds/Resources/Worlds/Spire/Backdrop3'
at=Image.open(RES+'/spire_attack_arc.png').convert('RGBA')
arcs=[at.crop((i*256,0,i*256+256,64)) for i in range(4)]
posts=[at.crop((i*64,64,i*64+64,160)) for i in range(2)]
tile=Image.open(BG+'/v3/mid.png').convert('RGBA'); tile2=Image.open(BG+'/v2/mid.png').convert('RGBA')
out=Image.new('RGB',(900,520))
for bi,t in enumerate((tile,tile2)):
    for yy in range(0,520,t.height):
        for xx in range(0,450,t.width): out.paste(t.convert('RGB'),(xx+bi*450,yy))
ppu=128
for bi in range(2):
    for k,(L,y) in enumerate(((2.2,120),(4.4,260),(.8,400))):
        n=max(1,-(-int(L*100)//160)); sx=L/n/2
        x0=40+bi*450; 
        for i in range(n):
            s=arcs[(i+bi*2)&3]
            w=int(256*sx); h=int(64*.8)
            im=s.resize((max(1,w),h),Image.NEAREST)
            out.paste(im,(int(x0+ i*L/n*ppu*.5*1.0*2/2*1)+0, y-h//2),im) if False else None
            out.paste(im.convert('RGB'),(int(x0+i*(L/n)*ppu*0.9) , y-h//2),im)
        for px,pf in ((x0,0),(x0+int(L*ppu*0.9),1)):
            p=posts[(pf+bi)&1]
            out.paste(p.convert('RGB'),(px-32,y-48-int(.17*ppu*-1)+0),p)
out.save('/Volumes/DeveloperStorage/workspaces/Pause/ws-spire-elites-wire/reviews/spire-elites-wire/attacks/arc_mock.png')
