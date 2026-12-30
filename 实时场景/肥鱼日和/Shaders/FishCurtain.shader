// 纱帘：两面吃光，白天被窗外照得发亮（参考片里最亮的一块柔光），随风往屋里飘（网格局部的 −Y，只往一个方向，不会穿进窗框）。
// 摆动靠顶点色 SwayMask：R 从上到下的进度（顶边固定），G 褶子里的相位。
Shader "DaFeiYu/Curtain"
{
    Properties
    {
        [MainTexture] _BaseMap ("布纹", 2D) = "white" {} [MainColor] _BaseColor ("颜色", Color) = (1, 1, 1, 1)
        _Alpha ("最薄处挡多少", Range(0, 1)) = .42 _Fold ("斜着看挡多少", Range(0, 1)) = .9 _Through ("透过来的窗光", Range(0, 4)) = .62 _Crease ("褶缝里剩几成光（布叠得厚）", Range(0, 1)) = .5 _Cool ("夜里往月蓝里收多少", Range(0, 1)) = .9
        _Sway ("平时摆幅（BU）", Range(0, .2)) = .02 _Blow ("大风摆幅（BU）", Range(0, .6)) = .12 _Soft ("棂子和叶子的影子在布上糊开多少（BU）", Range(0, .2)) = .05 _Out ("往哪边飘（房间局部）", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" } Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FishRoom.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST, _BaseColor, _Out; float _Alpha, _Fold, _Through, _Sway, _Blow, _Soft, _Crease, _Cool; CBUFFER_END
            float4 _FishWind;   // x 相位（一直往前走）、y 风 0…1、z 阵风
            struct A { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; float4 w : TEXCOORD1; float3 n : TEXCOORD2; };   // w.w：1 = 褶子凸出来的脊，0 = 褶缝（跟着网格走，风吹时一起动）
            V vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a); V o; float3 w = TransformObjectToWorld(a.v.xyz); float k = a.c.r * a.c.r, f = _FishWind.x;
                float s = (.5 + .5 * sin(f * 1.1 + a.c.g * 2.3 - a.c.r * 1.7)) * (.65 + .35 * sin(f * .37 + 1.3));   // 0…1，只往屋里
                w += mul((float3)_Out.xyz, (float3x3)_FishToRoom) * (k * s * (_Sway + _Blow * saturate(_FishWind.y + _FishWind.z))); o.w = float4(w, .5 - .5 * cos(6.2831853 * a.c.g)); o.h = TransformWorldToHClip(w); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); o.n = TransformObjectToWorldNormal(a.n); return o;
            }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.n) * (front ? 1 : -1), V = GetWorldSpaceNormalizeViewDir(i.w.xyz), p = roomPos(i.w.xyz), n = roomDir(N); float3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                float3 d = roomSH(0, n) * .7 + roomSH(0, -n) * .3; Light s = GetMainLight(); if (!IsMatchingLightLayer(s, GetMeshRenderingLayer())) s.color = 0; float3 sky = _FishGlow[6].rgb;
                d += s.color * (.27 * sunPane(float3(p.x, p.y, .02), _Soft).y) + sky * _Through * (1 - .74 * _FishBack.z) * (.46 + .22 * saturate(dot(n, float3(.5, .2, .8))));   // 窗光和太阳从背面透过来
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.w.xyz; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.h); uint layers = GetMeshRenderingLayer(), pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount) Light l = GetAdditionalLight(lightIndex, i.w.xyz); if (IsMatchingLightLayer(l, layers)) d += l.color * l.distanceAttenuation * (.6 * saturate(dot(N, l.direction)) + .25); LIGHT_LOOP_END
                #endif
                d *= lerp(_Crease, 1, saturate(i.w.w)); d = lerp(d, lum(d) * float3(.24, .74, 2.4), _Cool * _FishBack.z);   // 夜里坐垫点位的 SH 全是台灯的暖光，换成月光的蓝，亮度收到七成五，补上布变厚的那一点（以前换成的是灰，把窗外的蓝也一起洗掉了）
                float edge = 1 - abs(dot(N, V)); return float4(base * d, saturate(lerp(_Alpha + .2 * _FishBack.z, _Fold, edge * edge)));
            }
            ENDHLSL
        }
    }
}
