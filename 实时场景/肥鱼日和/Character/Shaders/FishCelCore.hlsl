// 大肥鱼角色着色器：P09 WhaleCel.cginc 的 URP 17.7 / Linear 移植。
// 计算仍在 Gamma「调色空间」里做（toArtist 进、toDisplay 出），换成精确 sRGB 曲线，Linear 下与 Gamma 基准一致。
// 光照参数全是全局量（_Fish*），不在 Properties / UnityPerMaterial 里，SRP Batcher 兼容。
#ifndef FISH_CEL_CORE
#define FISH_CEL_CORE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Assets/DaFeiYu3D/Shaders/FishTone.hlsl"

CBUFFER_START(UnityPerMaterial)
    float _Layer, _Class, _InkTest, _InkMask, _Culling, _DistanceComp, _IrisValue, _ClassMask;
    float4 _DarkInk, _BlueInk, _SkinInk, _LaceInk, _Tint;
CBUFFER_END

TEXTURE2D(_MainTex);       SAMPLER(sampler_MainTex);
TEXTURE2D(_SurfaceN);      SAMPLER(sampler_SurfaceN);
TEXTURE2D(_RegionsM);      SAMPLER(sampler_RegionsM);
TEXTURE2D(_AccentsA);      SAMPLER(sampler_AccentsA);
TEXTURE2D(_FaceLight);     SAMPLER(sampler_FaceLight);
TEXTURE2D(_FinT);          SAMPLER(sampler_FinT);
TEXTURE2D(_HairInk);       SAMPLER(sampler_HairInk);
TEXTURE2D(_TemplePigment); SAMPLER(sampler_TemplePigment);
TEXTURE2D(_TideHair);      // 原版借 _TemplePigment 的采样器
TEXTURE2D(_ShellLace);     // 同上
TEXTURE2D(_FlukePigment);  SAMPLER(sampler_FlukePigment);
TEXTURE2D(_Ramp);          // 无 mip，双线性：sampler_LinearClamp
TEXTURE2D(_LUT);
TEXTURE2D(_EyeControl);
TEXTURE2D(_FishLockID);    // 发片 ID（注入 Pass A 写），点采样

// ---- 全局量（FishCharacter.ApplyShading 每次 Render 前设）----
float4 _FishLightDir, _FishSunDir, _FishSun, _FishSky, _FishFloor, _FishFaceAnchor, _FishCrownPivot, _FishLids;
float _FishWorldMix, _FishLightMix, _FishShine, _FishLutMix, _FishInkWidth, _FishSeamLine, _FishStrandLine;
float _FishSkinWidth, _FishHairContact, _FishBrowVeil, _FishFlush, _FishTightLids, _FishLipOpacity;
float4 _FishRoom[7], _FishFill[7];   // 房间的环境探针、额外的间接光（台灯光斑从桌面弹上来的；以后是各层烘焙的 SH）：线性，完整的 L2，排法同 unity_SHA* / SHB* / SHC
float _FishRim;                      // 太阳（月亮）的轮廓光再加几倍，FishLight 写；没写过是 0，和 P09 一样
float4 _FishEdge;                    // 太阳照出来的窄边：rgb 颜色（调色空间，暖白）、a 多重，FishLight 写；没写过是 0
float4 _FishSkyEdge, _FishWinDir;    // 她在影子里时天光勾的边：颜色（调色空间，偏冷）、多重；窗在哪边（世界方向）。FishLight 写；没写过是 0
float _FishGloss;                    // 在房间里，头发的亮丝和发梢的浅蓝再加多少；没写过是 0，和 P09 一样
float _FishRoomOn;                   // 0：没给探针（肖像、别的工程），照旧用天光和地面两个颜色
float _FishYaw, _FishSignedYaw, _FishLockStrength, _FishLockReady, _FishGammaProof, _FishLampMix, _FishBlendFix, _FishHairCap;

