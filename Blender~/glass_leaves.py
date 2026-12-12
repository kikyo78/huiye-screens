# blender -b --factory-startup --python-exit-code 3 -P glass_leaves.py -- <out folder> [samples] [percent] [wide]   (wide: the same for a screen that lies on its side, 1920 x 480)
# The ground of the portrait screen (480 x 1920): one sheet of frosted glass with leaves behind it. The glass is a real rough pane: what touches it is sharp, what stands further back melts away.
# Two pictures: back.png = light from behind (through the leaves), front.png = light from the room. The program gives both the colour of the hour.
import bpy, numpy as np, sys, os, math, struct, zlib
from mathutils import Matrix, Vector, Euler
A_=[a for a in sys.argv[sys.argv.index('--')+1:] if a!='wide']; OUT=A_[0]; N=int((A_[1:] or ['768'])[0]); PC=int((A_[2:] or ['200'])[0]); os.makedirs(OUT+'/tmp',exist_ok=True)
WIDE='wide' in sys.argv; PX,PY=(1920,480) if WIDE else (480,1920); PW,PH=PX*.62/480,PY*.62/480   # the picture in pixels, the pane in metres
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[1].default_value=0
r=sc.render; cy=sc.cycles; r.engine='CYCLES'; cy.device='GPU'; pf=bpy.context.preferences.addons['cycles'].preferences; pf.compute_device_type='OPTIX'; pf.get_devices()
for d in pf.devices: d.use=d.type=='OPTIX'
rng=np.random.default_rng(7); sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))

# ---------- the leaves as pictures: red = leaf or not, green = veins, blue = tone. x: across, y: from the stalk to the tip ----------
def grid(x0,x1,y0,y1,n=2048): m=int(n*(y1-y0)/(x1-x0)); return np.meshgrid(np.linspace(x0,x1,n),np.linspace(y0,y1,m))
def noise(X,Y,f,seed):
    g=np.random.default_rng(seed).random((64,64)); x,y=X*f+seed*.37,Y*f+seed*.71; i,j=np.floor(x).astype(int),np.floor(y).astype(int); u,v=x-i,y-j; u,v=u*u*(3-2*u),v*v*(3-2*v); q=lambda a,b:g[b%64,a%64]; return (q(i,j)*(1-u)+q(i+1,j)*u)*(1-v)+(q(i,j+1)*(1-u)+q(i+1,j+1)*u)*v
def picture(name,*ch):
    a=np.stack([np.clip(c,0,1) for c in ch]+[np.ones_like(ch[0])],-1).astype(np.float32); im=bpy.data.images.new(name,a.shape[1],a.shape[0],float_buffer=False); im.colorspace_settings.name='Non-Color'; im.pixels.foreach_set(a.ravel()); im.pack(); return im
def monstera(seed,K=9.0,holes=True):
    b=(-.78,.78,-.26,1.08); X,Y=grid(*b); R=np.random.default_rng(seed); ax=np.abs(X); sd=(X>0).astype(int); ct=R.random((2,24)); dp=R.random((2,24)); shift=np.array([0,.45])[sd]
    yy=Y-.34*ax-.34*ax*ax; q=(yy+.16)*K+shift; i=np.clip(np.floor(q).astype(int),0,23); f=q-np.floor(q); mid=np.abs(f-.5)
    t=np.clip((Y+.20+.10*np.minimum(ax,.35))/1.22,1e-4,1); W=.66*np.sin(np.pi*t**.56)**.78*(1-.10*t); grow=sm(.02,.22,Y-.0)*sm(1.0,.80,Y)
    xc=.15+.17*dp[sd,i]+.10*(1-grow); s=np.clip((ax-xc)/np.maximum(W-xc,.02),0,1); on=(ct[sd,i]>.10)*(grow>.02)
    h=(.16*np.sqrt(s)+.17*s**1.6)*on; cut=sm(-.018,.018,mid-h+.0)+(s<=0)  ; W2=W*(1-.10*grow*np.clip(mid*2,0,1)**0*(1-on*0)-.17*on*(1-np.clip((.5-mid)/.5,0,1))**1*0); tip=1-.22*on*grow*np.clip((.5-mid-.16)/.34,0,1)**0*0
    edge=sm(-.004,.004,W*(1-.12*on*grow*(np.abs((f+.5)%1-.5)/.34)**2)-ax); a=edge*np.clip(cut,0,1); a*=1-sm(.0,.012,.018+.42*np.clip(-Y,0,1)-ax)*(Y<0)
    if holes:
        for k,(hx,hw,hf) in enumerate(((.105,.034,.17),(.20,.022,.10))): ok=(R.random((2,24))>(.25 if k==0 else .55))[sd,i]*(grow>.5)*((k==0)|(xc>.26)); a*=1-ok*sm(1.12,.92,np.sqrt(((ax-hx)/hw)**2+((f-.5)/hf)**2))
    side=np.minimum(f,1-f)/K; v=np.exp(-(ax/(.0075*(1.25-t)))**2)+.85*np.exp(-(side/(.0042*(1.15-.7*np.clip(ax/np.maximum(W,.05),0,1))))**2)*(ax>.004)
    f2=((Y-1.05*ax-.1*ax*ax)*62)%1; f2=np.minimum(f2,1-f2); v+=.22*np.exp(-(f2/.13)**2)
    return picture('monstera%d'%seed,a,np.clip(v,0,1),.5*noise(X,Y,5,seed)+.3*noise(X,Y,17,seed+1)+.2*noise(X,Y,60,seed+2)),b
