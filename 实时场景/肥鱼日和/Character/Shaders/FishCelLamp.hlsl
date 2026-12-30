// 台灯、壁灯这类附加灯（URP Forward+ 聚光 / 点光）照到她：COLOR 和眼睛共用。
// 照度在线性空间算：灯色 × 强度 × 距离衰减 × 聚光锥 × 阴影，和房间里 URP/Lit、FishEnv 的物体同一把尺子（她不会比旁边的东西暗）；
// 只把 N·L 换成包得更宽的柔和响应，明暗交界不生硬。赛璐璐的明暗块另由 _LightDir（主光方向）在调色空间画出来，两者叠在一起。
#ifndef FISH_CEL_LAMP
#define FISH_CEL_LAMP
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct FishLamp {
    float3 body;   // 乘底色
    float3 edge;   // 掠射边，加色
    float3 flat;   // 不分朝向（眼睛高光用）
};
// lift：阴影最深处还留多少（脸 .45，和太阳项同一个做法；头顶圆壳跟着头发的统一法线走，也只吃一部分，免得发片互相投影出花斑）
FishLamp lampLight(float3 world,float3 n,float3 V,float4 posCS,float lift){
    FishLamp o=(FishLamp)0;
    float gain=_FishLampMix*_WorldMix;
    if(gain<.001)return o;
    o.body=fishSH(_FishFill,n);
    o.flat=max(0,float3(_FishFill[0].w,_FishFill[1].w,_FishFill[2].w))*.3;
#if defined(_ADDITIONAL_LIGHTS)
    uint layers=GetMeshRenderingLayer();
    InputData inputData=(InputData)0;                       // LIGHT_LOOP_BEGIN 要这个名字
    inputData.positionWS=world;
    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(posCS);
    uint pixelLightCount=GetAdditionalLightsCount();
    float away=1-saturate(dot(n,V)),rim=pow(away,2.34)+2.2*pow(away,6);   // 后一项：最外一圈的窄边，夜里台灯这一侧勾出暖线
    // Forward+ 下附加平行光不进 LIGHT_LOOP（下标在它们之后），这里也不另写循环：别的世界的月光照不到她。
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light=GetAdditionalLight(lightIndex,world,half4(1,1,1,1),true);
        if(IsMatchingLightLayer(light,layers)){
            float3 e=light.color*light.distanceAttenuation;
            e=lerp(e,dot(e,float3(.2126,.7152,.0722)).xxx,.2);   // 眼睛对暖光的适应：肤色不至于发橙
            float shadow=lerp(lift,1,light.shadowAttenuation);
            float nl=dot(n,light.direction);
            o.body+=e*(shadow*smoothstep(-.42,.86,nl));   // 桌面、墙弹回来的光不在这里加常数，走上面那组 SH
            o.edge+=e*shadow*rim*smoothstep(-.27,.41,nl);
            o.flat+=e*(.3+.7*shadow);
        }
    LIGHT_LOOP_END
#endif
    o.body*=gain;o.edge*=gain;o.flat*=gain;
    return o;
}
#endif