#define _LightDir       _FishLightDir     // 赛璐璐主光（太阳和台灯按亮度加权）
#define _SunDir         _FishSunDir       // 太阳本身，只用在 inRoom 的太阳项
#define _SunRadiance    _FishSun
#define _SkyBounce      _FishSky
#define _FloorBounce    _FishFloor
#define _FaceAnchor     _FishFaceAnchor
#define _CrownPivot     _FishCrownPivot
#define _LidWeight      _FishLids
#define _WorldMix       _FishWorldMix
#define _LightMix       _FishLightMix
#define _Shine          _FishShine
#define _LutMix         _FishLutMix
#define _InkWidth       _FishInkWidth
#define _SeamLine       _FishSeamLine
#define _StrandLine     _FishStrandLine
#define _SkinWidth      _FishSkinWidth
#define _HairContact    _FishHairContact
#define _BrowVeil       _FishBrowVeil
#define _TasteFlush     _FishFlush
#define _TightLids      _FishTightLids
#define _LipOpacity     _FishLipOpacity
#define _Yaw            _FishYaw
#define _SignedAngle    _FishSignedYaw
#define _LockStrength   _FishLockStrength
#define _WhaleLockReady _FishLockReady

struct appdata_whale {
    float4 vertex:POSITION;
    float3 normal:NORMAL;
    float4 tangent:TANGENT;
    float2 uv:TEXCOORD0;
    float2 pen:TEXCOORD1;
    float2 local:TEXCOORD2;
    float2 panels:TEXCOORD3;
    float4 color:COLOR;
};
struct v2p {
    float4 pos:SV_POSITION;
    float4 uv:TEXCOORD0;
    half4 ink:TEXCOORD1;
    float3 world:TEXCOORD2;
    half3 n:TEXCOORD3;
    half cloth:TEXCOORD4;   // 1：裙子（切线 w=-1 的点）
    half4 pigment:COLOR;
};

// sRGB 贴图采样后（硬件已解码）回到原图的 Gamma 值；材质颜色（Unity 已线性化）同样回到原值。
float3 toArtist(float3 c){ return LinearToSRGB(max(c,0)); }
// 最终输出。_FishGammaProof=1 时直接输出 Gamma 值（只用于验证移植：混合和 MSAA 解析都在 Gamma 空间，和基准同口径）。
// B 3.4 #2：P09 的 LDR 缓冲会截到 1，这里先 saturate 再出，场景光下浅色蕾丝、发箍不会冲进柔光。
// 出着色器之前再过一遍合成曲线的反函数（fishUndo，FishTone.hlsl）：中性白光、0 EV 下屏幕上就是这里算出来的颜色。
float3 toDisplay(float3 c){ c=saturate(c); return _FishGammaProof>.5 ? c : fishUndo(SRGBToLinear(c)); }
// 线性空间里加过台灯的结果收尾：超过 1 时整体按比例压回来（保色相，不按通道截）。
float3 finishLinear(float3 c){ c=max(c,0); c/=max(1,max(c.r,max(c.g,c.b))); return _FishGammaProof>.5 ? LinearToSRGB(c) : fishUndo(c); }

float4 clipOf(float3 p){ return TransformObjectToHClip(p); }
// 半透明叠加在线性缓冲里混合，深色笔画（睫毛、透眉）会比 Gamma 基准浅一截。按「底下是 under 这种颜色」把覆盖率换算成
// 线性混合下等效的覆盖率：a*s+(1-a)*under 在 Gamma 空间的结果，换回线性后反解 a'。只对比底色深的笔画做（浅色叠深色不动）。
float gammaCoverage(float3 s,float a,float3 under){
    if(_FishGammaProof>.5 || _FishBlendFix<.5 || a<=0 || a>=1) return a;
    const float3 w=float3(.2126,.7152,.0722);
    float Ls=dot(fishUndo(SRGBToLinear(saturate(s))),w), Lu=dot(fishUndo(SRGBToLinear(under)),w);   // 混合发生在反补偿以后的值上
    if(Ls>Lu*.9) return a;
    float Lr=dot(fishUndo(SRGBToLinear(saturate(a*s+(1-a)*under))),w);
    return saturate((Lr-Lu)/(Ls-Lu));
}