def blade(seed,wide=.17,K=78,tears=7):   # long leaf (bird of paradise)
    b=(-.24,.24,-.04,1.04); X,Y=grid(*b,n=1100); ax=np.abs(X); t=np.clip(Y,1e-4,1); W=wide*np.sin(np.pi*t**.72)**.62; a=sm(-.0015,.0015,W-ax); R=np.random.default_rng(seed); yy=Y-.30*ax-.5*ax*ax; sd=X>0
    for _ in range(tears): y0=R.uniform(.15,.85); s_=R.random()>.5; d=R.uniform(.3,.9); a*=1-(sd==s_)*sm(.0012,-.0012,np.abs(yy-y0)-.014*np.clip((ax/np.maximum(W,.01)-d)/(1-d),0,1))
    f=(yy*K)%1; f=np.minimum(f,1-f); v=np.exp(-(ax/(.0055*(1.2-t)))**2)+.42*np.exp(-(f/.12)**2)+.2*np.exp(-(np.abs(((yy*K*3)%1)-.5)/.2)**2); return picture('blade%d'%seed,a,np.clip(v,0,1),.6*noise(X,Y,9,seed)+.4*noise(X,Y,40,seed+3)),b
def lance():
    b=(-.06,.06,0,1); X,Y=grid(*b,n=256); ax=np.abs(X); t=np.clip(Y,1e-4,1); W=.046*np.sin(np.pi*t**.55)**.75; a=sm(-.0012,.0012,W-ax); f=(X*330)%1; v=np.exp(-(ax/.0028)**2)+.35*np.exp(-(np.abs(f-.5)/.16)**2); return picture('lance',a,np.clip(v,0,1),.7*noise(X,Y,8,3)+.3*noise(X,Y,50,4)),b

