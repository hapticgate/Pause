"""PixelLab v2 client: the key is read from Pause/.env inside this process only (never printed)."""
import json, time, base64, urllib.request, io, re
ENV='/Users/sina/Developer/Pause/.env'
def _key():
    k=None
    for line in open(ENV):
        m=re.match(r'\s*PIXELLAB_API_KEY\s*=\s*(.+?)\s*$', line)
        if m: k=m.group(1).strip().strip('"').strip("'")
    assert k, 'no key'
    return k
BASE='https://api.pixellab.ai/v2'
def call(method, path, body=None, timeout=120):
    req=urllib.request.Request(BASE+path, method=method, data=json.dumps(body).encode() if body is not None else None,
        headers={'Authorization':'Bearer '+_key(),'Content-Type':'application/json'})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r: return json.loads(r.read() or b'{}')
    except urllib.error.HTTPError as e:
        raise RuntimeError('HTTP %d %s: %s'%(e.code,path,e.read()[:600].decode('utf8','replace')))
def b64img(pil):
    b=io.BytesIO(); pil.save(b,'PNG'); return {'type':'base64','base64':base64.b64encode(b.getvalue()).decode(),'format':'png'}
def wait(job, every=4, limit=900):
    t0=time.time()
    while True:
        r=call('GET','/background-jobs/'+job)
        s=r.get('status')
        if s in ('completed','failed','cancelled','error'): return r
        if time.time()-t0>limit: raise RuntimeError('timeout '+job)
        time.sleep(every)
def decode(img):
    from PIL import Image
    if isinstance(img,dict):
        if 'base64' in img: data=base64.b64decode(img['base64'].split(',')[-1])
        elif 'url' in img: data=urllib.request.urlopen(img['url']).read()
        else: raise RuntimeError(str(list(img)))
    else: data=base64.b64decode(img.split(',')[-1])
    return Image.open(io.BytesIO(data)).convert('RGBA')
