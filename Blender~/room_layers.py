# blender -b <library.blend> -t 24 --python-exit-code 3 -P room_layers.py -- <out folder> [samples] [percent] [supersampling] [suns.json]
# suns.json: directions towards the sun in the room's axes (x, up, z); then the sunlight layers come once per sun: room_S0, plants_S0, front_S0, room_S1 ...
#   or {"suns": [...], "desk": 2.2, "only": ["D", "P"]}: only renders just those light groups again; desk also puts the desk lamps (台灯) and the glowing things below that height in their own group K, so the pendant lamps (P) can be off while they are on
# Best quality: 2048 400 3 (each screen pixel is the mean of 3 x 3 points of a picture rendered at 4 times the size; the finest denoising)
# The room as flat layers for the curved screen (2240 x 1080): room, plants, front; each once in sunlight (S), daylight (D), lamp light (P) and the light of the nixie tubes (N) and the light of the plant wall (W). The frosted wall itself is drawn by the program: pane.png says where it is seen, frost.png which leaves stand behind it. No model is needed while the program runs.
import bpy, numpy as np, sys, os, json, struct, zlib, math
A_=sys.argv[sys.argv.index('--')+1:]; OUT=A_[0]; N=int((A_[1:] or ['384'])[0]); PC=int((A_[2:] or ['200'])[0]); SS=int((A_[3:] or ['1'])[0]); OPT=json.load(open(A_[4],encoding='utf8')) if A_[4:] else {}; OPT=OPT if isinstance(OPT,dict) and ('suns' in OPT or 'desk' in OPT) else {'suns':(list(OPT.values()) if isinstance(OPT,dict) else OPT) or None}; SUNS=OPT.get('suns') or None; DESK=OPT.get('desk'); ONLY=OPT.get('only'); TMP=OUT+'/tmp'; os.makedirs(TMP,exist_ok=True); V8=os.path.dirname(bpy.data.filepath); Y=json.load(open(V8+'/eye.json')); C=json.load(open(V8+'/setup.json'))
sc=bpy.context.scene; r=sc.render; cy=sc.cycles; ob=bpy.data.objects; r.use_persistent_data=True; cy.device='GPU'; pf=bpy.context.preferences.addons['cycles'].preferences; pf.compute_device_type='OPTIX'; pf.get_devices(); sc.frame_set(1)
for d in pf.devices: d.use=d.type=='OPTIX'
if SS>1:
    for k,v in (('denoiser','OPENIMAGEDENOISE'),('denoising_input_passes','RGB_ALBEDO_NORMAL'),('denoising_prefilter','ACCURATE'),('denoising_quality','HIGH'),('adaptive_threshold',.002)):
        try: setattr(cy,k,v)
        except (AttributeError,TypeError) as x_: print('skip',k,x_)
LEAF=[ob['植物'],ob['前景_伸出屏幕']]; GLOW=ob['发光']; AIR=ob.get('空气'); MESH=[o for o in ob if o.type=='MESH' and not o.hide_render]; LIGHT=[o for o in ob if o.type=='LIGHT']
for o in LEAF+[ob['窗外雨林']]:
    for m in o.modifiers: m.show_render=False          # leaves at rest; the program moves them

# ---------- from the eye's picture to the flat screen ----------
MW,MH,S=C['MW'],C['MH'],C['scale']; RAD=MW/6/(math.pi/2); a=math.radians(C['yaw'])
def eyeUV(dx=0.,dy=0.):   # where a point of a screen pixel (dx, dy: offset from its middle, in pixels) is in the eye's picture
    X,H=np.meshgrid((np.arange(2240)+.5+dx)/2240*MW-MW/2,MH/2-(np.arange(1080)+.5+dy)/1080*MH); th=np.clip(X/RAD,-math.pi/4,math.pi/4); e=X-th*RAD
    p=np.stack([RAD*np.sin(th)+e*.5**.5,H,RAD*np.cos(th)-RAD-np.abs(e)*.5**.5],-1); RY=np.array([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]]); d=S*p@RY.T+np.array([C['ox'],C['oy'],C['oz']])-np.array(Y['eye']); d=np.stack([d[...,0],-d[...,2],d[...,1]],-1)@np.array(Y['R'])
    return (Y['cx']+Y['f']*d[...,0]/-d[...,2])/Y['W'],1-(Y['cy']+Y['f']*d[...,1]/-d[...,2])/Y['H']
