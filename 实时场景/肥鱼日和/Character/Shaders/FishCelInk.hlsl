// 注入 Pass 用的顶点/片元：轮廓、发组分隔、脸缘保护、刘海接触线、发釉、发片 ID、眼睛、透眉。
// 都由 FishCharPasses 在相机内部按 LightMode 画（URP 自己不认这些 LightMode）。
#ifndef FISH_CEL_INK
#define FISH_CEL_INK
#include "FishCelCore.hlsl"
#include "Assets/DaFeiYu3D/Shaders/FishRoom.hlsl"
// 描边、唇线、眼睛晒到几成：在房间里按那一扇窗逐像素算（不算叶影，免得线条花）；肖像模式用原来的常数
float sunlit(float3 world,float k){ if(_FishRoomOn<.5)return k; fishStrong=smoothstep(0,.35,max(_FishSun.r,max(_FishSun.g,_FishSun.b))); return sunPane(roomPos(world)).x; }
#ifdef FISH_EYE_LAMP
#include "FishCelLamp.hlsl"
#endif

// ---- SILHOUETTE（WhaleInk）----
v2p edgeVertex(appdata_whale v){
    v2p o=surfaceVertex(v);
    float3 nv=normalize(mul((float3x3)UNITY_MATRIX_V,o.n));
    float2 heading=nv.xy*rsqrt(dot(nv.xy,nv.xy)+.008);
    heading.y*=_ProjectionParams.x;
    float scale=objectScale();
    float projected=.5*_ScreenParams.y*abs(UNITY_MATRIX_P._m11)*scale/(730.*max(o.pos.w,.001));
    float width=projected*max(v.pen.x,0);
    float dd=saturate((1.1-projected)/1.1);
    width=lerp(width,max(width,v.pen.x*.45*pow(max(_ScreenParams.y/900.,.02),.45)),dd*_DistanceComp);
    float trim=v.pen.y>6.5?1.28:v.pen.y>4.5?1.17:v.pen.y>3.5?1.03:1.16;
    width=min(width*trim,11)*_InkWidth;
    o.pos.xy+=heading*width*(2./_ScreenParams.xy)*o.pos.w;
    float bias=.00037*scale*min(1.,v.pen.x);
    o.pos.z+=UNITY_MATRIX_P._m22*(-bias);
    return o;
}
half4 edge(v2p i):SV_Target {
    clip(i.ink.x-.01);
    clip(i.ink.y-1.5);
    float hairSection=floor(i.uv.z);
    if(abs(_Layer-1.)<.1 && i.ink.y<2.5 && (hairSection!=4.) && _WhaleLockReady>.5)discard;
    float id=i.ink.y;
    // 原版在 Linear 下把材质墨色和底色在线性空间混 13%；这里在调色空间混，和 Gamma 基准完全一致。
    float3 c=toArtist(id<2.5?_BlueInk.rgb:id<3.5?_DarkInk.rgb:id<4.5?_LaceInk.rgb:id<5.5?_SkinInk.rgb:_BlueInk.rgb);
    float3 d=toArtist(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.xy).rgb)*i.pigment.rgb;
    c=lerp(c,d*float3(.36,.33,.42),.13);
    if(_Layer>.5 && _Layer<1.5 && id<2.5) c=float3(.186,.215,.398);
    c=toDisplay(inRoom(c,normalize(i.n),viewAt(i.world),sunlit(i.world,.70),1,.038));
    return half4(c*_Tint.rgb,1);
}

// ---- LOCK_SEPARATION（WhaleLockSep）----
v2p lockVertex(appdata_whale v){
    v2p o=edgeVertex(v);
    float4 base=clipOf(v.vertex.xyz);
    float height=(1.-v.panels.y)*768.;
    float group=floor(v.local.x);
    float start=(group>4.5)?smoothstep(305.,422.,height):smoothstep(150.,289.,height);
    if(v.pen.y>6.5)start=1;
    if(group<.5 && v.pen.y<6.5)start=0;
    if(group>1.5 && group<3.5 && v.pen.y<6.5)start*=smoothstep(340.,403.,height);
    o.pos.xy=lerp(base.xy,o.pos.xy,start*.83);
    if(abs(_Layer-1.)>.1||v.pen.x<.1)o.pos=float4(0.,0.,-2.,1.);
    o.ink.x=start;
    return o;
}
half4 lockPixel(v2p i):SV_Target{
    clip(i.ink.x-.05);
    float a=(i.ink.y>6.5)?.98:lerp(.72,.08,_WhaleLockReady);
    return half4(toDisplay(float3(.159,.182,.334))*_Tint.rgb,a*i.ink.x);
}

