# Collects the media that came with KANALI and TURZX for this program. Only reads from both programs. For private use on this PC: the files belong to their makers, do not pass them on.
# python -X utf8 import_media.py <KANALI folder> <TURZX folder> <Content folder>
import sys,os,re,json,struct,shutil,subprocess,hashlib,glob
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import nrbf
K,T,O=sys.argv[1:4]; FF=T+'/ffmpeg.exe'; run=lambda *a:subprocess.run([FF,'-hide_banner','-loglevel','error','-y',*a],check=True); count={}
def put(sub,name,data=None,src=None):
    p=os.path.join(O,sub,name); os.makedirs(os.path.dirname(p),exist_ok=True); count[sub]=count.get(sub,0)+1
    if data is not None: open(p,'wb').write(data)
    elif src: shutil.copyfile(src,p)
    return p
safe=lambda n:re.sub(r'[\\/:*?"<>|]','_',n).strip()

# ---------- KANALI: everything inside app.asar that is picture, film or font ----------
f=open(K+'/resources/app.asar','rb'); h=struct.unpack('<4I',f.read(16)); tree=json.loads(f.read(h[3])); base=8+h[1]
def walk(n,p=''):
    for k,v in n['files'].items():
        if 'files' in v: yield from walk(v,p+'/'+k)
        elif 'offset' in v: yield p+'/'+k,int(v['offset']),v['size']
for p,off,size in walk(tree):
    if '/node_modules/' in p: continue
    n,e=os.path.splitext(p.rsplit('/',1)[1]); e=e.lower(); n=safe(re.sub(r'-[0-9a-f]{8}$','',n)); sub={'.mp4':'水冷屏/视频','.webm':'水冷屏/视频','.ttf':'字体/导入','.otf':'字体/导入','.svg':'图标/KANALI','.png':'水冷屏/图片','.jpg':'水冷屏/图片'}.get(e)
    if not sub: continue
    f.seek(base+off); d=f.read(size); assert len(d)==size
    if e=='.webm' and d[:4096].find(b'V_VP8')<0:   # Unity plays only VP8 in webm
        a=put(sub,n+'.webm',d); run('-i',a,'-an','-c:v','h264_nvenc','-preset','p7','-rc','vbr','-cq','17','-b:v','0','-pix_fmt','yuv420p','-movflags','+faststart',a[:-5]+'.mp4'); os.remove(a)
    else: put(sub,n+e,d)

# ---------- TURZX films: .h264 files are the same films prepared for the screen; those without an .mp4 get an mp4 wrapper (picture data unchanged) ----------
for s,sub in (('4801920','侧屏/视频'),('320960','侧屏/视频_小屏960x320')):
    for a in sorted(glob.glob(f'{T}/video/{s}/*')):
        n=os.path.basename(a)
        if n.lower().endswith('.mp4'): put(sub,n,src=a)
        elif n.lower().endswith('.h264') and not os.path.exists(a[:-5]): b=put(sub,n[:-5] if n[:-5].lower().endswith('.mp4') else n[:-5]+'.mp4'); run('-f','h264','-i',a,'-c','copy','-movflags','+faststart',b)
for a in glob.glob(T+'/fonts/**/*.*',recursive=True):
    if a.lower().endswith(('.ttf','.otf','.ttc')): put('字体/导入',os.path.basename(a),src=a)

# ---------- TURZX themes: one folder each, theme.json and the pictures ----------
key=lambda n:re.sub(r'.*<(\w+)>k__BackingField|.*\+',r'\1',n).lstrip('_')
def conv(v,d):
    if isinstance(v,dict):
        t=v['$type'].split(',')[0].split('.')[-1]
        if t=='Bitmap':
            b=v['Data']; e='.png' if b[:4]==b'\x89PNG' else '.jpg' if b[:2]==b'\xff\xd8' else '.gif' if b[:3]==b'GIF' else '.bmp'; n=hashlib.sha1(b).hexdigest()[:8]+e; p=os.path.join(d,n)
            if not os.path.exists(p): open(p,'wb').write(b)
            return n
        if t=='Color': return color(v)
        return {'type':t,**{key(k):conv(x,d) for k,x in v.items() if k!='$type'}}
    return [conv(x,d) for x in v] if isinstance(v,list) else None if isinstance(v,bytes) else v
KNOWN=json.load(open(os.path.dirname(os.path.abspath(__file__))+'/known_colours.json'))   # Windows' numbered colours
def color(v):
    if v['state']&2: x=v['value']&0xffffffff; return '#%02x%02x%02x%02x'%(x>>16&255,x>>8&255,x&255,x>>24)
    return KNOWN.get(str(v['knownColor'])) if v['state']&1 else None
DROP={'AcceptDataList','DataQueue','aidaLoadMark','reload','tmp','themePath','o_videoPath','videoTargetPath'}
def slim(v): return {k:slim(x) for k,x in v.items() if k not in DROP and x is not None} if isinstance(v,dict) else [slim(x) for x in v] if isinstance(v,list) else v
for a in sorted(glob.glob(T+'/theme/*/*.turtheme'))+glob.glob(T+'/visual/*.turtheme'):
    s=os.path.basename(os.path.dirname(a)); sub={'4801920':'侧屏/主题','320960':'侧屏/主题_小屏960x320'}.get(s,'侧屏/主题_面板'); n=safe(os.path.splitext(os.path.basename(a))[0]); d=os.path.dirname(put(sub,n+'/x',b'')); os.remove(d+'/x')
    t=nrbf.load(a); g=t.pop('<GraphList>k__BackingField'); it=next(v for k,v in g.items() if k.endswith('items')); it=it if isinstance(it,list) else it['_items'][:it['_size']]
    j=slim(conv(t,d)); j['items']=[slim(conv(x,d)) for x in it if x]; j.pop('type',None)
    if j.get('videoPath'): v=re.split(r'[\\/]',j.pop('videoPath'))[-1]; v=v[:-5] if v.lower().endswith('.h264') else v; j['video']=v if v.lower().endswith('.mp4') else v+'.mp4'
    json.dump(j,open(d+'/theme.json','w',encoding='utf8'),ensure_ascii=False,indent=1)
print(json.dumps(count,ensure_ascii=False,indent=1))
