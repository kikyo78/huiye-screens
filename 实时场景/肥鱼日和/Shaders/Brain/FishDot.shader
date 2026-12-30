// 小光点（等 DeepSeek 时头顶三个）和睡觉时的小气泡。朝向相机的圆片：_Kind 0 = 发光点（亮芯 + 软晕），1 = 气泡（很淡的边 + 一点高光）。
Shader "DaFeiYu/Dot"
{
    Properties { _Kind ("种类", Float) = 0 _Color ("颜色", Color) = (1,.93,.80,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+30" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Kind; float4 _Color, _FishSky; float4 _Dot[6];   // xyz 世界位置，w 大小；亮度在 _Lit
            float _Lit[6]; struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float2 id : TEXCOORD1; }; struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; float k : TEXCOORD1; };
            V vert(A a) { V o; int n = (int)(a.id.x + .5); float3 w = _Dot[n].xyz + (UNITY_MATRIX_V[0].xyz * a.p.x + UNITY_MATRIX_V[1].xyz * a.p.y) * _Dot[n].w * (_Kind > .5 ? 1 : 3.2); o.h = _Lit[n] > 0 ? TransformWorldToHClip(w) : float4(0, 0, -1, 1); o.uv = a.uv * 2 - 1; o.k = _Lit[n]; return o; }
            float4 frag(V i) : SV_Target
            {
                float r = length(i.uv); if (r > 1) discard;
                if (_Kind > .5) { float rim = smoothstep(.62, .93, r) * (1 - smoothstep(.93, 1, r)), spot = exp(-dot(i.uv - float2(-.38, .42), i.uv - float2(-.38, .42)) * 42); float3 sky = _FishSky.rgb * _FishSky.rgb + .16; float a = (rim * .30 + spot * .5 + .035) * i.k; return float4(sky * _Color.rgb * a * 1.5, a * .6); }
                float q = r * 3.2, core = 1 - smoothstep(.82, 1.06, q), halo = exp(-q * q * .75) * (1 - smoothstep(.7, 1, r)) * .30; return float4(_Color.rgb * (core * 1.9 + halo) * i.k, core * i.k);
            }
            ENDHLSL
        }
    }
}