def leaf_mat(im,dark,light,through,vein,rough=.36):
    m=bpy.data.materials.new('leaf'); m.use_nodes=True; nt=m.node_tree; n=nt.nodes; n.clear(); L=nt.links.new; N_=lambda t,**k:(lambda x:([setattr(x,a,b) for a,b in k.items()],x)[1])(n.new(t))
    o=N_('ShaderNodeOutputMaterial'); tx=N_('ShaderNodeTexImage',image=im,interpolation='Cubic',extension='CLIP'); sp=N_('ShaderNodeSeparateColor'); L(tx.outputs[0],sp.inputs[0]); co=N_('ShaderNodeTexCoord')
    vo=N_('ShaderNodeTexVoronoi',feature='DISTANCE_TO_EDGE'); vo.inputs['Scale'].default_value=85; L(co.outputs['UV'],vo.inputs['Vector']); net=N_('ShaderNodeMapRange'); net.inputs[1].default_value=0; net.inputs[2].default_value=.09; net.inputs[3].default_value=1; net.inputs[4].default_value=0; L(vo.outputs['Distance'],net.inputs[0])
    def mix(f,a,b,kind='MIX'):
        x=N_('ShaderNodeMix',data_type='RGBA',blend_type=kind); 
        for s,v in ((0,f),(6,a),(7,b)):
            if isinstance(v,(int,float)): x.inputs[s].default_value=v
            elif isinstance(v,tuple): x.inputs[s].default_value=(*v,1)
            else: L(v,x.inputs[s])
        return x.outputs[2]
    def math_(op,a,b):
        x=N_('ShaderNodeMath',operation=op)
        for s,v in ((0,a),(1,b)):
            if isinstance(v,(int,float)): x.inputs[s].default_value=v
            else: L(v,x.inputs[s])
        return x.outputs[0]
    info=N_('ShaderNodeObjectInfo'); lam=mix(sp.outputs[2],dark,light); lam=mix(math_('MULTIPLY',net.outputs[0],.16),lam,vein); front=mix(math_('MULTIPLY',sp.outputs[1],.75),lam,vein)
    thr=mix(sp.outputs[2],tuple(c*.62 for c in through),through); thr=mix(math_('MULTIPLY',net.outputs[0],.22),thr,tuple(min(1,c*1.5) for c in through)); thr=mix(math_('MULTIPLY',sp.outputs[1],.8),thr,tuple(min(1,c*1.25+.06) for c in through)); hs=N_('ShaderNodeHueSaturation'); L(thr,hs.inputs['Color']); L(math_('ADD',.80,math_('MULTIPLY',info.outputs['Random'],.4)),hs.inputs['Value']); L(math_('ADD',.485,math_('MULTIPLY',info.outputs['Random'],.03)),hs.inputs['Hue'])
    bp=N_('ShaderNodeBump'); bp.inputs['Strength'].default_value=.55; bp.inputs['Distance'].default_value=.004; L(math_('ADD',sp.outputs[1],math_('MULTIPLY',net.outputs[0],.25)),bp.inputs['Height'])
    p=N_('ShaderNodeBsdfPrincipled'); L(front,p.inputs['Base Color']); p.inputs['Roughness'].default_value=rough; p.inputs['Specular IOR Level'].default_value=.45; L(bp.outputs[0],p.inputs['Normal']); t=N_('ShaderNodeBsdfTranslucent'); L(hs.outputs[0],t.inputs[0]); L(bp.outputs[0],t.inputs['Normal']); x=N_('ShaderNodeMixShader'); x.inputs[0].default_value=.58; L(p.outputs[0],x.inputs[1]); L(t.outputs[0],x.inputs[2]); tr=N_('ShaderNodeBsdfTransparent'); y=N_('ShaderNodeMixShader'); L(sp.outputs[0],y.inputs[0]); L(tr.outputs[0],y.inputs[1]); L(x.outputs[0],y.inputs[2]); L(y.outputs[0],o.inputs[0]); return m
def surface(name,b,mat,f,nu=72,nv=110,mw=None):   # f(x,y) -> place in the leaf's own space; z = out of the leaf
    x,y=np.meshgrid(np.linspace(b[0],b[1],nu),np.linspace(b[2],b[3],nv)); p=np.stack(f(x,y),-1).reshape(-1,3); M=np.array(mw) if mw is not None else np.eye(4); p=p@M[:3,:3].T+M[:3,3]; lo=.005; p[:,1]=np.where(p[:,1]<lo+.02,lo+.02*np.exp((np.minimum(p[:,1],lo+.02)-lo-.02)/.02),p[:,1])   # a leaf that reaches the glass is pressed flat against it
    i=np.arange((nv-1)*(nu-1)); i=i+i//(nu-1); q=np.stack([i,i+1,i+nu+1,i+nu],1); me=bpy.data.meshes.new(name); me.vertices.add(len(p)); me.vertices.foreach_set('co',p.astype(np.float32).ravel()); me.loops.add(q.size); me.loops.foreach_set('vertex_index',q.ravel().astype(np.int32)); me.polygons.add(len(q)); me.polygons.foreach_set('loop_start',(np.arange(len(q))*4).astype(np.int32)); me.polygons.foreach_set('use_smooth',[True]*len(q))
    uv=me.uv_layers.new(); g=np.stack([(x-b[0])/(b[1]-b[0]),(y-b[2])/(b[3]-b[2])],-1).reshape(-1,2)[q.ravel()]; uv.data.foreach_set('uv',g.astype(np.float32).ravel()); me.update(); me.materials.append(mat); o=bpy.data.objects.new(name,me); sc.collection.objects.link(o); return o
