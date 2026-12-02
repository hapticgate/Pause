"""The whole 896 x 4096 loop at in-game scale, as drawn (BackdropGrade's curve for the variant): two phone-screen-tall halves side by side.
python3 preview.py <world> <tile.png> <out.png> [title]"""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
def F(s,b=False): return ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s, index=1 if b else 0)
LIFT={'tide':.55,'verdant':.95,'frost':1.95}; TINT={'frost':.92}; CUT={'tide':2388,'verdant':1200,'frost':1620}
def drawn(a, w):
    k=LIFT[w]; v=a.max(-1); nv=1-np.power(np.clip(1-v,0,1),k); out=a*(nv/np.maximum(v,1e-4))[...,None]
    return np.clip(out*TINT.get(w,1),0,1)
def make(w, tile, out, title, graded=True):
    a=np.asarray(Image.open(tile).convert('RGB')).astype(float)/255
    if graded: a=drawn(a,w)
    a=np.roll(a,-CUT[w],axis=0); H,W=a.shape[:2]; S=1080*.98/W
    im=Image.fromarray((a*255).round().astype(np.uint8)).resize((int(round(W*S)),int(round(H*S))),Image.BILINEAR)
    hw=im.width; hh=im.height//2; PAD=30; TOP=110
    o=Image.new('RGB',(PAD*3+hw*2,TOP+hh+PAD),(16,18,22)); d=ImageDraw.Draw(o)
    d.text((PAD,22),title,font=F(44,True),fill=(255,255,255))
    d.text((PAD,74),'the whole ground loop at in-game scale (1 px = 1 phone px, 1080 px wide screen), as drawn in game.  LEFT: first half, the ship flies up.  RIGHT: continues from the top of the left; its top joins the left\'s bottom.',font=F(20),fill=(190,196,204))
    o.paste(im.crop((0,0,hw,hh)),(PAD,TOP)); o.paste(im.crop((0,hh,hw,hh*2)),(PAD*2+hw,TOP))
    o.save(out, quality=92); print(out,o.size)
if __name__=='__main__':
    make(sys.argv[1],sys.argv[2],sys.argv[3],sys.argv[4] if len(sys.argv)>4 else sys.argv[1], graded='--raw' not in sys.argv)