U,V=eyeUV(); SUB=[eyeUV((i+.5)/SS-.5,(j+.5)/SS-.5) for i in range(SS) for j in range(SS)] if SS>1 else [(U,V)]
def flat(im,near=False):
    h,w=im.shape[:2]
    if near: x,y=U*w-.5,V*h-.5; return im[np.clip(np.rint(y).astype(int),0,h-1),np.clip(np.rint(x).astype(int),0,w-1)]
    g=lambda j,i:im[np.clip(j,0,h-1),np.clip(i,0,w-1)]; o=0
    for u_,v_ in SUB:   # bilinear at every sub-point, then their mean
        x,y=u_*w-.5,v_*h-.5; x0,y0=np.floor(x).astype(int),np.floor(y).astype(int); fx,fy=(x-x0)[...,None],(y-y0)[...,None]; o=o+(g(y0,x0)*(1-fx)+g(y0,x0+1)*fx)*(1-fy)+(g(y0+1,x0)*(1-fx)+g(y0+1,x0+1)*fx)*fy
    return o/len(SUB)
def exr(path):
    b=open(path,'rb').read(); i=8; H={}
    while b[i]:
        j=b.index(0,i); n=b[i:j].decode(); k=b.index(0,j+1); s=struct.unpack('<i',b[k+1:k+5])[0]; H[n]=b[k+5:k+5+s]; i=k+5+s
    i+=1; x0,y0,x1,y1=struct.unpack('<4i',H['dataWindow']); w,h=x1-x0+1,y1-y0+1; ch=[]; q=H['channels']; j=0
    while q[j]: k=q.index(0,j); ch.append(q[j:k].decode()); j=k+17
    z=np.ascontiguousarray(np.frombuffer(b,np.uint8,offset=i+8*h,count=h*(8+w*4*len(ch))).reshape(h,-1)[:,8:]).view(np.float32).reshape(h,len(ch),w); return np.stack([z[:,ch.index(x)] for x in 'RGBA'],-1)
