// COLOR（UniversalForward）：原 fillColor + PetalColor + Silk + LagoonFin，加 URP 主光阴影、灯光层判断和附加灯（台灯，FishCelLamp.hlsl）。
#ifndef FISH_CEL_COLOR
#define FISH_CEL_COLOR
#include "FishCelCore.hlsl"
#include "FishCelLamp.hlsl"
#include "Assets/DaFeiYu3D/Shaders/FishRoom.hlsl"
float _FishHerLeaf;   // 1 = 她受这间屋的窗格管（FishLight 写；别的工程里是 0，等于没有）
static float fishPane=1;   // 这一点晒到几成：窗格 × 叶影，和桌面是同一个函数（sunPane）

float3 fillColor(v2p i, float side, float env){
    float2 uv=i.uv.xy;
    half4 d=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
    half4 dir=SAMPLE_TEXTURE2D(_SurfaceN,sampler_SurfaceN,uv);
    half4 m=SAMPLE_TEXTURE2D(_RegionsM,sampler_RegionsM,uv);
    half4 a=SAMPLE_TEXTURE2D(_AccentsA,sampler_AccentsA,uv);
    half4 skin=SAMPLE_TEXTURE2D(_FaceLight,sampler_FaceLight,i.uv.zw);
    half3 fins=SAMPLE_TEXTURE2D(_FinT,sampler_FinT,i.uv.zw).rgb;
    float3 col=i.pigment.rgb*toArtist(d.rgb);
    float3 baseNormal=normalize(i.n)*side;
    float3 n=mappedNormal(i,baseNormal,dir.rgb);
    float3 V=viewAt(i.world);
    float3 L=normalize(_LightDir.xyz);
    float ndv=saturate(dot(n,V));
    float ndl=dot(n,L);
    float3 H=normalize(V+L+float3(.0001,.0001,0));
    float3 ramp=SAMPLE_TEXTURE2D(_Ramp,sampler_LinearClamp,float2(.5+.48*ndl,m.r)).rgb;
    float sunMax=max(_FishSun.r,max(_FishSun.g,_FishSun.b)),occlusion=1-env*lerp(1,fishPane,.35*saturate(sunMax/1.6));   // 赛璐璐的暗面主要看投影；窗格外面只再深一点
    float lift=(_Layer>1.5 && _Layer<2.5)?.45:0;
    float layer=i.ink.y;
    if(_Layer>1.5 && _Layer<2.5){
        float shade=saturate(.48*(1-skin.g)+.46*(1-smoothstep(-.48,.63,ndl+.17*(skin.r-.5)))+.50*occlusion);
        col=hsvShade(col,shade*_LightMix);
        col+=skin.b*float3(.006,-.010,-.008);
        float facing=saturate(dot(baseNormal,V));
        float limit=jawLimit(baseNormal);
        float aa=min(.15,max(.01,fwidth(facing)*.52));
        float stroke=1-smoothstep(limit-aa,limit+aa,facing);
        float bottom=(1-i.uv.w)*312.+136.;
        float blush=1.-smoothstep(3.,48.,abs(bottom-364.));
        float front=smoothstep(.04,.36,facing);
        col=lerp(col,float3(.988,.325,.305),saturate(_TasteFlush*.54*blush*front));
        float2 eyePoint=float2(abs(i.uv.z-.5)*346.,bottom)-float2(34.,364.);
        float2 slope=float2(76.,22.);
        float progress=saturate(dot(eyePoint,slope)/dot(slope,slope));
        float strokeDistance=length(eyePoint-progress*slope);
        float lineSoft=max(.76,fwidth(strokeDistance)*.57);
        float lineWidth=4.35-.8*progress;
        float closed=(1.-smoothstep(lineWidth-lineSoft,lineWidth+lineSoft,strokeDistance));
        closed*=smoothstep(.76,.96,_TightLids)*(1.-smoothstep(50.,81.,_Yaw))*front;
        col=lerp(col,float3(.096,.094,.192),closed);
        // 下巴底面和脖子口（脸这张网格自己的一块，bottom > 436.4）原来整片上墨：平视时只剩一两个像素宽，正好是下颌线；仰头时露出一大弯深红棕，像张大了嘴。
        // 现在墨只留在离下颌线约两个像素以内，再往里当皮肤的暗面
        float under=smoothstep(436.4,437.7,bottom),inner=under*smoothstep(1.2,2.4,max(bottom-436.4,0.)/max(fwidth(bottom),1e-4));
        col=lerp(col,hsvShade(col,.42),inner);
        stroke=max(stroke,(under-inner)*saturate(_SkinWidth));
        col=lerp(col,toArtist(_SkinInk.rgb),stroke*step(.001,_SkinWidth));
    }else if(layer>.5){
        float z=min(4.,floor(m.r*5.));
        float specPower=lerp(14.,59.,z/4.);
        float3 lit=col*(ramp+float3(.021,.025,.04))*(.88+.12*m.a+.056*m.g)*(1-.21*occlusion);
        float spec=pow(saturate(dot(n,H)),specPower)*(.18+.82*dir.b);
        if(_Layer>.5 && _Layer<1.5){
            float4 region=(z<.5?float4(.95,.81,.17,.43):z<1.5?float4(.98,.72,.26,.34):
                z<2.5?float4(1,.64,.29,.53):z<3.5?float4(1.025,.53,.43,.64):float4(1.035,.48,.36,.47));
            lit=lerp(col,lit,region.g)*region.x;
            float highlight=smoothstep(.56-region.b,.66,spec*1.27+.2*dir.b);
            lit+=float3(.16,.30,.48)*m.b*a.g*highlight*_Shine;
            lit+=float3(.073,.116,.172)*a.b*region.w*pow(1-ndv,2.8)*saturate(ndl+.67);
        }else{
            lit+=float3(.19,.17,.136)*spec*m.b*a.g*_Shine;
        }
        if(layer>5.5){
            float scatter=pow(saturate(-ndl),1+fins.b*4)*fins.g;
            lit+=float3(.02,.08,.115)*scatter*pow(1.34,fins.r);
        }
        col=lerp(col,lit,_LightMix);
    }
    // ---- 头发（原 PetalColor.cginc + Silk.cginc）----
    if (_Layer>.5 && _Layer<1.5 && abs(layer-2)<.1) {
        float height=(1.-i.ink.w)*768.;
        float x=(i.ink.z-.5)*768.;
        float strand=floor(i.uv.z);
        float depth=(frac(i.uv.z)-.5)*768.;
        float angle=atan2(x,depth+6.);
        float2 at=strand>=5.?float2(.5+x/1536.,1.-min(749.,height+260.)/768.):float2(.5+angle*185./1536.,1.-min(347.,height)/768.);
        float2 da=ddx(at),db=ddy(at);
        da.x=clamp(da.x,-.01,.01);
        db.x=clamp(db.x,-.01,.01);
        float3 marks=SAMPLE_TEXTURE2D_GRAD(_HairInk,sampler_HairInk,at,da,db).rgb;
        float3 wash=lerp(float3(.38,.427,.655),float3(.323,.366,.583),smoothstep(107.,336.,height));
        float t=smoothstep(360.,645.,height);
        wash+=float3(.063,.201,.232)*t;
        float swept=step(4.5,strand);
        float temple=1.-step(.5,abs(strand-2.));
        float fringe=1.-step(.5,abs(strand-1.));
        float arched=max(swept,max(temple,fringe));
        float3 scalp=normalize(i.world-_CrownPivot.xyz+float3(.00001,0,0));
        float dome=(1.-smoothstep(288.,470.,height))*step(.01,_CrownPivot.w)*(strand==4.?0.:1.);   // 4 号是呆毛：立在头顶外面，不是头顶壳。套上球面法线会整根朝天、侧对镜头，窄边和台灯边就把整根填白
        float3 horizontal=normalize(scalp*float3(1.,.14,1.));
        baseNormal=normalize(lerp(baseNormal,horizontal,arched*(1.-dome)*.64));
        float templeRoll=temple>.5?saturate(i.uv.w):0.;
        float sharedRoot=(strand==0.||strand==2.)?1.:0.;
        sharedRoot*=smoothstep(72.,119.,abs(x))*(1.-smoothstep(5.,61.,-depth));
        sharedRoot*=1.-smoothstep(262.,332.,height);
        baseNormal=normalize(lerp(baseNormal,scalp,dome*lerp(.86,1.,sharedRoot)));
        float illum=smoothstep(-.59,.9,dot(baseNormal,L)),gloss=_FishGloss*_WorldMix*smoothstep(-.35,.75,dot(baseNormal,L))*(.35+.65*env*lerp(1,fishPane,fishStrong));   // 受光的一侧亮丝更亮（肖像模式是 0）
        env=lerp(env,.85,dome*.68);
        lift=.15+.55*dome;
        wash+=.064*(illum-.53)*_LightMix;
        if(fringe>.5){
            float u=saturate(i.uv.x);
            float v=saturate(1.-i.uv.y);
            float valley=1.-smoothstep(.0,.19,min(u,1.-u));
            float arc=1.-smoothstep(.01,.31,abs(u-.42-.086*sin(v*5.9)));
            float rootFade=smoothstep(164.,315.,height)*.58;
            wash+=float3(.013,.023,.033)*arc*rootFade;
            wash-=float3(.043,.052,.078)*valley*rootFade;
            float crest=smoothstep(.18,.62,u)*(1.-smoothstep(.63,.92,u));
            float inner=.64+.21*sin(v*5.6+.4);
            float largeStroke=smoothstep(.46,.68,v)*(1.-smoothstep(.70,.96,v));
            float cut=u-inner;
            float occl=smoothstep(-.16,-.01,cut)*(1.-smoothstep(-.02,.017,cut));
            wash-=float3(.026,.034,.050)*largeStroke*occl*.42;
            wash+=float3(.016,.029,.040)*largeStroke*crest;
            wash+=float3(.006,.014,.025)*smoothstep(.46,.78,illum)*smoothstep(187.,385.,height)*_Shine;
        }
        if(swept<.5){
            float tips=smoothstep(294.,467.,height)*max(temple,smoothstep(7.,123.,depth));
            wash+=float3(.054,.136,.161)*tips;
            if(strand==4)wash=lerp(wash,float3(.375,.427,.65),.7);
            wash+=float3(.018,.027,.041)*marks.b;
            if((strand==0 || strand==2) && depth>50.)wash=lerp(wash,float3(.221,.25,.459),marks.r*.58);
        }
        float frontMark=max(fringe,smoothstep(125.,153.,abs(angle*185.)));
        float reflected=lerp(frontMark,.105*smoothstep(99.,167.,-depth),swept);
        wash=lerp(wash,float3(.516,.633,.835)+float3(.16,.14,.10)*min(gloss,1.),saturate(marks.g*reflected*_Shine*(1.24+gloss)));
        wash+=float3(-.030,.055,.105)*t*_FishGloss*_WorldMix;   // 发梢往浅蓝走：房间里的光把原来的渐变压平了
        if (arched>.5 && strand<11. && temple<.5 && _StrandLine>.001) {
            float u=saturate(i.uv.x), t2=saturate(1.-i.uv.y);
            float group=step(4.5,strand);
            float centre=step(4.5,strand)*(1.-step(6.5,strand));
            float signU=frac(.5*strand)>.25?1.:-1.;
            float start=(fringe>.5?.33:temple>.5?.37:centre>.5?.47:.54);
            float end=(fringe>.5?.84:temple>.5?.912:centre>.5?.86:.942);
            float time=saturate((t2-start)/(end-start));
            float strength=saturate(sin(PI*time));
            float curve=.126+.092*sin(t2*5.8-.84)+.079*time*time;
            if(temple>.5)curve=.21+.11*sin(t2*5.7-.95)-.044*time;
            if(centre>.5)curve=.233+.14*sin(time*3.47+signU*.65)+.103*time;
            if(strand==7.||strand==8.)curve=.28+.167*sin(3.97*time-.11);
            float offset=u-curve;
            float across=max(.0001,length(float2(ddx(offset),ddy(offset))));
            float px=abs(offset)/across;
            float scale=objectScale();
            float unit=.5*_ScreenParams.y*abs(UNITY_MATRIX_P._m11)*scale/(730.*max(TransformWorldToHClip(i.world).w,.001));
            float width=min(3.2,.47*unit*_InkWidth*_StrandLine)*strength;
            float thinInk=(1.-smoothstep(max(0.,width-.49),width+.55,px))*strength*saturate(width*2.1);
            float twin=u-(.805+.068*cos(5.24*t2+signU*.61)-.061*time*time);
            float pr=saturate(sin(PI*saturate((time-.24)/.665)));
            float taper=1.-smoothstep(.019,.075,abs(twin+.029*pr));
            float dark=1.-smoothstep(.0,.013+min(.017,.62*fwidth(twin)),abs(twin));
            float heightW=smoothstep(163.,265.,height);
            float mask=heightW*(1.-.25*fringe)*(1.-smoothstep(.84,.982,t2));
            mask*=lerp(1.,smoothstep(284.,475.,height),group);
            float shine=(1.-smoothstep(.013,.061,abs(offset-.062)))*strength;
            wash+=float3(.034,.046,.064)*(shine+.85*taper*pr)*mask*_StrandLine;
            wash-=float3(.024,.029,.049)*strength*mask*(1.-smoothstep(.0,.097,abs(offset+.032)))*_StrandLine;
            wash=lerp(wash,float3(.152,.197,.366),saturate((thinInk*.77+dark*.55*pr*_StrandLine)*mask));
            float flick=1.-smoothstep(.005,.025,abs(u-.39-.036*sin(11.1*t2)));
            float flash2=pow(saturate(sin(PI*saturate((t2-.34-.055*signU)/.162))),1.65);
            wash+=float3(.038,.053,.079)*flick*flash2*heightW*_StrandLine;
        }
        float2 templeUV=(float2(12.+step(0.,x)*512.,12.)+i.uv.xy*float2(488.,1000.))/1024.;
        float3 templePaint=toArtist(SAMPLE_TEXTURE2D(_TemplePigment,sampler_TemplePigment,templeUV).rgb);
        if(temple>.5){
            templePaint+=.068*(illum-.5)*_LightMix;
            wash=lerp(wash,templePaint,templeRoll);
        }
        float3 rearPaint=toArtist(SAMPLE_TEXTURE2D(_TideHair,sampler_TemplePigment,i.uv.xy).rgb);
        float flash=smoothstep(.427,.49,rearPaint.r)*(1.-smoothstep(265.,293.,height));
        rearPaint+=float3(.064,.068,.085)*((illum-.54)*_LightMix);
        rearPaint+=(.098*(_Shine-.78)+.085*gloss)*flash;
        rearPaint+=float3(-.030,.055,.105)*t*_FishGloss*_WorldMix+float3(.050,.060,.070)*gloss*smoothstep(.30,.46,rearPaint.b-rearPaint.r*.35)*(1.-t);
        wash=lerp(wash,rearPaint,swept);
        float deep=saturate(_FishGloss*1.4)*_WorldMix;
        // 头顶是一大块平色：从额头往头顶慢慢压暗，加几缕顺着头发走的细线（长短、浓淡不一）
        float crown=(1.-swept)*smoothstep(330.,40.,height)*deep;
        wash*=1.-.20*crown;
        float lane=angle*2.35+.22*sin(angle*3.1+.6)+.00055*height*sin(angle*5.),cell=floor(lane),off=abs(frac(lane)-.5),wide=max(fwidth(lane),1e-4);
        float len=frac(sin(cell*12.99)*43758.5),lock=(1.-smoothstep(.6,1.6,off/wide))*smoothstep(18.+60.*len,90.+60.*len,height)*smoothstep(330.-70.*len,215.-70.*len,height)*(1.-swept)*deep;
        wash=lerp(wash,wash*float3(.66,.70,.80),lock*(.35+.5*len));
        wash+=float3(.030,.045,.065)*(1.-smoothstep(1.2,4.5,abs((frac(lane)-.5)/wide-2.6)))*smoothstep(60.,130.,height)*smoothstep(300.,200.,height)*(1.-swept)*deep*len;
        wash=lerp(wash,wash*float3(.46,.60,.70),deep*(1.-.55*t));   // 房间的光比原画亮，头发会被提成淡紫：整体压深、去紫，发梢少压，深蓝到浅蓝的渐变才回得来
        float traced=lockLine(i,strand,height);
        float3 fine=lerp(float3(.179,.193,.343),float3(.173,.215,.371),smoothstep(320.,623.,height));
        fine=lerp(fine,float3(.116,.123,.234)+.034*illum,saturate((traced-.90)*2.38));
        col=lerp(wash,fine,saturate(traced));
    }
    if(_Layer>.5 && _Layer<1.5 && layer>6.5){
        float3 wing=toArtist(SAMPLE_TEXTURE2D(_ShellLace,sampler_TemplePigment,float2(i.uv.z,1.-i.uv.w)).rgb);
        float sideShade=smoothstep(-.68,.89,dot(baseNormal,L));
        col=wing*(1.+_LightMix*(.081*(sideShade-.51)-.103*occlusion));
    }
    // ---- 鲸尾鳍（原 LagoonFin.cginc）----
    if(abs(_Layer-3.)<.1 && abs(layer-6.)<.1){
        float4 flukeSwatch=SAMPLE_TEXTURE2D(_FlukePigment,sampler_FlukePigment,i.uv.zw);
        float3 paintedLeaf=toArtist(flukeSwatch.rgb);
        float leafShade=lerp(.98,1.048,smoothstep(-.42,.84,ndl))-.114*occlusion;
        float3 softened=toArtist(SAMPLE_TEXTURE2D_LOD(_FlukePigment,sampler_FlukePigment,i.uv.zw,5.35).rgb);
        paintedLeaf=lerp(softened,paintedLeaf,clamp(_StrandLine,.1,1.35));
        paintedLeaf*=lerp(1.,leafShade,_LightMix);
        col=lerp(col,paintedLeaf,saturate(i.ink.w));
    }
    float skinPart=(_Layer>1.5 && _Layer<2.5)?1.:0.;
    float hairPart=(_Layer>.5 && _Layer<1.5)?1.:0.;
    float rim=.066+.066*hairPart-.035*skinPart; fishCloth=i.cloth; rim*=lerp(1,CLOTH_EDGE,fishCloth);
    float3 graded=grade(col);
    float3 sunny=inRoom(graded,baseNormal,V,env*fishPane,skinPart,rim); sunny/=max(1,fishCloth*max(sunny.r,max(sunny.g,sunny.b)));   // 裙子整片平摊着晒太阳会超过 1：按比例压回来，不按通道截，白褶边的褶子和针脚线才留得住
    float3 lit=SRGBToLinear(saturate(sunny));
    FishLamp lamp=lampLight(i.world,baseNormal,V,i.pos,lift);
    // 暖光照在靛蓝上按乘法会变灰：蓝色的头发、裙子、尾巴把灯色往紫里带，保住饱和度（亮度不变）
    float cool=saturate(1.5*(graded.b-graded.r)/max(graded.b,.08));
    lamp.body=lerp(lamp.body,dot(lamp.body,float3(.2126,.7152,.0722))*float3(1.08,.91,1.30),lerp(.62,.40,saturate(_FishGloss*2.)*_WorldMix)*cool);
    // 头发离灯最近的几绺（鬓发）会被照得发白：亮度封顶，按比例压，不变色相
    lamp.body*=lerp(1,min(1,_FishHairCap*1.2/max(max(lamp.body.r,max(lamp.body.g,lamp.body.b)),1e-4)),hairPart);
    lit+=SRGBToLinear(saturate(graded))*lamp.body+lamp.edge*rim*1.8*smoothstep(.16,.40,dot(graded,float3(.24,.61,.15)));   // 墨线上不加边光，受光侧的描边才不会化掉
    return finishLinear(lit)*_Tint.rgb;
}