def shape(size,bend=.25,fold=.16,wave=.03,seed=0,roll=0.0):   # arched along the middle, folded at it, wavy at the edge
    R=np.random.default_rng(seed); a,b_,c=R.uniform(0,6.3,3)
    def f(x,y):
        ax=np.abs(x); th=bend*1.6*y; yy=np.where(abs(bend)<1e-3,y,np.sin(th)/max(abs(bend)*1.6,1e-3)*np.sign(bend)); z=-(1-np.cos(th))/max(abs(bend)*1.6,1e-3)*np.sign(bend)-fold*ax**1.25+wave*(np.sin(y*13+a+np.sign(x)*1.3)+.5*np.sin(y*27+b_))*(ax*1.6)**1.5+roll*x*np.abs(x); return x*size*(1-.12*fold),yy*size,z*size
    return f
def at(x,z,d,turn,tilt=0.0,yaw=0.0):   # place on the pane (pixels of the 480 x 1920 picture), distance behind the glass in metres, direction of the tip (degrees, 0 = up, clockwise)
    return Matrix.Translation(((x-PX/2)/PX*PW,d,(PY/2-z)/PY*PH)) @ Matrix.Rotation(math.radians(turn),4,'Y') @ Matrix.Rotation(math.radians(90+tilt),4,'X') @ Matrix.Rotation(math.radians(yaw),4,'Y')
G1=((.020,.085,.018),(.060,.19,.035),(.30,.62,.05),(.30,.45,.16)); G2=((.030,.11,.022),(.085,.22,.045),(.42,.68,.08),(.34,.46,.18)); G3=((.018,.075,.030),(.045,.15,.05),(.20,.50,.10),(.25,.38,.18))
MO=[monstera(s) for s in (3,11,24)]; BL=[blade(s) for s in (2,5)]; LA=lance(); mM=[leaf_mat(im,*G1) for im,_ in MO]; mB=[leaf_mat(im,*(G2 if k else G3),rough=.3) for k,(im,_) in enumerate(BL)]; mL=leaf_mat(LA[0],*G2)
def stalk(p0,p1,p2,rad,mat):
    cu=bpy.data.curves.new('s','CURVE'); cu.dimensions='3D'; cu.bevel_depth=rad; cu.bevel_resolution=5; s=cu.splines.new('BEZIER'); s.bezier_points.add(1); a,b=s.bezier_points; a.co,b.co=p0,p2; a.handle_left=a.co; a.handle_right=Vector(p0).lerp(Vector(p1),.66); b.handle_left=Vector(p2).lerp(Vector(p1),.66); b.handle_right=b.co; cu.materials.append(mat); o=bpy.data.objects.new('s',cu); sc.collection.objects.link(o)
ST=bpy.data.materials.new('st'); ST.use_nodes=True; b_=ST.node_tree.nodes['Principled BSDF']; b_.inputs['Base Color'].default_value=(.07,.17,.04,1); b_.inputs['Roughness'].default_value=.4; b_.inputs['Subsurface Weight'].default_value=.3; b_.inputs['Subsurface Radius'].default_value=(.01,.02,.004)
def mon(k,x,z,d,turn,size,tilt=0,yaw=0,bend=.25,fold=.14,wave=.05,stem=None):
    m=at(x,z,d,turn,tilt,yaw); surface('monstera',MO[k][1],mM[k],shape(size,bend,fold,wave,k+abs(int(x))),mw=m)
    if stem: p=m.to_translation(); e=Vector(((stem[0]-PX/2)/PX*PW,d+stem[2],(PY/2-stem[1])/PY*PH)); stalk(p,p.lerp(e,.45)+Vector((0,.05,.10)),e,.0062*size/.5,ST)