// 裙骨有拉长、压扁，引擎拿骨头矩阵直接乘法线，方向会歪几十度。裙子的法线、切线两格存的是布面里两条垂直的方向（切线 w=-1 作记号，FishSkirtSetup 写的），蒙完再叉乘才是真正的朝向
float3 clothNormal(float3 n,float4 t){ return t.w<0?cross(n,t.xyz):n; }
v2p surfaceVertex(appdata_whale v){
    v2p o=(v2p)0;
    precise float4 p=clipOf(v.vertex.xyz);   // 两个 ZTest Equal 的 Pass 共用这条路径，深度逐位一致
    o.pos=p;
    o.world=TransformObjectToWorld(v.vertex.xyz);
    o.n=TransformObjectToWorldNormal(clothNormal(v.normal,v.tangent));
    o.cloth=v.tangent.w<0;
    o.pigment=v.color;
    o.uv=float4(v.uv,v.local);
    o.ink=float4(v.pen,v.panels);
    return o;
}
float objectScale(){ return length(mul((float3x3)UNITY_MATRIX_M,float3(0,1,0))); }
float3 viewAt(float3 p){
    return normalize(lerp(_WorldSpaceCameraPos-p,UNITY_MATRIX_V[2].xyz,unity_OrthoParams.w));
}
float3 grade(float3 c){
    float3 a=saturate(c)*31.;
    float i=floor(a.z);
    float2 uv=(float2(32*i+a.x,a.y)+.5)/float2(1024,32);
    float3 l=SAMPLE_TEXTURE2D_LOD(_LUT,sampler_LinearClamp,uv,0).rgb;
    float3 r=SAMPLE_TEXTURE2D_LOD(_LUT,sampler_LinearClamp,uv+float2(i<31?.03125:0,0),0).rgb;
    return lerp(c,lerp(l,r,frac(a.z)),_LutMix);
}
float3 hsvShade(float3 col,float shadow){
    float high=max(max(col.r,col.g),col.b);
    float low=min(min(col.r,col.g),col.b);
    float sat=(high-low)/max(high,.0001);
    float3 tint=high-(high-col)*(1+.34*shadow*(1-sat));
    return lerp(col,max(0,tint.brg)*float3(.05,.011,.03)+tint*float3(.91,.87,.87),shadow);
}
float3 mappedNormal(v2p i,float3 n,half3 detail){
    float3 dx=ddx(i.world),dy=ddy(i.world);
    float2 du=ddx(i.uv.xy),dv=ddy(i.uv.xy);
    float3 a=cross(dy,n),b=cross(n,dx);
    float3 t=a*du.x+b*dv.x,bt=a*du.y+b*dv.y;
    float mag=rsqrt(max(max(dot(t,t),dot(bt,bt)),1.e-16));
    float2 s=detail.xy*2-1.004;
    return normalize(n*sqrt(saturate(1-dot(s,s)))+(s.x*t+s.y*bt)*mag);
}
float jawLimit(float3 N){
    float y=mul((float3x3)UNITY_MATRIX_V,N).y;
    return lerp(.176,.099,pow(saturate(-y),4))*sqrt(max(.0001,_SkinWidth));
}
float3 fishSH(float4 c[7],float3 n){
    float4 q=float4(n,1),b=n.xyzz*n.yzzx;
    return max(0,float3(dot(c[0],q),dot(c[1],q),dot(c[2],q))+float3(dot(c[3],b),dot(c[4],b),dot(c[5],b))+c[6].rgb*(n.x*n.x-n.y*n.y));
}
// 这个朝向的环境光（调色空间）。给了探针就直接查探针，和旁边的 Lit 物体是同一个值；从正面、侧面来的光也算得到
float3 roomBounce(float3 n){
    return _FishRoomOn>.5 ? LinearToSRGB(fishSH(_FishRoom,n)) : lerp(_FloorBounce.rgb,_SkyBounce.rgb,smoothstep(-.8,.88,n.y));
}
// 调色空间里的场景光（原 inRoom）：天光、地面反射、太阳。台灯不在这里，见 FishCelLamp.hlsl（线性空间）。
static float fishOut=1;      // 这一点离外轮廓近不近（lockLine 多采一圈发片 ID 得出来）：头发的窄边只给最外一圈，发片弯进去的地方不给
static float fishStrong=1;   // 太阳有多强（0…1）：没有太阳时整个人都算「没晒到」，天光的冷边照样有
static float fishSliver=0;   // 1：两片头发交界处、MSAA 只盖住半个像素的那一条（lockLine 认出来的），不给边光，不然是一串白点
static float fishCloth=0;    // 裙子平摊在坐垫上，镜头几乎贴着布看，整片都会被当成轮廓、叠满太阳的边光，白褶边就糊成一片白：裙子的边光只留一点
static const float CLOTH_EDGE=.25;
float3 inRoom(float3 pigment,float3 n,float3 V,float visibility,float softness,float rim){
    float nl=dot(n,_SunDir.xyz);
    float facing=saturate(dot(n,V));
    float3 bounce=clamp(roomBounce(n),_FishRoomOn>.5?.04:.19,1.27);   // 下限 .19 是 P09 给亮房间定的，夜里会让她比房间亮
    float3 even=_SkyBounce.rgb*float3(.48,.415,.33)+_FloorBounce.rgb*float3(.52,.555,.68);
    if(_FishRoomOn>.5)even=lerp(even,roomBounce(V),.5);
    bounce=lerp(bounce,even,softness*.82);
    // 暖的环境光乘在靛蓝上会发灰发绿（夜里台灯从桌面弹上来的光）：蓝色的头发、裙子、尾巴把光色往冷里带，亮度不变（和 FishCelLamp 一个道理）
    float blue=saturate(1.5*(pigment.b-pigment.r)/max(pigment.b,.08))*saturate((bounce.r-bounce.b)*6);
    if(_FishRoomOn>.5)bounce=lerp(bounce,dot(bounce,float3(.2126,.7152,.0722))*float3(.96,.96,1.30),.72*blue);
    float dim=_FishRoomOn>.5?saturate(dot(bounce,.333)*1.3):1;   // 下面那点冷色补光是固定加上去的，房间暗了要跟着暗
    float broad=smoothstep(-.38,.78,nl);
    float band=smoothstep(.075,.29,nl);
    float3 sun=_SunRadiance.rgb;
    float inRoomSun=_FishRoomOn>.5?1.:0.;   // 在房间里：没晒到的地方太阳一点都不给（原来各项都漏两成到五成，她在窗格外面也带着太阳色）
    float direct=lerp(band,broad,.81)*saturate(visibility);
    if(_Layer>1.5 && _Layer<2.5){
        direct=.36*broad*lerp(.48+.52*saturate(visibility),saturate(visibility),inRoomSun);
        rim*=.38;
    }
    float3 base= pigment*bounce*(.965+.035*saturate(n.y+.2));
    base+=pigment*sun*(.268-.084*softness)*direct*((_Layer>.5&&_Layer<1.5)?1.+inRoomSun*1.1*saturate(1.-1.5*dot(pigment,float3(.24,.61,.15))):1.);   // 头发的底子压深了，晒到的地方要真的亮起来
    float wrap=smoothstep(-.66,.88,nl)*(.4+.6*lerp(1.,visibility,fishStrong));
    float response=smoothstep(.09,.42,dot(pigment,float3(.24,.61,.15)));
    float spread=smoothstep(.05,.69,1.-facing)*wrap;
    base+=response*(float3(.011,.019,.033)*wrap*dim+sun*spread*lerp(1.,saturate(visibility),inRoomSun)*float3(.029,.027,.034))*(1.-.59*softness);
    base+=float3(.015,.009,.006)*smoothstep(.1,.84,-n.y)*response*_FloorBounce.rgb;
    float grazing=pow(1-facing,2.34)*smoothstep(-.27,.41,nl);
    float hairy=(_Layer>.5 && _Layer<1.5 && _FishRoomOn>.5)?1.:0.; float3 own=lerp(1.,saturate(pigment*1.9),.75*hairy)*(1.-fishSliver*hairy);   // 头发的弯面多，边光带上发色，免得一绺绺连成白片
    base+=sun*(.027*direct+own*rim*(1+_FishRim)*grazing*lerp(.21+.79*visibility,visibility,inRoomSun));
    base+=float3(.034,.021,.019)*saturate(dot(bounce,.333));
    // 窄边：只在最外一圈，宽的那道加强了整片后发会发白。墨线（深色）上不加
    base=lerp(base,_FishEdge.rgb,saturate(lerp(1,CLOTH_EDGE,fishCloth)*fishOut*_FishEdge.a*pow(1-facing,4.)*smoothstep(-.27,.30,nl)*lerp(.5+.5*visibility,visibility,inRoomSun)*smoothstep(.10,.30,dot(pigment,float3(.24,.61,.15))))*(1.-fishSliver*hairy));   // 是混过去，不是加上去：暖白加在蓝头发上只会变成淡紫
    // 没晒到的地方：窗外的天光勾一道很淡的冷边，朝窗的一侧
    base=lerp(base,_FishSkyEdge.rgb,saturate(fishOut*_FishSkyEdge.a*pow(1-facing,5.)*smoothstep(-.35,.45,dot(n,_FishWinDir.xyz))*(1.-saturate(visibility)*fishStrong)*smoothstep(.10,.30,dot(pigment,float3(.24,.61,.15))))*(1.-fishSliver*hairy));
    return lerp(pigment,base,_WorldMix);
}