// ---- PROTECT_CHEEK（WhaleProtect）：和 COLOR 共用 surfaceVertex，ZTest Equal ----
v2p cheekVertex(appdata_whale v) {
    v2p o=surfaceVertex(v);
    if(abs(_Layer-2.)>.1) o.pos=float4(0.,0.,-2.,1.);
    return o;
}
half4 protectRim(v2p i):SV_Target {
    float3 N=normalize(i.n);
    float facing=dot(N,viewAt(i.world));
    float limit=jawLimit(N);
    clip(min(_SkinWidth-.001,limit+.007-facing));
    return 0;
}

// ---- FRINGE_AGAINST_SKIN（WhaleFringe）----
v2p contactVertex(appdata_whale v) {
    v2p o=surfaceVertex(v);
    if(abs(_Layer-1.)>.1){o.pos=float4(0.,0.,-2.,1.);return o;}
    float4 pivot=TransformWorldToHClip(_FaceAnchor.xyz);
    float2 inward=(pivot.xy/max(pivot.w,.0001)-o.pos.xy/max(o.pos.w,.0001))*_ScreenParams.xy;
    inward*=rsqrt(dot(inward,inward)+.01);
    float scale=objectScale();
    float unit=.5*_ScreenParams.y*abs(UNITY_MATRIX_P._m11)*scale/(730.*max(o.pos.w,.001));
    float h=(1-v.panels.y)*768;
    float pen=lerp(1.72,1.91,smoothstep(336.,405.,h))*_SeamLine;
    float width=clamp(unit*pen,.67,13.)*_InkWidth*_HairContact;
    float ax=abs((v.panels.x-.5)*768);
    float tips=smoothstep(402.,416.,h)*(1.-smoothstep(419.,426.,h))*(1.-smoothstep(104.,121.,ax));
    inward.y-=_ProjectionParams.x*.72*tips;
    o.pos.xy+=inward*width*(2./_ScreenParams.xy)*o.pos.w;
    o.pos.z+=UNITY_MATRIX_P._m22*(.0042*scale*_HairContact);
    return o;
}
half4 contactPixel(v2p i):SV_Target{
    clip(.1-abs(_Layer-1.));
    clip(.1-abs(i.ink.y-2.));
    clip(_HairContact*_InkWidth*_SeamLine-.01);
    clip(2.99-floor(i.uv.z));
    float h=(1.-i.ink.w)*768.;
    return half4(toDisplay(lerp(float3(.194,.224,.403),float3(.201,.253,.439),smoothstep(300.,457.,h)))*_Tint.rgb,1);
}

// ---- HAIR_GLAZE（WhaleGlaze）：ZTest Equal ----
half4 veil(v2p i):SV_Target {
    clip(i.ink.y-1.5);
    if(abs(_Layer-1.)<.1 && i.ink.y<2.5 && floor(i.uv.z)>4.5 && _WhaleLockReady>.5)discard;
    float3 v=viewAt(i.world);
    float k=saturate(dot(normalize(i.n),v));
    float amount=.022*pow(1-k,1.8)*SAMPLE_TEXTURE2D(_AccentsA,sampler_AccentsA,i.uv.xy).b;
    return half4(toDisplay(float3(.58,.72,.92)),amount);
}

// ---- 发片 ID（WhaleLockID，原 LockMask.shader）----
struct lockFrame {float4 pos:SV_POSITION;float4 mask:TEXCOORD0;};
lockFrame lockMaskVertex(appdata_whale v){
    lockFrame o;o.pos=clipOf(v.vertex.xyz);
    float id=abs(v.pen.y-2)<.1?floor(v.local.x):abs(v.pen.y-7.)<.1?13:-1;
    float height=(1.-v.panels.y)*768.;
    float ink=smoothstep(148.,288.,height);
    if(id==0||id==4)ink=0;
    if(id==1)ink=.72*smoothstep(146.,213.,height);
    if(id==2||id==3)ink=smoothstep(184.,310.,height);
    if(id==7||id==8)ink=smoothstep(204.,363.,height);
    if(id==9||id==10)ink=smoothstep(309.,409.,height);
    if(id>=11)ink=.89;
    if(id==13)ink=1;
    o.mask=float4((id+1)/16.,ink,saturate(v.pen.x/3.4),1.);
    return o;
}
half4 lockMaskPixel(lockFrame i):SV_Target{return i.mask;}