def bla(k,x,z,d,turn,size,tilt=0,yaw=0,bend=.35,fold=.3): surface('blade',BL[k][1],mB[k],shape(size,bend,fold,.02,k+abs(int(z))),48,160,mw=at(x,z,d,turn,tilt,yaw))
def frond(x,z,d,turn,size,n=34,droop=.7,tilt=0,yaw=0,seed=0):
    M0=at(x,z,d,turn,tilt,yaw); R=np.random.default_rng(seed); pts=[]
    for i in range(n+1): t=i/n; pts.append(Vector((0,size*(t-.12*droop*t**3),-size*droop*.35*t**2)))
    for i in range(3,n):
        t=i/n; l=size*.46*math.sin(math.pi*min(t*.86+.10,1))**.7
        for s in (-1,1): an=math.radians(62-34*t+R.uniform(-5,5)); m=M0@Matrix.Translation(pts[i])@Matrix.Rotation(-s*an,4,'Z')@Matrix.Rotation(s*math.radians(18+R.uniform(-9,9)),4,'Y'); surface('l',LA[1],mL,shape(l,.28+R.uniform(0,.25),.5,0,i),5,22,mw=m)
    stalk(M0@pts[0],M0@pts[n//2],M0@pts[n],.0035*size,ST)

# ---------- the picture: sharp leaves where the writing is not, soft ones behind it ----------
if not WIDE:
    mon(0,372,1960,.030,-16,.50,tilt=7,yaw=8,bend=.20,wave=.06,stem=(440,2160,.1)); mon(2,505,250,.022,-112,.40,tilt=5,yaw=-10,bend=.28,fold=.2,stem=(700,120,.05))
    mon(1,30,1800,.10,20,.42,tilt=-8,yaw=-18,bend=.35,stem=(110,2180,.1)); mon(1,-60,560,.16,62,.44,tilt=8,yaw=12,bend=.3); mon(2,470,1330,.26,-48,.46,tilt=12,yaw=20,bend=.4,stem=(560,1900,.15))
    bla(0,70,2010,.20,4,1.10,bend=.22); bla(1,560,1180,.20,-52,.80,yaw=15,bend=.3); bla(1,250,1990,.40,10,1.25,yaw=15,bend=.3); bla(0,-70,1240,.42,34,.95,yaw=-20)
    frond(300,2060,.48,-12,1.15,seed=1); frond(-10,300,.40,128,.80,seed=2); frond(500,940,.60,-68,.90,seed=3)
    mon(1,150,1150,.62,14,.55,bend=.3); bla(0,420,640,.80,-24,.9)
else:
    mon(0,1770,505,.030,-30,.50,tilt=7,yaw=8,bend=.20,wave=.06,stem=(1900,700,.1)); mon(2,250,-20,.022,158,.40,tilt=5,yaw=-10,bend=.28,fold=.2,stem=(330,-200,.05)); mon(1,1480,-40,.06,205,.36,tilt=8,yaw=10,bend=.3,stem=(1440,-220,.05))
    mon(1,60,470,.10,38,.42,tilt=-8,yaw=-18,bend=.35,stem=(-60,640,.1)); mon(2,820,560,.20,-20,.48,tilt=12,yaw=20,bend=.4); mon(1,1180,40,.26,150,.44,tilt=8,yaw=12,bend=.3)
    bla(0,430,600,.20,14,.85,bend=.22); bla(1,1330,590,.22,-28,.90,yaw=15,bend=.3); bla(1,690,-120,.40,192,.85,yaw=15,bend=.3); bla(0,1000,620,.42,8,.95,yaw=-20); bla(0,1930,60,.34,-70,.85)
    frond(300,620,.48,30,1.0,seed=1); frond(1120,-120,.40,200,.80,seed=2); frond(1650,600,.60,-35,.95,seed=3); frond(760,300,.70,70,.9,seed=4)

# ---------- glass, light, camera ----------
gm=bpy.data.materials.new('glass'); gm.use_nodes=True; nt=gm.node_tree; n=nt.nodes; n.clear(); o=n.new('ShaderNodeOutputMaterial'); g=n.new('ShaderNodeBsdfRefraction'); g.distribution='GGX'; g.inputs['Roughness'].default_value=.38; g.inputs['IOR'].default_value=1.30; gl=n.new('ShaderNodeBsdfGlossy'); gl.inputs['Roughness'].default_value=.42; fr=n.new('ShaderNodeFresnel'); fr.inputs[0].default_value=1.45; mx=n.new('ShaderNodeMixShader'); nz=n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value=900; nz.inputs['Detail'].default_value=3; tc=n.new('ShaderNodeTexCoord'); bu=n.new('ShaderNodeBump'); bu.inputs['Strength'].default_value=.10; bu.inputs['Distance'].default_value=.0004
for a,b in ((tc.outputs['Object'],nz.inputs[0]),(nz.outputs[0],bu.inputs['Height']),(bu.outputs[0],g.inputs['Normal']),(bu.outputs[0],gl.inputs['Normal']),(fr.outputs[0],mx.inputs[0]),(g.outputs[0],mx.inputs[1]),(gl.outputs[0],mx.inputs[2]),(mx.outputs[0],o.inputs[0])): nt.links.new(a,b)
def plane(name,loc,sx,sz,mat,rot=(math.pi/2,0,0)): bpy.ops.mesh.primitive_plane_add(size=1,location=loc,rotation=rot); o=bpy.context.object; o.name=name; o.scale=(sx,sz,1); o.data.materials.append(mat); return o
def lamp(v):
    m=bpy.data.materials.new('e'); m.use_nodes=True; n=m.node_tree.nodes; n.clear(); e=n.new('ShaderNodeEmission'); e.inputs[1].default_value=v; o=n.new('ShaderNodeOutputMaterial'); m.node_tree.links.new(e.outputs[0],o.inputs[0]); return m
pane=plane('pane',(0,0,0),PW+.8,PH+.8,gm); back=plane('back',(0,1.35,0),PW+3.4,PH+3.4,lamp(1.0)); fl=[plane('f1',(-1.5,-1.7,.9),1.3*(2 if WIDE else 1),1.6,lamp(22.0),(math.radians(80),0,math.radians(-42))),plane('f2',(1.7,-2.0,-.4),1.0,1.8,lamp(8.0),(math.pi/2,0,math.radians(40)))]
for f in fl: f.visible_camera=False
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; co.location=(0,-5,0); co.rotation_euler=(math.pi/2,0,0); cam.type='ORTHO'; cam.sensor_fit='HORIZONTAL'; cam.ortho_scale=PW; cam.clip_end=50
r.resolution_x,r.resolution_y=PX,PY; r.resolution_percentage=PC; cy.max_bounces=14; cy.transmission_bounces=8; cy.diffuse_bounces=5; cy.transparent_max_bounces=48; cy.caustics_refractive=True; cy.caustics_reflective=True; cy.blur_glossy=0; cy.sample_clamp_indirect=8; cy.use_adaptive_sampling=True; cy.adaptive_threshold=.008; cy.use_denoising=True; sc.view_settings.view_transform='Raw'
def exr(path):
    b=open(path,'rb').read(); i=8; H={}
    while b[i]:
        j=b.index(0,i); nm=b[i:j].decode(); k=b.index(0,j+1); s=struct.unpack('<i',b[k+1:k+5])[0]; H[nm]=b[k+5:k+5+s]; i=k+5+s
    i+=1; x0,y0,x1,y1=struct.unpack('<4i',H['dataWindow']); w,h=x1-x0+1,y1-y0+1; ch=[]; q=H['channels']; j=0
    while q[j]: k=q.index(0,j); ch.append(q[j:k].decode()); j=k+17
    d=np.ascontiguousarray(np.frombuffer(b,np.uint8,offset=i+8*h,count=h*(8+w*4*len(ch))).reshape(h,-1)[:,8:]).view(np.float32).reshape(h,len(ch),w); return np.stack([d[:,ch.index(x)] for x in 'RGB'],-1)
def png16(n_,x):
    x=np.rint(np.clip(x,0,1)*65535).astype('>u2'); h,w,c=x.shape; raw=np.concatenate([np.zeros((h,1),np.uint8),np.ascontiguousarray(x).view(np.uint8).reshape(h,-1)],1).tobytes(); chunk=lambda t,b:struct.pack('>I',len(b))+t+b+struct.pack('>I',zlib.crc32(t+b)); open(f'{OUT}/{n_}.png','wb').write(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>2I5B',w,h,16,2,0,0,0))+chunk(b'IDAT',zlib.compress(raw,6))+chunk(b'IEND',b''))
for n_,on in (('back',[back]),('front',fl)):
    for q in [back]+fl: q.hide_render=q not in on
    s=r.image_settings
    if hasattr(s,'media_type'): s.media_type='IMAGE'   # Blender 5; older versions have no such setting
    s.file_format='OPEN_EXR'; s.color_mode='RGB'; s.color_depth='32'; s.exr_codec='NONE'; cy.samples=N; r.use_file_extension=False; r.filepath=f'{OUT}/tmp/{n_}.exr'; bpy.ops.render.render(write_still=True); x=exr(r.filepath); k=max(1,x.shape[0]//PY); x=x.reshape(PY,k,PX,k,3).mean((1,3)) if k>1 else x; print('SHOT',n_,x.mean((0,1)),np.percentile(x,99.5)); png16(n_,np.clip(x/2,0,1)**(1/2.2))   # gamma 2.2, divided by 2
bpy.ops.wm.save_as_mainfile(filepath=OUT+'/tmp/glass_leaves.blend'); print('DONE')
