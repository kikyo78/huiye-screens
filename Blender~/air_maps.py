# blender -b <library.blend> -t 24 --python-exit-code 3 -P air_maps.py -- <out folder> [suns.json]
#   suns.json: a list of directions towards the sun in the room's axes (x, up, z), one sun map each (sunmap0.png ..., values _SunAt0 ...); without it, one for the scene's sun
# Only shapes, no light: what the program needs to draw dust, steam and fireflies itself (Assets/Layers/Layers.hlsl, Air).
#   depth.png   2240 x 1080: how far from the eye the room is, for every pixel of the curved screen (leaves and the air left out)
#   sunmap.png  1024 x 1024: how far the sun reaches, seen from the sun (so the dust shines only in the light shafts)
#   air.json    the numbers that go with them, for scene.json "values"
# Distances are kept as 16 bits in red (high) and green (low); blue = 0 where nothing is hit.
import bpy, numpy as np, sys, os, json, struct, zlib, math, mathutils
OUT=sys.argv[sys.argv.index('--')+1]; os.makedirs(OUT,exist_ok=True); V8=os.path.dirname(bpy.data.filepath); Y=json.load(open(V8+'/eye.json')); C=json.load(open(V8+'/setup.json'))
sc=bpy.context.scene; r=sc.render; cy=sc.cycles; ob=bpy.data.objects; vl=bpy.context.view_layer
pf=bpy.context.preferences.addons['cycles'].preferences; pf.compute_device_type='OPTIX'; pf.get_devices()
for d in pf.devices: d.use=d.type=='OPTIX'
cy.device='GPU'; cy.samples=1; cy.use_denoising=False; cy.use_adaptive_sampling=False; cy.max_bounces=0; cy.filter_width=.01; r.film_transparent=True
try: sc.view_settings.view_transform='Raw'
except TypeError: pass
sc.frame_set(1)
for o in [ob['植物'],ob['前景_伸出屏幕'],ob['窗外雨林']]:
    for m in o.modifiers: m.show_render=False          # leaves at rest, as in room_layers.py
room=lambda b:np.array([b[0],b[2],-b[1]])   # Blender (x, y, z) -> the room's (x, up, z)

# from a pixel of the curved screen to the eye's picture (as in room_layers.py)
MW,MH,S=C['MW'],C['MH'],C['scale']; RAD=MW/6/(math.pi/2); a=math.radians(C['yaw']); X,H=np.meshgrid((np.arange(2240)+.5)/2240*MW-MW/2,MH/2-(np.arange(1080)+.5)/1080*MH); th=np.clip(X/RAD,-math.pi/4,math.pi/4); e=X-th*RAD
p=np.stack([RAD*np.sin(th)+e*.5**.5,H,RAD*np.cos(th)-RAD-np.abs(e)*.5**.5],-1); RY=np.array([[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]]); d=S*p@RY.T+np.array([C['ox'],C['oy'],C['oz']])-np.array(Y['eye']); d=np.stack([d[...,0],-d[...,2],d[...,1]],-1)@np.array(Y['R']); U=(Y['cx']+Y['f']*d[...,0]/-d[...,2])/Y['W']; V=1-(Y['cy']+Y['f']*d[...,1]/-d[...,2])/Y['H']
def flat(im): h,w=im.shape[:2]; return im[np.clip(np.rint(V*h-.5).astype(int),0,h-1),np.clip(np.rint(U*w-.5).astype(int),0,w-1)]   # nearest: distances must not be blended
def exr(path):
    b=open(path,'rb').read(); i=8; Hd={}
    while b[i]:
        j=b.index(0,i); n=b[i:j].decode(); k=b.index(0,j+1); s=struct.unpack('<i',b[k+1:k+5])[0]; Hd[n]=b[k+5:k+5+s]; i=k+5+s
    i+=1; x0,y0,x1,y1=struct.unpack('<4i',Hd['dataWindow']); w,h=x1-x0+1,y1-y0+1; ch=[]; q=Hd['channels']; j=0
    while q[j]: k=q.index(0,j); ch.append(q[j:k].decode()); j=k+17
    z=np.ascontiguousarray(np.frombuffer(b,np.uint8,offset=i+8*h,count=h*(8+w*4*len(ch))).reshape(h,-1)[:,8:]).view(np.float32).reshape(h,len(ch),w); return np.stack([z[:,ch.index(x)] for x in 'RGBA'],-1)