// ---- 眼睛（WhaleEyes）----
v2p eyeVertex(appdata_whale v){
    v2p o=surfaceVertex(v);
    o.ink.z=SAMPLE_TEXTURE2D_LOD(_EyeControl,sampler_LinearClamp,saturate(v.local),0).b;
    return o;
}
half4 eyes(v2p i):SV_Target {
    float coverage=saturate(i.ink.z);
    if(abs(i.uv.z-.5)<.048 && abs((1.-i.uv.w)*312.+136.-399.5)<4.)coverage*=_LipOpacity;
    float4 ctl=SAMPLE_TEXTURE2D(_FaceLight,sampler_FaceLight,i.uv.zw);
    float3 rgb=grade(i.pigment.rgb*(.986+.014*ctl.g));
    float3 V=viewAt(i.world);
    float lid=i.uv.z>.5?_LidWeight.x:_LidWeight.y;
    float upper=smoothstep(.84,.94,i.pigment.r)*step(.79,i.pigment.b);
    float lower=smoothstep(.7,.78,i.pigment.g)*(1.-upper)*step(.805,i.pigment.b);
    rgb=lerp(rgb,float3(.24,.277,.465),.89*upper*smoothstep(.21,.68,lid));
    rgb=lerp(rgb,float3(.34,.436,.645),.91*lower*smoothstep(.25,.71,lid));
    float3 pigment=rgb;
    rgb=inRoom(rgb,V,V,sunlit(i.world,.52),1,0);
    rgb+=float3(.045,.053,.069)*upper*_WorldMix*(1-smoothstep(.2,.6,lid));
    float blue=smoothstep(.29,.42,i.pigment.b)*smoothstep(.11,.20,i.pigment.b-i.pigment.r);
    float iris=blue*(1.-upper)*(1.-lower);
    float open=1.-smoothstep(.15,.70,lid);
    rgb=lerp(rgb,i.pigment.rgb,iris*.82);
    float water=smoothstep(.32,.46,i.pigment.g);
    rgb+=lerp(float3(-.010,0,.011),float3(-.005,.014,.032),water)*_WorldMix*iris;
    rgb*=lerp(1.,_IrisValue,iris);
    rgb=lerp(rgb,float3(.565,.742,.872),lower*open*.90);
    rgb=lerp(rgb,float3(.988,.955,.925),upper*open*.79);
    coverage=gammaCoverage(rgb,coverage,float3(1.,.896,.81));   // 底下多半是脸皮
    float3 lit=SRGBToLinear(saturate(rgb));
#ifdef FISH_EYE_LAMP
    // 台灯：眼白、虹膜跟着脸一起亮；画好的两点高光换成台灯的颜色，灯越亮越醒目（眼睛「接到」台灯）
    FishLamp lamp=lampLight(i.world,normalize(normalize(i.n)+V),V,i.pos,.45);
    lit+=SRGBToLinear(saturate(pigment))*lamp.body;
    float glow=dot(lamp.flat,float3(.2126,.7152,.0722));
    float3 hue=lamp.flat/max(glow,1e-4);
    lit=lerp(lit,lerp(1,min(hue,1.6),.45),saturate(glow*1.6)*saturate(upper*open*.85+lower*open*.22)*step(1e-4,glow));
    if(_FishRoomOn>.5)lit*=lerp(1,saturate(dot(roomBounce(V),.333)*1.5+.6*glow)*(1-.16*_FishBack.z),_WorldMix);   // 屋里暗了，眼白和高光跟着暗：不然 01:00 眼睛比台灯罩还亮
#endif
    return half4(finishLinear(lit)*coverage*_Tint.rgb,coverage);
}

// ---- 透眉（WhaleBrow）：只在头发挡住眉毛的地方重画眉 ----
half4 brow(v2p i):SV_Target {
    clip(.032-length(i.pigment.rgb-float3(.467,.302,.345)));
    float nearSide=step(0.,(i.uv.z-.5)*_SignedAngle);
    float amount=(1.-smoothstep(87.,105.,_Yaw))*lerp(1.-smoothstep(22.,50.,_Yaw),1.,nearSide);
    float3 V=viewAt(i.world); float facing=abs(dot(V,normalize(_CrownPivot.xyz-i.world)));
    float3 indigo=float3(.166,.181,.318),ink=indigo;
    if(_FishRoomOn>.5)ink*=lerp(1,saturate(dot(roomBounce(V),.333)*1.6-.08),_WorldMix);   // 头发跟着屋里的光暗下去，这截眉是固定颜色，夜里反而比头发亮：也跟着暗。晴天、阴天的白天这里是 1，颜色不变
    return half4(toDisplay(ink)*_Tint.rgb,gammaCoverage(indigo,amount*_BrowVeil*(.87+.13*facing),float3(.35,.40,.63)));   // 底下是刘海
}
#endif