half4 painted(v2p i,bool front:SV_IsFrontFace):SV_Target {
    float visibility=1;
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    Light mainLight=GetMainLight();
    if(IsMatchingLightLayer(mainLight,GetMeshRenderingLayer())){
        float4 sc=TransformWorldToShadowCoord(i.world,false);
        visibility=MainLightShadow(sc,i.world,half4(1,1,1,1),_MainLightOcclusionProbes,true,false);
    }
#endif
    // 窗格和叶影收成赛璐璐的块；脸上叶影放轻（免得花），窗格照旧
    float strong=smoothstep(0,.35,max(_FishSun.r,max(_FishSun.g,_FishSun.b)));   // 太阳很弱时遮挡和窗格也跟着淡掉：它们还管着补光和亮丝，不淡的话太阳一开一关她会跳一下
    fishStrong=strong;
    if(_FishHerLeaf*_WorldMix>.01&&strong>0){float2 s=sunPane(roomPos(i.world));fishPane=lerp(1,smoothstep(.16,.58,(_Layer>1.5&&_Layer<2.5)?lerp(s.x,s.y,.45):s.y),_FishHerLeaf*_WorldMix);}
    visibility=lerp(1,visibility,strong);
    return half4(fillColor(i,front?1:-1,visibility),0);   // alpha 0：她不进柔光（FishComposite 的 GlowCut 乘 alpha）
}
#endif