def png16(n,x):   # x 0..1, any picture program opens it
    x=np.rint(np.clip(x,0,1)*65535).astype('>u2'); h,w,c=x.shape; raw=np.concatenate([np.zeros((h,1),np.uint8),np.ascontiguousarray(x).view(np.uint8).reshape(h,-1)],1).tobytes(); chunk=lambda t,b:struct.pack('>I',len(b))+t+b+struct.pack('>I',zlib.crc32(t+b)); open(f'{OUT}/{n}.png','wb').write(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>2I5B',w,h,16,{3:2,4:6}[c],0,0,0))+chunk(b'IDAT',zlib.compress(raw,6))+chunk(b'IEND',b''))
def blur(p,s):
    R=int(3*s)+1; k=np.exp(-.5*(np.arange(-R,R+1)/s)**2); k/=k.sum(); q=np.pad(p,((R,R),(0,0)),'edge'); p=sum(w*q[i:i+p.shape[0]] for i,w in enumerate(k)); q=np.pad(p,((0,0),(R,R)),'edge'); return sum(w*q[:,i:i+p.shape[1]] for i,w in enumerate(k))
def shoot(n,show,hold=(),samples=N,denoise=True):
    for o in MESH: o.visible_camera=(o in show or o in hold) and not o.get('shadow_only'); o.is_holdout=o in hold   # shadow_only: e.g. a roof that only stops the sun
    s=r.image_settings
    if hasattr(s,'media_type'): s.media_type='IMAGE'   # Blender 5; older versions have no such setting
    s.file_format='OPEN_EXR'; s.color_mode='RGBA'; s.color_depth='32'; s.exr_codec='NONE'; r.film_transparent=True; cy.samples=samples; cy.use_denoising=denoise; cy.use_adaptive_sampling=denoise;
    try: cy.denoising_use_gpu=True   # denoise on the graphics card, not on the CPU that streams to the screens
    except AttributeError: pass
    r.resolution_percentage=PC; r.use_file_extension=False; r.filepath=f'{TMP}/{n}.exr'; bpy.ops.render.render(write_still=True); print('SHOT',n,flush=True); return exr(r.filepath)

# ---------- digits and monitors are drawn by the program: take the digits out of the glowing things, find the monitors' picture cells ----------
nv,nf=(json.load(open(V8+'/room.json'))[k] for k in ('verts','faces')); raw=np.memmap(V8+'/room.bin',np.uint8,'r'); RV=raw[:nv*20].view(np.float32).reshape(-1,5); RF=raw[nv*20:nv*20+nf*16].view(np.int32).reshape(-1,4); RA=raw[nv*20+nf*16:].view(np.float32).reshape(-1,8); K=RA[:,4].astype(int)
def part(i,name,color):
    q=RV[RF[i],:3][...,[0,2,1]]*np.array([1,-1,1],np.float32); me=bpy.data.meshes.new(name); me.from_pydata(q.reshape(-1,3).tolist(),[],[(j*4,j*4+1,j*4+2,j*4+3) for j in range(len(i))]); t=me.attributes.new('v','FLOAT_COLOR','FACE'); t.data.foreach_set('color',np.c_[color,np.ones(len(i))].astype(np.float32).ravel()); o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); me.materials.append(EM); MESH.append(o); o.visible_diffuse=o.visible_glossy=o.visible_shadow=o.visible_transmission=o.visible_volume_scatter=False; return o,q