def png(name,dist,hit,lo,hi):
    v=np.rint(np.clip((dist-lo)/(hi-lo),0,1)*65535).astype(np.uint32); x=np.stack([v>>8,v&255,np.where(hit,255,0),np.full_like(v,255)],-1).astype(np.uint8); h,w=x.shape[:2]
    raw=np.concatenate([np.zeros((h,1),np.uint8),x.reshape(h,-1)],1).tobytes(); ck=lambda t,b:struct.pack('>I',len(b))+t+b+struct.pack('>I',zlib.crc32(t+b))
    open(f'{OUT}/{name}.png','wb').write(b'\x89PNG\r\n\x1a\n'+ck(b'IHDR',struct.pack('>2I5B',w,h,8,6,0,0,0))+ck(b'IDAT',zlib.compress(raw,9))+ck(b'IEND',b''))

# every surface shows its distance: along the ray for the eye, along the view for the sun
M=bpy.data.materials.new('距离'); M.use_nodes=True; n=M.node_tree; n.nodes.clear(); o_=n.nodes.new('ShaderNodeOutputMaterial'); em=n.nodes.new('ShaderNodeEmission'); cd=n.nodes.new('ShaderNodeCameraData'); n.links.new(em.outputs[0],o_.inputs[0]); vl.material_override=M
W=sc.world; W.use_nodes=True; W.node_tree.nodes['Background'].inputs[1].default_value=0
def shoot(name,show,key):
    for o in ob:
        if o.type=='MESH': o.hide_render=o not in show
    for l in list(n.links):
        if l.to_node==em: n.links.remove(l)
    n.links.new(cd.outputs[key],em.inputs['Color'])
    s=r.image_settings
    if hasattr(s,'media_type'): s.media_type='IMAGE'
    s.file_format='OPEN_EXR'; s.color_mode='RGBA'; s.color_depth='32'; s.exr_codec='NONE'; r.use_file_extension=False; r.filepath=f'{OUT}/tmp_{name}.exr'; bpy.ops.render.render(write_still=True); x=exr(r.filepath); os.remove(r.filepath); return x
meshes=[o for o in ob if o.type=='MESH' and not o.hide_render]; skip={'空气','植物','前景_伸出屏幕'}; outside={'窗外雨林','雨林远景','雨林地面'}   # outside the window: not in depth.png, so fireflies can fly among those leaves

# ---- the eye ----
r.resolution_percentage=200; x=flat(shoot('depth',[o for o in meshes if o.name not in skip|outside],'View Distance')); hit=x[...,3]>.5; dist=x[...,0]; lo,hi=math.floor(dist[hit].min())-1,math.ceil(dist[hit].max())+1; png('depth',dist,hit,lo,hi); eyeRange=[lo,hi]
print('EYE',lo,hi,hit.mean(),flush=True)

# ---- the sun: an orthographic camera looking along its light, over the whole box; one map per sun direction ----
SUNS=json.load(open(sys.argv[sys.argv.index('--')+2],encoding='utf8')) if len(sys.argv)>sys.argv.index('--')+2 else None
if isinstance(SUNS,dict): SUNS=(SUNS.get('suns') if ('suns' in SUNS or 'desk' in SUNS) else list(SUNS.values())) or None   # the options file of room_layers.py works too
sun=ob['太阳']
box=[o for o in meshes if o.name in ('房间','地板','盒子边框')]; pts=[o.matrix_world@mathutils.Vector(c) for o in box for c in o.bound_box]; mid=sum(pts,mathutils.Vector())/len(pts)
cam=bpy.data.objects.new('太阳相机',bpy.data.cameras.new('太阳相机')); sc.collection.objects.link(cam); cam.data.type='ORTHO'; cam.data.clip_start=.1; cam.data.clip_end=400; sc.camera=cam
r.resolution_x=r.resolution_y=1024; r.resolution_percentage=100; r.pixel_aspect_x=r.pixel_aspect_y=1; cam.data.shift_x=cam.data.shift_y=0
cast=[o for o in meshes if o.name!='空气' and o.visible_shadow]
def see_through(m):   # a picture with alpha decides where this material lets light pass (painted sprites)
    for q in (m.node_tree.nodes if m and m.use_nodes else []):
        if q.type=='TEX_IMAGE' and q.image and q.outputs['Alpha'].is_linked: return q.image