// ---- 发片墨线（原 PetalInk.cginc）----
float4 lockAt(float2 uv){ return SAMPLE_TEXTURE2D_LOD(_FishLockID,sampler_PointClamp,uv,0); }
float lockLine(v2p i,float strand,float height) {
    if(_WhaleLockReady<.5 || _LockStrength<.001 || _InkWidth<.01)return 0.;
    float2 uv=i.pos.xy/_ScreenParams.xy;
    float4 c=lockAt(uv);
    if(c.a<.5)return _SeamLine>.001?1.32:0.;   // MSAA 边缘：像素中心落在她外面，ID 是空的，但这几个采样点就在轮廓上，按外轮廓上墨（不然描边外侧会漏出一串发色亮点）
    if(abs(c.r*16.-1.-strand)>.24){fishSliver=1.;return 0.;}
    float scale=objectScale();
    float unit=.5*_ScreenParams.y*abs(UNITY_MATRIX_P._m11)*scale/(730.*max(TransformWorldToHClip(i.world).w,.001));
    float pen=max(unit,.45*sqrt(_ScreenParams.y/900.))*_InkWidth;
    float contour=clamp(pen*4.13,1.32,11.);
    float radius=clamp(pen*lerp(1.62,2.07,smoothstep(240.,451.,height))*_SeamLine,.87,6.);
    float q=0,outer=0,far=0,ring=contour*lerp(2.2,1.5,saturate(_FishEdge.a));   // 窄边从墨线往里多宽。后面的发片统一过朝向，整片都算「贴着边」，全靠这一圈收住：太阳足的时候 2.2 倍会连成奶油色的宽带，收到 1.5；夜里没有太阳边，还是 2.2
    float lower=smoothstep(293.,492.,height);
    [unroll]for(int k=0;k<8;k++){
        float angle=.7853981634*k;
        float2 d=float2(cos(angle),sin(angle))/_ScreenParams.xy;
        float4 s=lockAt(uv+d*radius);
        float a=1.-lockAt(uv+d*contour).a;
        float b=1.-lockAt(uv+d*max(.95,contour*.69)).a;
        outer+=.46*a+.54*b; if(!(k&1)&&_FishEdge.a+_FishSkyEdge.a>.01)far=max(far,1.-lockAt(uv+d*ring).a);
        float pair=round(s.r*16.)-1.;
        float lo=min(pair,strand),hi=max(pair,strand);
        float press=max(c.g,s.g);
        if(lo==0 && hi>=5)press*=lower;
        if(lo==0 && hi==1)press*=smoothstep(174.,236.,height);
        if(lo==0 && hi==2)press*=.72*smoothstep(268.,358.,height);
        if(lo==0 && hi==3)press*=smoothstep(268.,396.,height);
        if(lo==2 && hi==3)press*=.38*smoothstep(331.,401.,height);
        if(lo>=5.)press*=lerp(.12,1.0,smoothstep(145.,338.,height));
        if(hi==14.)press*=.59;
        if(lo==11. && hi==15.)press*=.27;
        if(lo==12. && hi==15.)press*=.44;
        if(lo>=0. && hi!=13.)press*=strand==hi?.91:.59;
        if(lo==5. && hi==6.)press*=.16+1.02*smoothstep(286.,407.,height);
        if(lo>=5. && lo<=6. && (hi==7.||hi==8.))press*=1.43;
        if(lo>=7. && lo<=8. && hi!=13.)press*=1.16;
        if(lo>=9. && hi!=13. && hi!=14.)press*=.58;
        if(hi==11. && lo>=0.)press*=.67;
        if(lo==11. && hi==15.)press*=.4;
        if(lo>=0. && (lo==1. || hi==1.))press*=smoothstep(220.,271.,height);
        if(hi==13.)press=1.08;
        if(lo<0.)press=height<149.?.32:1.21;
        q+=press*s.a*step(.034,abs(s.r-c.r));
    }
    if(_FishEdge.a+_FishSkyEdge.a>.01)fishOut=far;
    float border=smoothstep(.01,2.03,outer)*1.32;
    float join=min(1.23,q*.433)*min(1.,_LockStrength*1.11)*step(.001,_SeamLine);
    return max(border,join);
}
#endif
