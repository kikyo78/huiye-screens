# blender -b <library.blend> -P export_unity.py -- <out folder> [samples] [full]
# full: also the faces hidden from the eye, for other viewpoints, moved furniture or camera flights.
# Writes what Unity needs: only faces the eye or the sun can see, the light Cycles computes for them (all but direct sun), and the reflections and haze seen from the eye.
import bpy, numpy as np, sys, os, json, math, struct
from mathutils import Matrix, Vector
ARG=sys.argv[sys.argv.index('--')+1:]; OUT=ARG[0]; N=int((ARG[1:] or ['256'])[0]); FULL='full' in ARG; TMP=OUT+'/tmp'; os.makedirs(TMP,exist_ok=True); V8=os.path.dirname(bpy.data.filepath); Y=json.load(open(V8+'/eye.json')); C=json.load(open(V8+'/setup.json'))
sc=bpy.context.scene; r=sc.render; cy=sc.cycles; cy.device='GPU'; ob=bpy.data.objects; L=C.get('loop',8)*30; FR=[1+i*L//8 for i in range(8)]
r.use_persistent_data=False; vl=bpy.context.view_layer; vl.use_pass_z=True; vl.use_pass_glossy_direct=vl.use_pass_glossy_indirect=vl.use_pass_glossy_color=True; vl.cycles.use_pass_volume_direct=vl.cycles.use_pass_volume_indirect=True
pf=bpy.context.preferences.addons['cycles'].preferences; pf.compute_device_type='OPTIX'; pf.get_devices()
for d in pf.devices: d.use=d.type=='OPTIX'
SETS=[n for n in ('房间','地板','植物','前景_伸出屏幕','发光','窗外雨林') if n in ob]; PLAIN=['墙顶','盒子边框','边框左','边框右']; CARD=['雨林远景','雨林地面','植物墙底','植物墙背光']; WIND={'植物','前景_伸出屏幕','窗外雨林'}; LEAF={'植物','前景_伸出屏幕'}
def get(c,k,t,n): a=np.empty(n,t); c.foreach_get(k,a); return a
def exr(path):   # uncompressed float EXR: name -> picture, first row at the top
    b=open(path,'rb').read(); i=8; H={}
    while b[i]:
        j=b.index(0,i); n=b[i:j].decode(); k=b.index(0,j+1); s=struct.unpack('<i',b[k+1:k+5])[0]; H[n]=b[k+5:k+5+s]; i=k+5+s
    i+=1; x0,y0,x1,y1=struct.unpack('<4i',H['dataWindow']); w,h=x1-x0+1,y1-y0+1; ch=[]; q=H['channels']; j=0
    while q[j]: k=q.index(0,j); ch.append((q[j:k].decode(),struct.unpack('<i',q[k+1:k+5])[0])); j=k+17
    assert H['compression'][0]==0 and all(t==2 for _,t in ch),(H['compression'],ch[:3]); rows=np.frombuffer(b,np.uint8,offset=i+8*h,count=h*(8+w*4*len(ch))).reshape(h,-1)[:,8:]; d=np.ascontiguousarray(rows).view(np.float32).reshape(h,len(ch),w); return {n:d[:,c] for c,(n,_) in enumerate(ch)}
def shoot(path,multi=False):
    s=r.image_settings
    if hasattr(s,'media_type'): s.media_type='MULTI_LAYER_IMAGE' if multi else 'IMAGE'
    s.file_format='OPEN_EXR_MULTILAYER' if multi else 'OPEN_EXR'; s.color_depth='32'; s.exr_codec='NONE'; s.use_exr_interleave=True; r.filepath=path; r.use_file_extension=False; bpy.ops.render.render(write_still=True); return exr(path)
lights={o:o.hide_render for o in ob if o.type=='LIGHT'}; air=ob.get('空气'); mats={o:[m for m in o.data.materials] for o in ob if o.type=='MESH'}

# ---------- 0 reflections and haze seen from the eye, without the leaves that move ----------
for nm in LEAF: ob[nm].visible_camera=False
cy.samples=N*8; cy.use_adaptive_sampling=False; x=shoot(TMP+'/plates.exr',True); z=lambda p:np.stack([next(v for k,v in x.items() if k.split('.')[-2].replace(' ','').lower()==p and k.split('.')[-1]==c) for c in ('R','G','B')],-1)
print('PASSES',sorted({k.rsplit('.',1)[0] for k in x})); nz={k.split('.')[-2].replace(' ','').lower() for k in x}; pick=lambda *a:next(q for q in a if q in nz)
li=z(pick('glossdir','glossydirect'))+z(pick('glossind','glossyindirect')); gc=z(pick('glosscol','glossycolor')); vo=z(pick('volumedir','volumedirect'))+z(pick('volumeind','volumeindirect')); dp=next(v for k,v in x.items() if k.split('.')[-2].lower() in ('depth','z')); dp=np.minimum(dp,200)
def near(p,dy,dx): q=np.pad(p,((abs(dy),)*2,(abs(dx),)*2)+((0,0),)*(p.ndim-2),'edge'); return q[abs(dy)+dy:abs(dy)+dy+p.shape[0],abs(dx)+dx:abs(dx)+dx+p.shape[1]]
def clean(p,gc,dp):   # averages neighbours of the same surface: same depth, same reflectance, similar brightness
    lim=np.sort(np.stack([near(p,i,j) for i in (-1,0,1) for j in (-1,0,1)]),0)[6]*1.5+.01; p=np.minimum(p,lim)
    for st in (1,2,4):
        l=np.log(p.mean(-1)+.02); sm=sum(near(l,i*st,j*st) for i in (-1,0,1) for j in (-1,0,1))/9; o=0; w0=0
        for i in range(-2,3):
            for j in range(-2,3): w=np.exp(-(i*i+j*j)/4-((near(dp,i*st,j*st)-dp)/(.04*st))**2-(np.abs(near(gc,i*st,j*st)-gc).sum(-1)/.03)**2-((near(sm,i*st,j*st)-sm)/.5)**2)[...,None]; o=o+near(p,i*st,j*st)*w; w0=w0+w
        p=o/w0
    return p
def blur(p,s_): k=np.exp(-.5*(np.arange(-3*s_,3*s_+1)/s_)**2); k/=k.sum(); p=sum(w*near(p,i-3*s_,0) for i,w in enumerate(k)); return sum(w*near(p,0,i-3*s_) for i,w in enumerate(k))
eb=np.array(Y['R'])[:,2]; z0=float((np.array(Y['eye'])[[0,2,1]]*np.array([1,-1,1])-np.array([-1.8,10.4,4]))@eb)-8; th=np.clip(dp-z0,0,18); ok=(th>1.5)[...,None]*1.0; per=blur(np.where(ok>0,vo/np.maximum(th,1.5)[...,None],0),10)/np.maximum(blur(ok,10),1e-3); gl=clean(li,gc,dp)*gc
np.concatenate([gl,dp[...,None]],-1).astype(np.float16)[::-1].tofile(OUT+'/gloss.bytes'); np.concatenate([per,per[...,:1]*0],-1).astype(np.float16)[::-1].tofile(OUT+'/haze.bytes'); print('PLATES',gl.mean((0,1)),per.mean((0,1)),dp.min(),dp.max(),'haze from',z0)
for nm in LEAF: ob[nm].visible_camera=True

# ---------- 1 which faces are seen ----------
idm=bpy.data.materials.new('id'); idm.use_nodes=True; n=idm.node_tree; n.nodes.clear(); o_=n.nodes.new('ShaderNodeOutputMaterial'); e=n.nodes.new('ShaderNodeEmission'); a=n.nodes.new('ShaderNodeAttribute'); a.attribute_name='fid'; n.links.new(a.outputs['Color'],e.inputs[0]); n.links.new(e.outputs[0],o_.inputs[0])
for i,nm in enumerate(SETS):
    m=ob[nm].data; k=np.arange(len(m.polygons)); at=m.attributes.new('fid','FLOAT_COLOR','FACE'); at.data.foreach_set('color',np.stack([k%4096,k//4096,np.full(len(k),i+1),np.ones(len(k))],1).astype(np.float32).ravel()); m.materials.clear(); m.materials.append(idm)
for nm in PLAIN+CARD: m=ob[nm].data; m.materials.clear(); m.materials.append(idm)
if air: air.hide_render=True
for o in lights: o.hide_render=True
wb=sc.world.node_tree.nodes['Background'].inputs[1]; w0=wb.default_value; wb.default_value=0
cy.samples=1; cy.use_adaptive_sampling=False; cy.use_denoising=False; cy.pixel_filter_type='BOX'; cy.max_bounces=0; cy.sample_clamp_indirect=0; seen=[np.zeros(len(ob[n].data.polygons),bool) for n in SETS]; cast=[x.copy() for x in seen]; W0,H0=r.resolution_x,r.resolution_y
def mark(p,to):
    R,G,B=(np.rint(p[c]).astype(np.int64) for c in ('R','G','B'))
    for i in range(len(SETS)): q=B==i+1; to[i][np.unique(R[q]+G[q]*4096)]=True
r.resolution_x,r.resolution_y=W0*3,H0*3; far={nm:ob[nm] for nm in ('窗外雨林',)}
for f in FR: sc.frame_set(f); cy.seed=f; mark(shoot(TMP+'/id.exr'),seen)
sun=ob['太阳']; sd=(sun.matrix_world.to_3x3()@Vector((0,0,1))).normalized(); lo,hi=[],[]
room=np.concatenate([get(ob[n].data.vertices,'co',np.float32,len(ob[n].data.vertices)*3).reshape(-1,3) for n in SETS if n!='窗外雨林']); lo,hi=room.min(0),room.max(0); Rs=sd.to_track_quat('Z','Y').to_matrix(); q=room@np.array(Rs); a0,a1=q.min(0),q.max(0); del room
cam=bpy.data.cameras.new('日'); co=bpy.data.objects.new('日',cam); sc.collection.objects.link(co); cam.type='ORTHO'; cam.ortho_scale=float(max(a1[0]-a0[0],a1[1]-a0[1])); cam.clip_end=200; mid=(a0+a1)/2; co.matrix_world=Matrix.Translation(Rs@Vector((mid[0],mid[1],a1[2]+1)))@Rs.to_4x4(); eye=sc.camera; sc.camera=co; r.resolution_x=r.resolution_y=8192
for nm in ['窗外雨林']+CARD: ob[nm].hide_render=True
for f in FR[::2]: sc.frame_set(f); cy.seed=f; mark(shoot(TMP+'/id.exr'),cast)
for nm in ['窗外雨林']+CARD: ob[nm].hide_render=False
sc.camera=eye; sc.frame_set(1); r.resolution_x,r.resolution_y=W0,H0
# faces smaller than a pixel are easily missed above: also take every face whose middle is not behind the room's surface, and for the sun the neighbours of the faces found
RR=np.array(Y['R']); EY=np.array(Y['eye'])[[0,2,1]]*np.array([1,-1,1]); dm=np.max([near(dp,a,b) for a in (-1,0,1) for b in (-1,0,1)],0)
for i,nm in enumerate(SETS):
    m=ob[nm].data; k=len(m.polygons); hit=int(seen[i].sum()); q=(get(m.polygons,'center',np.float32,k*3).reshape(-1,3)-EY)@RR; z=-q[:,2]; px=np.floor(Y['f']*q[:,0]/z+Y['cx']).astype(int); py=np.floor(H0-(Y['f']*q[:,1]/z+Y['cy'])).astype(int); ok=(px>=0)&(px<W0)&(py>=0)&(py<H0)
    if nm!='窗外雨林': j=np.nonzero(ok)[0]; seen[i][j[z[j]<dm[py[j],px[j]]+.03]]=True
    v=np.rint(get(m.vertices,'co',np.float32,len(m.vertices)*3).reshape(-1,3)*2000).astype(np.int64); _,w=np.unique((v[:,0]*73856093)^(v[:,1]*19349663)^(v[:,2]*83492791),return_inverse=True); w=w.ravel()[get(m.loops,'vertex_index',np.int32,len(m.loops))]; st=get(m.polygons,'loop_start',np.int32,k); own=np.repeat(np.arange(k),np.diff(np.append(st,len(w)))); was=int(cast[i].sum())
    for _ in range(3): t=np.zeros(w.max()+1,bool); t[w[cast[i][own]]]=True; cast[i]|=np.bincount(own,t[w],k)>0
    print('SEEN',nm,k,'eye',hit,'->',int(seen[i].sum()),'sun',was,'->',int(cast[i].sum()),flush=True)
for o,ms in mats.items():
    if o.name!='空气': o.data.materials.clear(); [o.data.materials.append(m) for m in ms]
if air: air.hide_render=False
for o,h in lights.items(): o.hide_render=h
wb.default_value=w0; cy.max_bounces=6; cy.sample_clamp_indirect=4; cy.pixel_filter_type='BLACKMAN_HARRIS'

# ---------- 2 the faces as plain arrays: 4 corners (3 for a triangle: last one twice) ----------
HH=np.array([2.0,1.9,.8]); E_=np.array(Y['eye'])[[0,2,1]]*np.array([1,-1,1]); MAXE=.14
def faces(nm,sel):
    m=ob[nm].data; nv,nl,nf=len(m.vertices),len(m.loops),len(m.polygons); v=get(m.vertices,'co',np.float32,nv*3).reshape(-1,3); vn=get(m.vertex_normals,'vector',np.float32,nv*3).reshape(-1,3); lv=get(m.loops,'vertex_index',np.int32,nl); st=get(m.polygons,'loop_start',np.int32,nf)[sel]; lt=get(m.polygons,'loop_total',np.int32,nf)[sel]; sm=get(m.polygons,'use_smooth',bool,nf)[sel]
    q=np.stack([lv[st],lv[st+1],lv[st+2],lv[st+lt-1]],1); P=v[q]; fn=np.cross(P[:,2]-P[:,0],P[:,3]-P[:,1]); tri=lt==3; fn[tri]=np.cross(P[tri,1]-P[tri,0],P[tri,2]-P[tri,0]); fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-20; Nn=np.where(sm[:,None,None],vn[q],fn[:,None]); 
    if 'col' in m.attributes and m.attributes['col'].domain=='FACE': c=get(m.attributes['col'].data,'color',np.float32,nf*4).reshape(-1,4)[sel,:3]; g=get(m.attributes['mr'].data,'color',np.float32,nf*4).reshape(-1,4)[sel,:2]; c=np.repeat(c[:,None],4,1)
    elif 'col' in m.attributes: c=get(m.attributes['col'].data,'color',np.float32,nv*4).reshape(-1,4)[q,:3]; g=np.zeros((len(sel),2))
    else: b=[x for x in m.materials[0].node_tree.nodes if x.type=='BSDF_PRINCIPLED'][0]; c=np.broadcast_to(np.array(b.inputs['Base Color'].default_value[:3],np.float32),(len(sel),4,3)); g=np.full((len(sel),2),(b.inputs['Metallic'].default_value,b.inputs['Roughness'].default_value))
    s=get(m.attributes['sway'].data,'vector',np.float32,nv*3).reshape(-1,3)[q,:2] if 'sway' in m.attributes and nm in WIND else np.zeros((len(sel),4,2),np.float32)
    return dict(P=P,N=Nn,c=np.array(c,np.float32),g=np.array(g,np.float32),s=s)
def split(d):   # big faces get smaller, so that the light on them can change across the face
    P=d['P']; a=np.maximum(np.linalg.norm(P[:,1]-P[:,0],axis=1),np.linalg.norm(P[:,2]-P[:,3],axis=1)); b=np.maximum(np.linalg.norm(P[:,3]-P[:,0],axis=1),np.linalg.norm(P[:,2]-P[:,1],axis=1)); nu=np.clip(np.ceil(a/MAXE),1,80).astype(int); nw=np.clip(np.ceil(b/MAXE),1,80).astype(int); one=(nu*nw)==1; out={k:[x[one]] for k,x in d.items()}
    for key in np.unique(np.stack([nu,nw],1)[~one],axis=0):
        s=(nu==key[0])&(nw==key[1]); i,j=np.meshgrid(np.arange(key[0]),np.arange(key[1]),indexing='ij'); U=np.stack([i,i+1,i+1,i],-1).reshape(-1,4)/key[0]; Z=np.stack([j,j,j+1,j+1],-1).reshape(-1,4)/key[1]; w=np.stack([(1-U)*(1-Z),U*(1-Z),U*Z,(1-U)*Z],-1)   # cell, corner, weight
        for k in ('P','N','c','s'): out[k].append(np.einsum('cqw,fwx->fcqx',w,d[k][s]).reshape(-1,4,d[k].shape[-1]).astype(np.float32))
        out['g'].append(np.repeat(d['g'][s],len(w),0))
    return {k:np.concatenate(x) for k,x in out.items()}
G={}; hid=[~x for x in seen]
if FULL: seen=[np.ones_like(x) for x in seen]
for i,nm in enumerate(SETS): d=faces(nm,np.nonzero(seen[i])[0]); d['g']=np.c_[d['g'],hid[i][seen[i]]]; G[nm]=d if nm in LEAF|{'发光','窗外雨林'} else split(d); print('FACES',nm,len(d['P']),'->',len(G[nm]['P']),flush=True)
for nm in PLAIN: d=faces(nm,np.arange(len(ob[nm].data.polygons))); d['g']=np.c_[d['g'],np.zeros(len(d['g']))]; G[nm]=split(d)
for nm in CARD: G[nm]=faces(nm,np.arange(len(ob[nm].data.polygons))); G[nm]['g']=np.c_[G[nm]['g'],np.zeros(len(G[nm]['g']))]
def shadow(nm,k): m=ob[nm].data; return faces(nm,np.nonzero(k&~seen[SETS.index(nm)])[0])
S={nm:shadow(nm,cast[i]) for i,nm in enumerate(SETS) if nm!='窗外雨林'}

# ---------- 3 light on the faces: a tiny white triangle in front of every face, baked by Cycles ----------
def unit(x): return x/(np.linalg.norm(x,axis=-1,keepdims=True)+1e-20)
def bake(p,n_,kind,gloss=False):
    t=unit(np.cross(n_,np.where(np.abs(n_[:,2:3])<.9,[[0,0,1.]],[[1.,0,0]]))); b=np.cross(n_,t); h=.0012; v=np.stack([p+t*h,p-t*h*.5+b*h*.87,p-t*h*.5-b*h*.87],1).astype(np.float32); k=len(p)
    me=bpy.data.meshes.new('探针'); me.vertices.add(k*3); me.vertices.foreach_set('co',v.ravel()); me.loops.add(k*3); me.loops.foreach_set('vertex_index',np.arange(k*3,dtype=np.int32)); me.polygons.add(k); me.polygons.foreach_set('loop_start',np.arange(0,k*3,3,dtype=np.int32)); me.update()
    at=me.attributes.new('gi','FLOAT_COLOR','CORNER'); me.color_attributes.active_color=me.color_attributes['gi']; mt=bpy.data.materials.new('白'); mt.use_nodes=True; q=mt.node_tree; q.nodes.clear(); o=q.nodes.new('ShaderNodeOutputMaterial')
    if gloss: s=q.nodes.new('ShaderNodeBsdfPrincipled'); s.inputs['Base Color'].default_value=(0,0,0,1); s.inputs['Roughness'].default_value=.42
    else: s=q.nodes.new('ShaderNodeBsdfDiffuse'); s.inputs[0].default_value=(1,1,1,1)
    q.links.new(s.outputs[0],o.inputs[0]); me.materials.append(mt); x=bpy.data.objects.new('探针',me); sc.collection.objects.link(x)
    for f in ('camera','diffuse','glossy','transmission','volume_scatter','shadow'): setattr(x,'visible_'+f,False)
    for o2 in bpy.context.selected_objects: o2.select_set(False)
    x.select_set(True); bpy.context.view_layer.objects.active=x; res=0; r.bake.view_from='ACTIVE_CAMERA'; r.bake.use_clear=True
    for flt,s_on in (({'INDIRECT'},True),({'DIRECT'},False)) if not gloss else (({'DIRECT','INDIRECT','COLOR'},True),):
        sun.hide_render=not s_on; cy.samples=N; cy.use_denoising=False; bpy.ops.object.bake(type='GLOSSY' if gloss else 'DIFFUSE',pass_filter=flt,target='VERTEX_COLORS'); res=res+get(me.color_attributes['gi'].data,'color',np.float32,k*12).reshape(k,3,4)[...,:3].mean(1)
    sun.hide_render=False; bpy.data.objects.remove(x); bpy.data.meshes.remove(me); print('BAKED',kind,k,'mean',res.mean(0),'dark',float((res.max(1)<1e-4).mean()),flush=True); return res
def smooth(P,Nn,val,deg=35):   # value per face -> value per corner, averaged over the faces around the corner that look the same way
    k=np.rint(P.reshape(-1,3)/5e-4).astype(np.int64); key=(k[:,0]*73856093)^(k[:,1]*19349663)^(k[:,2]*83492791); fc=unit(Nn.mean(1)); ax=np.abs(fc).argmax(1); kn=ax*2+(np.take_along_axis(fc,ax[:,None],1)[:,0]>0); key=key*7+np.repeat(kn,4); _,i=np.unique(key,return_inverse=True); i=i.ravel(); w=np.bincount(i); fv=np.repeat(val,4,0); return np.stack([np.bincount(i,fv[:,c])/w for c in range(val.shape[1])],1)[i].reshape(-1,4,val.shape[1]).astype(np.float32)
for nm in SETS+PLAIN+CARD:
    d=G[nm]; nf=len(d['P']); cen=d['P'].mean(1); fn=unit(np.cross(d['P'][:,2]-d['P'][:,0],d['P'][:,3]-d['P'][:,1])); tr=np.abs(d['P'][:,2]-d['P'][:,3]).max(1)<1e-9; fn[tr]=unit(np.cross(d['P'][tr,1]-d['P'][tr,0],d['P'][tr,2]-d['P'][tr,0])); sd_=np.where((d['g'][:,2]>0)|(((E_-cen)*fn).sum(1)>0),1,-1)[:,None]   # hidden faces keep their own front side
    d['add']=np.zeros((nf,4,3),np.float32); d['E']=np.zeros((nf,4,3),np.float32); d['k']=np.zeros(nf,np.float32)
    if nm in ('发光','窗外雨林') or nm in CARD: d['add']=d['c'].copy(); d['c'][:]=0; d['k'][:]=2; continue
    sn=unit(d['N'].mean(1)); sn=np.where((sn*fn).sum(1,keepdims=True)<0,-sn,sn)*sd_; d['N']=np.where((d['N']*fn[:,None]).sum(2,keepdims=True)<0,-d['N'],d['N'])*sd_[:,None]; p=cen+fn*sd_*.0015
    if nm in LEAF: e=.58*bake(p,sn,nm+' front')+.42*HH*bake(cen-fn*sd_*.0015,-sn,nm+' back'); d['add']=smooth(d['P'],d['N'],bake(p,sn,nm+' gloss',True)*.58); d['k'][:]=1
    else: e=bake(p,sn,nm)
    d['E']=smooth(d['P'],d['N'],e); d['c']=d['c']*(1-np.clip(d['g'][:,0],0,1))[:,None,None]

# ---------- 5 write meshes for Unity: x, z, y; 44 bytes a point ----------
DT=np.dtype([('p','<f4',3),('n','i1',4),('c','u1',4),('e','<f2',4),('a','<f2',4),('s','<f4',2)]); swap=[0,2,1]; info={}
def write(name,parts,light=True):
    d={k:np.concatenate([p[k] for p in parts]) for k in parts[0]}; nf=len(d['P']); v=np.zeros((nf,4),DT); v['p']=d['P'][...,swap]
    if light: n_=unit(d['N'])[...,swap]; v['n'][...,:3]=np.rint(n_*127); v['c'][...,:3]=np.rint(np.clip(d['c'],0,1)**(1/2.2)*255); v['c'][...,3]=np.rint(d['k'][:,None]*100); v['e'][...,:3]=d['E']; v['a'][...,:3]=d['add']; v['e'][...,3]=d['code'][:,None] if 'code' in d else 0
    v['s']=d['s']; tr=np.abs(d['P'][:,2]-d['P'][:,3]).max(1)<1e-9; u,i=np.unique(v.reshape(-1).view('V%d'%DT.itemsize),return_inverse=True); i=i.reshape(nf,4).astype(np.uint32); t=np.concatenate([i[:,[0,2,1]],i[~tr][:,[0,3,2]]]); t=t[np.argsort(t.min(1),kind='stable')]
    with open(f'{OUT}/{name}.bytes','wb') as f: f.write(struct.pack('<2i',len(u),t.size)); f.write(u.tobytes()); f.write(t.astype('<u4').tobytes())
    info[name]=dict(verts=len(u),tris=len(t)); print('WROTE',name,info[name],flush=True)
nv,nf=(json.load(open(V8+'/room.json'))[k] for k in ('verts','faces')); raw=np.memmap(V8+'/room.bin',np.uint8,'r'); RV=raw[:nv*20].view(np.float32).reshape(-1,5); RF=raw[nv*20:nv*20+nf*16].view(np.int32).reshape(-1,4); RA=raw[nv*20+nf*16:].view(np.float32).reshape(-1,8); i=np.nonzero(RA[:,4].astype(int)==9)[0]; p=RV[RF[i],:3][...,[0,2,1]]*np.array([1,-1,1],np.float32); code=np.rint(RA[i,5]).astype(int)
g=G['发光']; key=lambda q:{tuple(x) for x in np.rint(q.mean(1)*2000).astype(int)}; d9=key(p); keep=np.array([tuple(x) not in d9 for x in np.rint(g['P'].mean(1)*2000).astype(int)]); print('DIGITS',len(i),'taken out',int((~keep).sum())); G['发光']={k:x[keep] for k,x in g.items()}
col=np.zeros((len(i),4,3),np.float32); col[:]=(2.6,.30,.02); Z=np.zeros((len(i),4,3),np.float32); G['数字']=dict(P=p,N=Z+[0,0,1],c=Z,g=np.zeros((len(i),2),np.float32),s=np.zeros((len(i),4,2),np.float32),add=col,E=Z,k=np.full(len(i),2,np.float32),code=code+1.0)
write('room',[G[n] for n in ['房间','地板']+PLAIN]); write('plants',[G['植物']]); write('front',[G['前景_伸出屏幕']]); write('glow',[G['发光']]); write('digits',[G['数字']]); write('jungle',[G['窗外雨林']]+[G[n] for n in CARD])
write('shadow_room',[{k:S[n][k] for k in ('P','s')} for n in ('房间','地板','发光')],False); write('shadow_plants',[{k:S[n][k] for k in ('P','s')} for n in LEAF],False)
R=np.array(Y['R']); sc_=sun.data.energy/math.pi*np.array(sun.data.color); u3=lambda a:[float(a[i]) for i in swap]
json.dump(dict(W=W0,H=H0,f=Y['f'],cx=Y['cx'],cy=Y['cy'],eye=u3(E_),right=u3(R[:,0]),up=u3(R[:,1]),back=u3(R[:,2]),sunDir=u3(sd),sunUp=u3(Rs@Vector((0,1,0))),sunPos=u3(co.location),sunSize=cam.ortho_scale,sunDepth=float(a1[2]-a0[2]+2),sunColor=list(map(float,sc_)),sunAngle=float(sun.data.angle),mist=C.get('mist',0),loop=C.get('loop',8),sky=[float(x*w0) for x in sc.world.node_tree.nodes['Background'].inputs[0].default_value[:3]],hazeFrom=z0,exposure=sc.view_settings.exposure,MW=C['MW'],MH=C['MH'],scale=C['scale'],yaw=C['yaw'],origin=[C['ox'],C['oy'],-C['oz']],meshes=info),open(OUT+'/scene.json','w'),indent=1)

# ---------- 6 the film look of the video (AgX) as a 3D table: log2 input -12.5 .. 8.5 ----------
n=48; g=2.0**(np.arange(n)/(n-1)*21-12.5); b_,g_,r_=np.meshgrid(g,g,g,indexing='ij'); im=bpy.data.images.new('lut',n*n,n,float_buffer=True,alpha=False); px=np.ones((n*n*n,4),np.float32); px[:,0],px[:,1],px[:,2]=r_.transpose(1,0,2).ravel(),g_.transpose(1,0,2).ravel(),b_.transpose(1,0,2).ravel(); im.pixels.foreach_set(px.ravel()); s=r.image_settings
if hasattr(s,'media_type'): s.media_type='IMAGE'
s.file_format='PNG'; s.color_depth='16'; s.color_mode='RGB'; s.compression=0; ex=sc.view_settings.exposure; sc.view_settings.exposure=0; r.dither_intensity=0; im.save_render(TMP+'/lut.png',scene=sc); sc.view_settings.exposure=ex
q=bpy.data.images.load(TMP+'/lut.png'); q.colorspace_settings.name='Non-Color'; o=np.empty(n*n*n*4,np.float32); q.pixels.foreach_get(o); np.ascontiguousarray(o.reshape(n,n,n,4).transpose(1,0,2,3)).astype(np.float16).tofile(OUT+'/lut.bytes'); print('DONE')
