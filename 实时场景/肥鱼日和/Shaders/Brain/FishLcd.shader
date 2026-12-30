// 电饭煲液晶屏：浅蓝背光，深蓝细字（字的覆盖率来自 FishLcd 画的 RT）。自己发一点光，也吃一点房间的环境光；夜里背光压暗，不刺眼。
Shader "DaFeiYu/Lcd"
{
    Properties { _MainTex ("字", 2D) = "black" {} _Back ("背光", Color) = (.50,.66,.86,1) _Ink ("字色", Color) = (.02,.05,.17,1) _Glow ("背光强度", Float) = 1.3 _BackNight ("夜里的背光（线性，≈ 厨房组发光图的底色，蓝收一点、绿加一点，字才有 4.5:1；FishLight 的 lcdNight 就是配着它调的）", Vector) = (.185, .445, .640, 0) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Lcd" Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); float4 _Back, _Ink, _BackNight; float _Glow; float4 _FishGlow[8];   // FishLight 每次 Render 前给，第 5 组是液晶屏现在多亮（钟点表的 lcd），w 是夜色走到哪（夕阳 + 夜）；全 0 = 没有 FishLight
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; }; struct V { float4 h : SV_POSITION; float3 o : TEXCOORD0; };
            V vert(A a) { V o; o.h = TransformObjectToHClip(a.p.xyz); o.o = a.p.xyz; return o; }
            float4 frag(V i) : SV_Target
            {
                float2 uv = float2(-i.o.x / .672 + .5, i.o.y / .362 + .5);   // 按网格尺寸铺满（LCD 节点：宽 0.672、高 0.362 BU，画面右 = −x）
                float k = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, uv, -.8).a; k = saturate(k * 1.45 - .05);   // 屏上字小，笔画只有一两个像素：取清楚一级的 mip，再把边缘收紧
                float2 d = uv - .5; float3 back = lerp(_Back.rgb * _Glow, _BackNight.rgb, _FishGlow[5].w) * (1 - .22 * dot(d, d) * 2);   // 白天的背光调得亮，是为了太阳下看得清；夜里照用会过曝，柔光漫到字上，小字对比掉到 3.8:1
                float3 dim = _FishGlow[5].x > 0 ? _FishGlow[5].rgb : 1; return float4(lerp(back * dim, _Ink.rgb * min(dim.r, min(dim.g, dim.b)) * (1 - .75 * _FishGlow[5].w), k), 1);   // 背光三个通道都要：夜里偏蓝就在 rgb 里，只取 x 颜色会丢。字只跟着变暗，不跟着变蓝，夜里再压深一档，抵掉柔光漫上来的那点蓝（_FishGlow[5].w：背光的夜色走到哪，夕阳也算，12-25 起；以前是 _FishBack.z）
            }
            ENDHLSL
        }
        Pass { Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); } float frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
