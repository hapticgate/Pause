import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
R=sys.argv[1]
F=lambda s: ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', s)
SW,SH=1080,2340
def screen(tiles, zoom, off, lift=1.0):
    # tiles: list of RGBA layers bottom->top, drawn at zoom share of the view width, repeated across and down
    out=Image.new('RGB',(SW,SH))
    for t in tiles:
        w=int(round(SW*zoom)); h=int(round(t.height*w/t.width))
        ts=t.resize((w,h),Image.BILINEAR)
        x0=(SW-w)//2
        while x0>0: x0-=w
        y0=-(off*w//t.width)%h-h
        y=y0
        while y<SH:
            x=x0
            while x<SW:
                out.paste(ts,(x,y),ts); x+=w
            y+=h
    if lift!=1.0:
        a=np.asarray(out).astype(float)/255; a=1-(1-a)**lift; out=Image.fromarray((a*255).astype('uint8'))
    return out
def sheet(name, title, tiles, zoom, offs, notes, lift=1.0):
    PAD=40; TXT=1500
    n=len(offs)
    im=Image.new('RGB',(PAD+(SW+PAD)*n+TXT, SH+200),(18,20,24)); d=ImageDraw.Draw(im)
    d.text((PAD,40),title,font=F(64),fill=(255,255,255))
    for i,o in enumerate(offs):
        s=screen(tiles,zoom,o,lift); x=PAD+i*(SW+PAD); im.paste(s,(x,150))
        d.rectangle((x,150,x+SW-1,150+SH-1),outline=(255,255,255),width=3)
        d.text((x+16,160),f'phone screen {i+1} (1080x2340), in-game scale',font=F(34),fill=(255,255,0))
    x=PAD+(SW+PAD)*n; y=170
    d.text((x,y),'Why it reads as a grid / mishmash',font=F(54),fill=(255,210,90)); y+=90
    for nline in notes:
        words=nline.split(); line=''; first=True
        for w in words:
            if d.textlength(line+' '+w,font=F(38))>TXT-80:
                d.text((x+(0 if first else 44),y),line,font=F(38),fill=(235,235,235)); y+=50; line=w; first=False
            else: line=(line+' '+w).strip()
        d.text((x+(0 if first else 44),y),line,font=F(38),fill=(235,235,235)); y+=80
    im=im.resize((im.width//2,im.height//2),Image.LANCZOS); im.save(name); print(name,im.size)
L=lambda p: Image.open(R+p).convert('RGBA')
sheet('diag/tide_v3_current.png','DIAGNOSIS  Tide v3 "Drowned Harbour City" (current)',[L('/Tide/Backdrop3/v3/mid.png')],.98,[900,2700],[
 '1.  One lattice everywhere. Every street is a canal on the same two diagonals at the same spacing, from the first block to the last. A city that grew over centuries never has one street pattern.',
 '2.  One building per cell. 30 blocks sit dead-centre in 30 identical diamonds, in two neat columns (x=204 and x=694), stepping every 204 px. It reads as a table, not a town.',
 '3.  Three block drawings stamped 26 times (block_a / b / c, some hue-shifted); the same mole stamped 6 times; the same two tower groups twice each, mirrored across the channel.',
 '4.  The channel is a ruler-straight dark stripe with a faint wobble. Nothing bends, nothing fronts onto it, no quay follows a shoreline.',
 '5.  No districts and no depth story: Old Town, docks and towers are the same cell with a different stamp. All ground is drowned to the same depth.',
 '6.  Landmarks do not say what happened. The bridge is one stamp in one cell; the hall is one stamp in one cell; nothing has fallen across anything, nothing is beached, nobody visibly lives here.',
 '7.  The loop is: grid, then bare sea. The city ends on a straight line across the tile.'])
v=L('/Verdant/Backdrop3/v3/mid.png')
sheet('diag/verdant_v3_current.png','DIAGNOSIS  Verdant v3 "overgrown ruined city" (current)',[v],.98,[900,2700],[
 '1.  It is a texture, not a city. One small motif (a roof block, a strip of road, a slab of teal water) is repeated a few hundred times across the whole 896 x 4096 tile. Every screen looks like every other screen.',
 '2.  The "highways" are short straight strips on one diagonal. They start nowhere and end nowhere, cross over each other without a junction, and never curve. No ramp, no interchange, no ring, no through route.',
 '3.  Water is scattered teal rectangles between the blocks, not a river: no banks, no flow, no bridges that cross anything.',
 '4.  No districts. There is no downtown, no suburb, no station, no stadium, no park; the same six-storey block is the only building.',
 '5.  Overgrowth is an even sprinkle of the same green tuft on everything. It is not thicker in the wet low ground or thinner on roads and towers, so it tells nothing about the terrain.',
 '6.  The only landmarks are two crashed-ship stamps dropped on top of the pattern. They sit on the texture, not in a place (no field, no furrow).',
 '7.  No flight lane: the pattern has the same contrast everywhere, so nothing guides the eye down the middle.'])
f=[L('/Frost/Backdrop3/v2/far.png'),L('/Frost/Backdrop3/v2/mid.png')]
sheet('diag/frost_v2_current.png','DIAGNOSIS  Frost v2 "coast + harbour" (current; ground tiles only, lifted as in game)',f,.49,[0,700],[
 '1.  The whole "coast" is one 448 x 896 tile, drawn at half the view width. It repeats TWICE across the screen and about 2.3 times down it: the same headland shows up five or six times in one view.',
 '2.  Because it must wrap on all four sides, there is no coastline at all. Land does not sit on one side and sea on the other: quays, cliffs and floes are islands sprinkled in black water.',
 '3.  Harbour parts with no harbour logic: basins that open to nothing, quays that protect nothing, cranes with no ship berth, tanks next to a cliff, a breakwater that is not across any entrance.',
 '4.  No town, no road or rail inland, no reason for the port to be here.',
 '5.  Floes are the same rounded cobbles packed around every structure: no fast ice, no pack edge, no ship channel cut through.',
 '6.  On top of this the game drops random landmark stamps (rigs, refineries, cliffs, convoys) on any flat plate it finds, so industry lands wherever there is room, not where it belongs.',
 '7.  No flight lane: structure and open water alternate at random under the ship.'],lift=2.2)
