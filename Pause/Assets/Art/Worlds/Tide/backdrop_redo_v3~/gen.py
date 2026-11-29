import io, os, sys, json, time, base64
SP='/private/tmp/claude-501/-Users-sina-Developer/50b8c9d7-da6c-44fe-8c92-736a84a1fed0/scratchpad/pl'
sys.path.insert(0, SP)
import plapi
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__)); LOG=HERE+'/calls.tsv'
STYLE=SP+'/tide/r1/props/style/rigs_b.png'
CAP=320
NC=(" Realistic painted pixel art, weathered rusted materials, seen from high above at a steep top-down three-quarter angle,"
    " soft cool overcast daylight from the upper left over a teal ocean planet. The flooded structure only, standing in the sea with a thin ring of"
    " white surf foam at its waterline: no sea around it, no background. Isolated on a transparent background, no text. No pink, no magenta, no purple.")
P={
 'towers_a':"a cluster of four drowned city skyscrapers rising straight out of the sea, their lower floors under water: tall grey concrete and dark teal glass towers of different heights, flat roofs with rusted water tanks, antennas and a helipad, broken windows, rust streaks, seaweed at the waterline, a few warm amber lit windows on upper floors, plank bridges between two roofs.",
 'towers_b':"a group of three drowned office tower blocks and one collapsed leaning tower rising out of the sea, lower floors under water: weathered concrete, green-tinted glass, flat roofs with rusted machinery and scavenger huts, a faded billboard frame, rust streaks, a few warm amber lit windows, a small moored raft at the base.",
 'block_a':"a flooded city block of old row houses, the water up to the top floor so only the pitched roofs show: a rectangular ring of joined roofs in rust red tiles, grey slate and green copper around a flooded inner courtyard, brick chimneys, dormer windows, a few amber lit windows, a rowing boat tied to a chimney.",
 'block_b':"a flooded city block of flat-roofed apartment buildings, the water up to the top floor: a rectangle of six joined concrete roofs with rusted water tanks, roof gardens in green, scavenger shacks of corrugated tin in rust and faded blue, laundry lines, plank walkways between roofs, amber lanterns.",
 'block_c':"a flooded city block of old warehouses and a small church, the water up to the eaves: long gabled roofs of rusted corrugated iron and slate side by side, a stone church roof with a short spire green with copper, broken skylights, moss, an amber lamp.",
 'quay':"a drowned harbour quay: a long concrete wharf barely above the water with two tall rusted yellow gantry harbour cranes, two long warehouse sheds with rusted corrugated roofs, a stack of faded shipping containers in rust red, blue and green, iron bollards, a moored scavenger barge, amber lamps on posts.",
 'hall':"a drowned city hall: a grand old stone civic building with a large green copper dome and a square clock tower, its lower floors under water, columns half submerged, a slate roof with statues, seaweed at the waterline, a warm amber lit clock face and two lit windows.",
 'bridge':"the broken end of a great steel truss road bridge standing in the sea: two massive stone piers carrying one rust-red steel truss span that ends snapped off in mid-air with twisted girders, a cracked asphalt roadway with an abandoned bus, the stone abutment tower at the landward end, an amber warning lamp at the broken tip.",
 'mole':"a long curved stone harbour breakwater mole in the sea: a low wall of big dark granite blocks and concrete tetrapods curving gently, a small white and green harbour light tower at its tip with a lit amber lamp, a rusted iron ladder, white surf breaking on the outer side.",
}
def log(*a):
    open(LOG,'a').write('\t'.join(str(x) for x in (time.strftime('%H:%M:%S'),)+a)+'\n')
def bal(): return plapi.call('GET','/balance')['subscription']['generations']
def enc(im):
    b=io.BytesIO(); im.save(b,'PNG'); return base64.b64encode(b.getvalue()).decode()
def gen(name):
    out=f'{HERE}/raw/{name}.png'
    if os.path.exists(out): return
    st=Image.open(STYLE).convert('RGBA')
    body={'description':(P[name]+NC)[:2000],'image_size':{'width':256,'height':256},'no_background':True,'reference_images':[],
          'style_image':{'image':{'base64':enc(st)},'size':{'width':st.width,'height':st.height}},
          'style_options':{'color_palette':False,'outline':False,'detail':True,'shading':True}}
    b0=bal(); res={}
    for a in range(3):
        try:
            r=plapi.call('POST','/generate-image-v2',body); log('gen',name,'submitted')
            res=plapi.wait(r.get('background_job_id') or r.get('id'))
            if res.get('status')=='completed': break
        except Exception as e:
            res={'status':'error '+str(e)[:160]}; time.sleep(25 if '429' in str(e) else 8)
    n=0
    for i,im in enumerate((res.get('last_response') or {}).get('images') or []):
        b=(im.get('base64') if isinstance(im,dict) else im).split(',',1)[-1]
        Image.open(io.BytesIO(base64.b64decode(b))).save(out if i==0 else out.replace('.png',f'_{i}.png')); n+=1
    b1=bal(); log('gen',name,res.get('status'),n,f'cost {b0-b1}',f'bal {b1}'); print(name,res.get('status'),n,'cost',b0-b1,flush=True)
    return b0-b1
if __name__=='__main__':
    spent=0
    for n in sys.argv[1:]:
        if spent>CAP: print('CAP'); break
        spent+=gen(n) or 0
