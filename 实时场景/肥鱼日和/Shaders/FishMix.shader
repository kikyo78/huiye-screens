// 把一个房间的各层光照贴图（或反射图）按权重加成一张。只在权重变了的时候画一次（FishLight.Mix）。权重是 RGB：每层烘的是白光，颜色在这里乘。
Shader "DaFeiYu/Mix"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } ZTest Always ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_L0); TEXTURE2D(_L1); TEXTURE2D(_L2); TEXTURE2D(_L3); TEXTURE2D(_L4); TEXTURE2D(_L5); TEXTURE2D(_L6); TEXTURE2D(_L7); float4 _W[8];
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 v : POSITION, float2 uv : TEXCOORD0) { V o; o.h = TransformObjectToHClip(v.xyz); o.uv = uv; return o; }
            // _W[k].a > 0：这一层（补光）把被挡住的地方再压深一点。贴着桌面的缝和杯脚在 64 采样的烘焙里只比四周暗一两成，东西看着会飘；只在合成时算一次，不花每帧的时间
            float3 one(float3 c, float4 w) { return c * w.rgb * (w.a > 0 ? pow(saturate(dot(c, float3(.3, .5, .2)) / .80), w.a) : 1); }
            #define L(k) one(SAMPLE_TEXTURE2D_LOD(_L##k, sampler_LinearClamp, i.uv, 0).rgb, _W[k])
            float4 frag(V i) : SV_Target { return float4(L(0) + L(1) + L(2) + L(3) + L(4) + L(5) + L(6) + L(7), 1); }
            ENDHLSL
        }
        Pass   // 1 厨房的静物沿太阳方向压平在瓷砖墙上（FishLight.Cast）：太阳走一小步才画一次
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _CastVP;
            float4 vert(float4 v : POSITION) : SV_POSITION { return mul(_CastVP, float4(TransformObjectToWorld(v.xyz), 1)); }
            float4 frag() : SV_Target { return 1; }
            ENDHLSL
        }
    }
}