AM={}
def alpha_dist(img):   # distance where the picture is solid, nothing where it is clear
    if img.name in AM: return AM[img.name]
    a_=bpy.data.materials.new('距离_透'); a_.use_nodes=True; t=a_.node_tree; t.nodes.clear(); o2=t.nodes.new('ShaderNodeOutputMaterial'); e2=t.nodes.new('ShaderNodeEmission'); c2=t.nodes.new('ShaderNodeCameraData'); t.links.new(c2.outputs['View Z Depth'],e2.inputs['Color'])
    i2=t.nodes.new('ShaderNodeTexImage'); i2.image=img; i2.extension='CLIP'; tr=t.nodes.new('ShaderNodeBsdfTransparent'); mx=t.nodes.new('ShaderNodeMixShader'); th=t.nodes.new('ShaderNodeMath'); th.operation='GREATER_THAN'; th.inputs[1].default_value=.5; t.links.new(i2.outputs['Alpha'],th.inputs[0]); t.links.new(th.outputs[0],mx.inputs[0])   # solid or clear: a distance must never be blended
    t.links.new(tr.outputs[0],mx.inputs[1]); t.links.new(e2.outputs[0],mx.inputs[2]); t.links.new(mx.outputs[0],o2.inputs[0]); AM[img.name]=a_; return a_
bare=[o for o in cast if not o.material_slots]
for o in bare: o.data.materials.append(M)   # without the global override a bare mesh would be grey, not a distance
keep_m={o:[sl.material for sl in o.material_slots] for o in cast}; sprites=[o for o in cast if any(see_through(m) for m in keep_m[o])]
for o in sprites:   # these get per-slot materials; the global override would make them solid rectangles
    for sl,m in zip(o.material_slots,keep_m[o]): sl.material=alpha_dist(see_through(m)) if see_through(m) else M
vl.material_override=None
for o in cast:
    if o not in sprites:
        for sl in o.material_slots: sl.material=M
hidden_cam={o:o.visible_camera for o in cast}
for o in cast: o.visible_camera=True   # the sun camera must see every shadow caster, the roof that only stops the sun included
sunvals=[]
for i,dv_ in enumerate(SUNS or [None]):
    if dv_ is not None: from mathutils import Vector; sun.rotation_euler=Vector((dv_[0],-dv_[2],dv_[1])).to_track_quat('Z','Y').to_euler(); bpy.context.view_layer.update()
    L=(sun.matrix_world.to_quaternion()@mathutils.Vector((0,0,-1))).normalized(); tag=str(i) if SUNS else ''
    cam.location=mid-L*60; cam.rotation_euler=L.to_track_quat('-Z','Y').to_euler(); bpy.context.view_layer.update(); R_=cam.matrix_world.to_3x3(); rt,up=R_.col[0].normalized(),R_.col[1].normalized()
    ext=max(max(abs((q-cam.location).dot(rt)),abs((q-cam.location).dot(up))) for q in pts); cam.data.ortho_scale=ext*2*1.04
    x=shoot('sunmap'+tag,cast,'View Z Depth'); hit=x[...,3]>.5; dist=x[...,0]; slo,shi=math.floor(dist[hit].min())-1,math.ceil(dist[hit].max())+1; png('sunmap'+tag,dist,hit,slo,shi)
    sunvals.append((tag,[*room(cam.location),cam.data.ortho_scale],[*room(rt),0],[*room(up),0],[*room(L),0],[slo,shi,0,0])); print('SUN',tag,slo,shi,round(float(hit.mean()),3),flush=True)
for o,vc in hidden_cam.items(): o.visible_camera=vc
for o in cast:
    for sl,m in zip(o.material_slots,keep_m[o]): sl.material=m
for o in bare: o.data.materials.pop()
vl.material_override=M; print('SPRITES IN SUNMAP',[o.name for o in sprites],flush=True)

v=lambda name,q:{'name':name,'vector':[round(float(t),5) for t in q]}
json.dump({'values':[
  v('_Eye',[*Y['eye'],0]), v('_ScreenGeo',[MW,MH,S,a]), v('_ScreenAt',[C['ox'],C['oy'],C['oz'],0]), v('_DepthRange',[*eyeRange,0,0]),
  *[v(n+t_,q) for t_,*qs in sunvals for n,q in zip(('_SunAt','_SunRight','_SunUp','_SunAlong','_SunRange'),qs)]]},
  open(f'{OUT}/air.json','w'),ensure_ascii=False,indent=1)
print('DONE',flush=True)
