// 不受光的自发光面：窗外虚化背景（_FISH_VIEW：日、夕阳、夜、阴四张按权重混，慢慢晃）、灯带、液晶屏。颜色是 HDR 线性值 × 贴图 × 这组灯现在的强度（_FishGlow）。
// 不用 Lit 的 _EMISSION：URP 17.7 按材质的 globalIlluminationFlags 带不带 RealtimeDirectEmission 位来开关这个关键字，脚本建的材质漏了这一位就是黑的（REPORT_M1b、tests.txt 的 T6）。不投影、不接影。
Shader "DaFeiYu/Backdrop"
{
    Properties
    {
        [MainTexture] _BaseMap ("图（窗外：日）", 2D) = "white" {} [HDR][MainColor] _BaseColor ("颜色", Color) = (1, 1, 1, 1) _Group ("跟哪组灯（_FishGlow 的下标，0 = 一直亮）", Float) = 0
        [Toggle(_FISH_VIEW)] _View ("窗外四张", Float) = 0 [NoScaleOffset] _Map1 ("夕阳", 2D) = "black" {} [NoScaleOffset] _Map2 ("夜", 2D) = "black" {} [NoScaleOffset] _Map3 ("阴", 2D) = "black" {}
        _Wash ("往淡里洗（去荧光）", Range(0, 1)) = 0 _Off ("白天不亮时的底色（灯带）", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_Map1); TEXTURE2D(_Map2); TEXTURE2D(_Map3); float4 _FishGlow[8], _FishBack, _FishWind;
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST, _BaseColor; float _Group, _View, _Wash; float4 _Off; CBUFFER_END
        struct A { float4 v : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
        V vert(A a) { UNITY_SETUP_INSTANCE_ID(a); V o; o.h = TransformObjectToHClip(a.v.xyz); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); return o; }
        float4 frag(V i) : SV_Target
        {
            float4 g = _Group > .5 ? _FishGlow[(int)_Group] : float4(1, 1, 1, 0); float2 uv = i.uv; float3 c;
            #if defined(_FISH_VIEW)
            uv += .004 * float2(sin(_FishWind.x * .7 + uv.y * 9), sin(_FishWind.x * .53 + uv.x * 7)) * (.4 + _FishWind.y);   // 树影慢慢晃
            c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _FishBack.x + SAMPLE_TEXTURE2D(_Map1, sampler_BaseMap, uv).rgb * _FishBack.y + SAMPLE_TEXTURE2D(_Map2, sampler_BaseMap, uv).rgb * _FishBack.z + SAMPLE_TEXTURE2D(_Map3, sampler_BaseMap, uv).rgb * _FishBack.w;
            #else
            c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
            #endif
            c = lerp(c, dot(c, float3(.3, .5, .2)).xxx * float3(1, 1.04, .98) + .06 * _Wash, _Wash * (1 - _FishBack.z));
            #if defined(_FISH_VIEW)
            c = lerp(c, dot(c, float3(.35, .45, .2)).xxx * float3(.26, .80, 1.42), .85 * _FishBack.z);
            #endif
            return float4(c * _BaseColor.rgb * g.rgb + _Off.rgb * ((1 - _FishBack.z) * saturate(1 - g.r)), 1);
        }
        float4 fragDepth(V i) : SV_Target { return 0; }
        ENDHLSL
        Pass { Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ _FISH_VIEW
            ENDHLSL }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma shader_feature_local _ _FISH_VIEW
            ENDHLSL }
    }
}