EM=bpy.data.materials.new('值'); EM.use_nodes=True; n=EM.node_tree; n.nodes.clear(); o_=n.nodes.new('ShaderNodeOutputMaterial'); e_=n.nodes.new('ShaderNodeEmission'); t_=n.nodes.new('ShaderNodeAttribute'); t_.attribute_name='v'; n.links.new(t_.outputs['Color'],e_.inputs[0]); n.links.new(e_.outputs[0],o_.inputs[0])
i9=np.nonzero(K==9)[0]; code=np.rint(RA[i9,5]).astype(int); dig=[]; gone=set()
for k in range(10): o,q=part(i9[code%10==k],'数字%d'%k,np.ones(((code%10==k).sum(),3))); dig.append(o); gone|={tuple(x) for x in np.rint(q.mean(1)*2000).astype(int)}
i17=np.nonzero(K==17)[0]; v=RA[i17,5].astype(int); c17=RV[RF[i17],:3].mean(1); live=c17[:,1]>-.3; i17,v=i17[live],v[live]; scr,_=part(i17,'屏幕',np.stack([((v%16384)%128+.5)/128,((v%16384)//128+.5)/128,(v//16384+1)/4],1))
import bmesh
bm=bmesh.new(); bm.from_mesh(GLOW.data); dead=[f for f in bm.faces if tuple(int(round(x*2000)) for x in f.calc_center_median()) in gone]; bmesh.ops.delete(bm,geom=dead,context='FACES'); wall=bm.copy(); far=lambda f:f.calc_center_median().x<-7; bmesh.ops.delete(bm,geom=[f for f in bm.faces if far(f)],context='FACES'); bmesh.ops.delete(wall,geom=[f for f in wall.faces if not far(f)],context='FACES'); me=GLOW.data.copy(); wall.to_mesh(me); WALL=GLOW.copy(); WALL.data=me; WALL.name='植物墙的光'; sc.collection.objects.link(WALL); MESH.append(WALL); print('WALL FACES',len(wall.faces)); bm.to_mesh(GLOW.data); bm.free(); print('DIGIT FACES OUT',len(dead)); extra=dig+[scr]
DESKG=None
if DESK:   # the glowing things low down (desk lamp bulbs, monitors, coffee machine light) go with the desk lamps
    bm=bmesh.new(); bm.from_mesh(GLOW.data); lo_=bm.copy(); bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.calc_center_median().z<DESK],context='FACES'); bmesh.ops.delete(lo_,geom=[f for f in lo_.faces if f.calc_center_median().z>=DESK],context='FACES')
    me=GLOW.data.copy(); lo_.to_mesh(me); DESKG=GLOW.copy(); DESKG.data=me; DESKG.name='台灯的光'; sc.collection.objects.link(DESKG); MESH.append(DESKG); bm.to_mesh(GLOW.data); bm.free(); lo_.free(); print('DESK GLOW FACES',len(me.polygons),'HIGH',len(GLOW.data.polygons),flush=True)
# ---------- the plant wall: white light with its own fall from the top (the program gives the colour), the leaves behind it as three soft shadows, the glass ----------
def emission(name,attr):
    m=bpy.data.materials.new(name); m.use_nodes=True; n=m.node_tree; n.nodes.clear(); o=n.nodes.new('ShaderNodeOutputMaterial'); e=n.nodes.new('ShaderNodeEmission'); n.links.new(e.outputs[0],o.inputs[0])
    if attr: t=n.nodes.new('ShaderNodeAttribute'); t.attribute_name=attr; n.links.new(t.outputs['Color'],e.inputs[0])
    else: e.inputs[0].default_value=(1,1,1,1)
    return m
hy=np.array([v.co.z for v in WALL.data.vertices]); fall=.35+.9*np.clip(hy/3.2,0,1.2)+1.1*np.exp(-np.maximum(3.3-hy,0)*3.4); t=WALL.data.attributes.new('w','FLOAT_COLOR','POINT'); t.data.foreach_set('color',np.repeat(fall[:,None],4,1).astype(np.float32).ravel()); WALL.data.materials.clear(); WALL.data.materials.append(emission('墙光','w'))
bm=bmesh.new(); bm.from_mesh(LEAF[0].data); bm.faces.ensure_lookup_table(); is_back=lambda f:(lambda q:q.x<-6.16 and q.z<3.45)(f.calc_center_median()); soft=[]; back=bm.copy()
bmesh.ops.delete(back,geom=[f for f in back.faces if not is_back(f)],context='FACES'); bmesh.ops.delete(bm,geom=[f for f in bm.faces if is_back(f)],context='FACES'); bm.to_mesh(LEAF[0].data); WHITE=emission('剪影',None)
for lo,hi,more in ((0,.19,()),(.19,.5,((2.62,.45),(-1.55,-.55))),(.5,9,((.95,.75),(-2.2,.2)))):   # more: the neighbouring leaves once more, so that the wall is dense
    b_=back.copy(); bmesh.ops.delete(b_,geom=[f for f in b_.faces if not lo<=-6.15-f.calc_center_median().x<hi],context='FACES'); me=bpy.data.meshes.new('墙后叶'); b_.to_mesh(me); b_.free(); me.materials.append(WHITE); g=[]
    for dz,dy in ((0,0),)+more: o=bpy.data.objects.new('墙后叶',me); o.location=(0,-dz,dy); sc.collection.objects.link(o); o.hide_render=True; g.append(o)
    soft.append(g); print('LEAVES BEHIND',len(me.polygons))
q=[(-6.16,-z,y) for z,y in ((-14.6,.06),(-7.3,.06),(-7.3,3.2),(-14.6,3.2))]; me=bpy.data.meshes.new('玻璃'); me.from_pydata(q,[],[(0,1,2,3)]); t=me.attributes.new('w','FLOAT_COLOR','POINT'); t.data.foreach_set('color',np.array([(1,p[2]/3.2,(p[1]-7)/8,1) for p in q],np.float32).ravel()); GLASS=bpy.data.objects.new('玻璃',me); sc.collection.objects.link(GLASS); GLASS.visible_diffuse=GLASS.visible_glossy=GLASS.visible_shadow=GLASS.visible_transmission=GLASS.visible_volume_scatter=False; PANE=emission('玻璃值','w'); MESH.append(GLASS)
for o in extra: o.hide_render=True

# ---------- the layers ----------
bg=sc.world.node_tree.nodes['Background'].inputs[1]; w0=bg.default_value; room=[o for o in MESH if o not in LEAF and o not in extra]; out_=[ob[n] for n in ('窗外雨林','雨林远景','雨林地面','植物墙底','植物墙背光') if n in ob]
GROUP=dict(S=['太阳'],D=['窗光','正面补光'],P=['吊灯','台灯'],N=['辉光管'],W=[]); TOP=dict(S=16,D=4,P=8,N=4,W=4,K=12)   # S up to 16: a strong sun through the window must not clip
if DESK: GROUP.update(P=['吊灯'],K=['台灯'])
def light(g):
    for l in LIGHT: l.hide_render=not any(l.name.startswith(n) for n in GROUP[g])
    bg.default_value=w0 if g=='D' else 0; GLOW.hide_render=g!='P'; WALL.hide_render=g!='W'
    if DESKG: DESKG.hide_render=g!='K'
    for o in out_: o.hide_render=False
    for o in out_:                                   # outside only shines in daylight; otherwise it is a black backdrop
        for i,m in enumerate(o.material_slots): m.material=keep[o.name][i] if g=='D' else DARK[keep[o.name][i].name]   # dark but still see-through where a picture is (painted sprites keep their leaf-shaped shadows)
BLACK=None; keep={o.name:[m for m in o.data.materials] for o in out_}; BLACK=bpy.data.materials.new('黑'); BLACK.use_nodes=True; BLACK.node_tree.nodes.clear(); q_=BLACK.node_tree.nodes.new('ShaderNodeOutputMaterial'); h_=BLACK.node_tree.nodes.new('ShaderNodeEmission'); h_.inputs[1].default_value=0; BLACK.node_tree.links.new(h_.outputs[0],q_.inputs[0])
def dark(m):   # the same material without light: emission strength 0, transparency kept
    d_=m.copy(); d_.name=m.name+'_暗'
    for n_ in d_.node_tree.nodes:
        if n_.type=='EMISSION': n_.inputs['Strength'].default_value=0
    return d_
DARK={m.name:dark(m) for ms in keep.values() for m in ms}
GLASS.data.materials.append(BLACK); enc=lambda x,g:np.clip(x/TOP[g],0,1)**(1/2.2); masks={}
from mathutils import Vector
SUNOBJ=ob.get('太阳')
for g,i in ([('S',i) for i in range(len(SUNS))] if SUNS else [('S',None)])+[(g,None) for g in 'DPNW'+('K' if DESK else '')]:
    n_=g+('' if i is None else str(i))
    if ONLY and n_ not in ONLY: continue   # options 'only': ["D","P",...] renders just these light groups again (the rest of the folder stays)
    light(g)
    if i is not None: SUNOBJ.rotation_euler=Vector((SUNS[i][0],-SUNS[i][2],SUNS[i][1])).to_track_quat('Z','Y').to_euler(); bpy.context.view_layer.update(); print('SUN',i,SUNS[i],flush=True)
    if AIR: AIR.visible_camera=True
    x=shoot('room_'+n_,room)
    if g=='D': x[...,:3]+=(1-x[...,3:])*np.array(sc.world.node_tree.nodes['Background'].inputs[0].default_value[:3])*w0   # the bare sky
    png16('room_'+n_,enc(flat(x)[...,:3],g))
    for nm,o,hold in (('plants',LEAF[0],[m for m in room if m is not AIR]),('front',LEAF[1],[m for m in room if m is not AIR])):
        x=flat(shoot(nm+'_'+n_,[o],hold)); png16(nm+'_'+n_,enc(x[...,:3],g)); masks[nm]=x[...,3]
# ---------- the frosted glass: red = where it is seen, green = height, blue = how far back; and the three soft shadows (near, middle, far) ----------
for l in LIGHT: l.hide_render=True
if DESKG: DESKG.hide_render=True   # as GLOW: not a holdout in the glass picture
GLASS.data.materials[0]=PANE; png16('pane',flat(shoot('pane',[GLASS],[m for m in room if m not in (AIR,GLASS,WALL)],16,False))[...,:3]); GLASS.data.materials[0]=BLACK; pic=[]
for g_,sg in zip(soft,(1.3,4.2,11)):
    for o in g_: o.hide_render=False; MESH.append(o)
    pic.append(blur(flat(shoot('soft',g_,(),16,False))[...,3],sg))
    for o in g_: o.hide_render=True; MESH.remove(o)
png16('frost',np.stack(pic,-1))
# ---------- how far each leaf swings (green) and its phase (blue); red: cover ----------
for l in LIGHT: l.hide_render=True
bg.default_value=0; GLOW.hide_render=WALL.hide_render=True
if DESKG: DESKG.hide_render=True
SW=bpy.data.materials.new('摆'); SW.use_nodes=True; n=SW.node_tree; n.nodes.clear(); a1=n.nodes.new('ShaderNodeAttribute'); a1.attribute_name='sway'; e1=n.nodes.new('ShaderNodeEmission'); o1=n.nodes.new('ShaderNodeOutputMaterial'); n.links.new(a1.outputs['Vector'],e1.inputs[0]); n.links.new(e1.outputs[0],o1.inputs[0])
for nm,o in (('plants',LEAF[0]),('front',LEAF[1])):
    o.data.materials.clear(); o.data.materials.append(SW); x=flat(shoot(nm+'_sway',[o],[m for m in room if m is not AIR],4,False)); w=blur(x[...,3],6)+1e-3; png16(nm+'_mask',np.stack([masks[nm],blur(x[...,0],6)/w/.1,blur(x[...,1],6)/w],-1))
for o in LEAF: o.hide_render=True
# ---------- monitors: red, green = picture cell, blue = which one; digits 0-9 in all four tubes, below one another: red sharp, green and blue its glow ----------
base=[m for m in room if m is not AIR]
if AIR: AIR.hide_render=True
scr.hide_render=False; cy.pixel_filter_type='BOX'; x=flat(shoot('screens',[scr],[m for m in base if m is not GLOW and m is not DESKG],1,False),True); png16('screens',x[...,:3]*(x[...,3:]>.99)); scr.hide_render=True; cy.pixel_filter_type='BLACKMAN_HARRIS'; pic=[]
for o in dig: o.hide_render=False; pic.append(flat(shoot(o.name,[o],(),16,False))[...,3]); o.hide_render=True
al=np.max(pic,0); ys,xs=np.nonzero(al>.05); x0,x1,y0,y1=max(xs.min()-40,0),xs.max()+40,max(ys.min()-40,0),ys.max()+40; png16('digits',np.concatenate([np.stack([q[y0:y1,x0:x1],blur(q[y0:y1,x0:x1],3),blur(q[y0:y1,x0:x1],10)],-1) for q in pic]))
mid=[]
for t in range(4):   # where each tube's middle is on the screen
    q=RV[RF[i9[code//10==t]],:3].reshape(-1,3).mean(0)-np.array(Y['eye']); q=np.array([q[0],-q[2],q[1]])@np.array(Y['R']); u,v=(Y['cx']+Y['f']*q[0]/-q[2])/Y['W'],1-(Y['cy']+Y['f']*q[1]/-q[2])/Y['H']; mid.append(int(np.argmin((U-u)**2+(V-v)**2)%2240)-int(x0))
ed=[(a+b)/2 for a,b in zip(mid,mid[1:])]; json.dump(dict(digits=[int(x0),int(y0),int(x1-x0),int(y1-y0)],tubes=ed,exposure=sc.view_settings.exposure,top=[TOP[k] for k in 'SDPNW'+('K' if DESK else '')]),open(OUT+'/layout.json','w'),indent=1); print('DONE')
