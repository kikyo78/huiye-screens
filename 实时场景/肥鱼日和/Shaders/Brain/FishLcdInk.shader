// 往液晶屏那张 RT 上写字、画图标：只用贴图的覆盖率（字体图集和图标都放在 A 通道）。
Shader "DaFeiYu/LcdInk"
{
    Properties { _MainTex ("字", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } ZTest Always ZWrite Off Cull Off Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; }; struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            V vert(A a) { V o; o.h = TransformObjectToHClip(a.p.xyz); o.uv = a.uv; o.c = a.c; return o; }
            float4 frag(V i) : SV_Target { float k = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.c.a; return k.xxxx; }
            ENDHLSL
        }
    }
}
