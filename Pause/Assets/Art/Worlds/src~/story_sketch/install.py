"""Install a story loop into the game's Resources: python3 install.py <tide|verdant|frost> <graded tile.png>
(the tile: paint/<world>/mid_graded.png, or the bake's tile for a world with props baked on top). Data from <world>_data.py."""
import sys, os, json, shutil, numpy as np
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
REPO=os.environ.get('REPO','/Users/sina/Developer/Pause/.claude/ws-backdrop-stories')
A=REPO+'/Pause/Assets/'; R=A+'Art/Backgrounds/Resources/Worlds/'
W,H=896,4096; S=1080*.98/896
def tile(src,dst):
    im=Image.open(src).convert('RGB'); assert im.size==(W,H)
    a=np.dstack([np.asarray(im),np.full((H,W),255,np.uint8)])
    Image.fromarray(a,'RGBA').save(dst,optimize=True); return np.asarray(im)
def half(rgb,dst,size=(448,2048)):
    Image.fromarray(rgb).resize(size,Image.LANCZOS).convert('RGBA').save(dst,optimize=True)
def blank(dst):
    im=Image.open(dst); Image.new('RGBA',im.size,(0,0,0,0)).save(dst,optimize=True)
def tide(src):
    d=R+'Tide/Backdrop3/v3/'; m=A+'Art/Worlds/Tide/placement_r3~/'
    tile(src,d+'mid.png')
    shutil.copyfile(HERE+'/tide_mask.txt',d+'mask.txt')
    keep=json.load(open(HERE+'/tide_discs.json'))
    json.dump(dict(sheetW=4,sheetH=4,sprites=[],tileW=W,tileH=H,S=S,frames=8,overlays=[],keepouts=keep),open(d+'overlays.json','w'),separators=(',',':'))
    json.dump(dict(units='tile texels (896 x 4096, y down, wraps); screen px = texels * 1080*.98/896',keepouts=keep),open(m+'keepout_tide_v3.json','w'))
    json.dump(dict(world='tide',layout=3,tile='Art/Worlds/Tide/backdrop_story_v3~ (the story loop) -> Tide/Backdrop3/v3/mid.png',S=S,
                   units='site_texel = tile texels; *_screen_px = px from the tile top-left on a 1080 px wide screen (texel * S)',overlays=[]),open(m+'install_tide_v3.json','w'))
    json.dump({},open(m+'overlays_src_v3.json','w'))
    blank(d+'flow.png')        # the current streaks drift over the whole ground: none over a drowned city (nothing moving passes over a painted roof)
def verdant(src):
    d=R+'Verdant/Backdrop3/v3/'
    ROLL=1820      # verdant data.py's ROLL: the plan's rows rolled down so the jungle band lies just above a run's first view
    Image.fromarray(np.roll(np.asarray(Image.open(src).convert('RGB')),ROLL,axis=0)).save(HERE+'/_v_rolled.png')
    rgb=tile(HERE+'/_v_rolled.png',d+'mid.png'); half(rgb,d+'sky.png')
    shutil.copyfile(HERE+'/verdant_mask.txt',d+'mask.txt')
    ov=json.load(open(d+'overlays.json'))
    for o in ov['overlays']: o['y']=(2752+ROLL)%H       # the last lifter's beacon rides with the ground
    json.dump(ov,open(d+'overlays.json','w'))
    json.dump(dict(keepouts=json.load(open(HERE+'/verdant_discs_final.json'))),open(d+'keepout.json','w'))
# Frost v2's regrade (2026-11-29, CI: "Frost/v2/mid under gameplay contrast guard as drawn (lum 0.275 <= .24)"): finish.py matched the old tile's lane
# median / p90 but left the loop's mean value at .167 against the old tile's .125, and FrostTuning.Brightness lifts it to .275 as drawn. One value
# curve v' = v^1.15 (hue and saturation kept, lamps at 1 stay 1) brings the mean to .129 and the drawn luminance to .226 (v1 draws .222). The
# designed sites' decals (frost_install_sites.py) are windows of this tile: they take the same curve, so their rings stay congruent.
FROST_GAMMA=1.15
def frost_regrade(a8, g=FROST_GAMMA):
    a=a8.astype(np.float64)/255; rgb=a[...,:3]; v=rgb.max(-1)
    k=np.where(v>1e-6,np.power(np.maximum(v,1e-6),g)/np.maximum(v,1e-6),1.0)
    out=a8.copy(); out[...,:3]=np.clip(np.rint(rgb*k[...,None]*255),0,255).astype(np.uint8); return out
def frost(src):
    d=R+'Frost/Backdrop3/v2/'
    tile(src,d+'mid.png')
    a=frost_regrade(np.asarray(Image.open(d+'mid.png').convert('RGBA'))); Image.fromarray(a,'RGBA').save(d+'mid.png',optimize=True); rgb=a[...,:3]
    # sky / far lie under the opaque loop: the same ground at half size, a step dimmer each (the old layers' medians: .11 / .14 against the mid's .165)
    half((rgb*.85).astype(np.uint8),d+'far.png'); half((rgb*.67).astype(np.uint8),d+'sky.png')
    shutil.copyfile(HERE+'/frost_mask.txt',d+'mask.txt')
    blank(d+'flow.png')        # the floe strip drifts over the whole ground: Port Halvard's floes are painted where the sea is
if __name__=='__main__': globals()[sys.argv[1]](sys.argv[2])
