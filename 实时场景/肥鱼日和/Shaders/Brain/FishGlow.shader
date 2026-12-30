// 开始键按下时亮一下：盖在按键自己的网格上，预乘混合。颜色照厨房组预览（ButtonGlow：原色 ×(1 − 0.83t) + 琥珀色 × t）。不亮时渲染器关着，不占绘制。
Shader "DaFeiYu/Glow"
{
    Properties { _Glow ("琥珀色（线性）", Color) = (1,1,1,1) _Amount ("亮度", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" } Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Offset -1, -1
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Amount; struct A { float4 p : POSITION; float3 n : NORMAL; }; struct V { float4 h : SV_POSITION; float3 o : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A a) { V o; o.h = TransformObjectToHClip(a.p.xyz); o.o = a.p.xyz; o.n = a.n; return o; }
            float4 frag(V i) : SV_Target { float face = smoothstep(.5, .9, i.n.z), r = length(i.o.xy) / .124, k = _Amount * lerp(.35, 1 - .35 * r * r, face); return float4(float3(1.5, .48, .075) * k, .83 * k); }   // 按键半径 0.124 BU：中间亮、边上弱一点
            ENDHLSL
        }
    }
}
