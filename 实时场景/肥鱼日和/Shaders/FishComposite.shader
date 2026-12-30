// 大肥鱼的合成：柔光（眼睛空间，1/2 起逐级降到 1/32 再升回来）→ 曝光 → 色调（FishTone，和她的反补偿同一份系数）→ 解析弯屏映射（书桌）→ 屏幕空间暗角 → 抖动 → 输出最终字节。
// 弯屏映射照 Library3D/Unwrap.shader 的解析公式，但不用针孔参数：传「屏幕模型 → 世界」和眼睛的 projection × worldToCamera，跟得上 View() 的取景缩放平移（D5）。
Shader "DaFeiYu/Composite"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
    #include "FishTone.hlsl"
    TEXTURE2D(_MainTex); TEXTURE2D(_Glow); float4 _MainTex_TexelSize;   // sampler_LinearClamp 由 Core.hlsl（GlobalSamplers）提供
    float4x4 _ScreenToWorld, _EyeVP;
    float4 _Panel;     // 屏宽 mm、屏高 mm、输出宽 px、输出高 px
    float4 _Look;      // 曝光 EV、柔光倍数、暗角、抖动开关
    float4 _GlowCut;   // 阈值、软膝、每级往大一级混多少
    float4 _Shift;     // 防烧屏：整屏平移（uv，右、上为正）；只挪画面，暗角、抖动不跟着动
    struct A { float4 v : POSITION; float2 uv : TEXCOORD0; };
    struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
    V vert(A a) { V o; o.h = TransformObjectToHClip(a.v.xyz); o.uv = a.uv; return o; }
    // 屏幕像素 → 弯屏模型空间（毫米）：中间宽 MW/6 的一段 ±45° 圆弧，两边接平板（to_ascii.py 第 5–12 行）
    float3 ScreenPoint(float2 uv)
    {
        float X = (uv.x - .5) * _Panel.x, r = _Panel.x / 6 / (PI / 2), t = clamp(X / r, -PI / 4, PI / 4), e = X - t * r;
        return float3(r * sin(t) + e * sqrt(.5), (uv.y - .5) * _Panel.y, r * cos(t) - r - abs(e) * sqrt(.5));
    }
    float2 EyeUV(float2 uv, out float ok)
    {
        float3 w = mul(_ScreenToWorld, float4(ScreenPoint(uv), 1)).xyz; float4 c = mul(_EyeVP, float4(w, 1));
        float2 e = c.xy / c.w * .5 + .5; ok = (c.w > 0 && all(e >= 0) && all(e <= 1)) ? 1 : 0; return e;
    }
    float4 _Warm;      // 冷暖：红、绿、蓝各自再加几档曝光，0 = 不动
    float3 Tone(float3 c) { return fishTone(c * exp2(_Look.x + _Warm.rgb)); }
    // 改自 Hash without Sine，Copyright (c) 2014 David Hoskins，MIT License，https://www.shadertoy.com/view/4djSRW
    float Hash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
    float4 Finish(float3 c, float2 uv)
    {
        float2 d = (uv - .5) * float2(_Panel.z / _Panel.w, 1); c *= 1 - _Look.z * saturate(dot(d, d) * 1.2);   // 屏幕空间暗角（D6：在映射之后，按真屏幕像素）
        c = LinearToSRGB(saturate(c));
        float2 px = uv * _Panel.zw; c += _Look.w * (Hash(px) + Hash(px + 17.3) - 1) / 255;   // 三角分布抖动 ±1/255
        return float4(c, 1);
    }
    ENDHLSL
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always ZWrite Off Cull Off
        Pass   // 0 书桌：解析弯屏映射
        {
            Name "Desk"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float ok; float2 e = EyeUV(i.uv - _Shift.xy, ok);
                float3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, e, 0).rgb + _Look.y * SAMPLE_TEXTURE2D_LOD(_Glow, sampler_LinearClamp, e, 0).rgb;
                return Finish(ok * Tone(c), i.uv);
            }
            ENDHLSL
        }
        Pass   // 1 厨房 / 眼睛原图：1:1
        {
            Name "Flat"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, i.uv, 0).rgb + _Look.y * SAMPLE_TEXTURE2D_LOD(_Glow, sampler_LinearClamp, i.uv, 0).rgb;
                return Finish(Tone(c), i.uv);
            }
            ENDHLSL
        }
        Pass   // 2 柔光取亮部：降到 1/2，软阈值。alpha = 她不进柔光的遮罩（她的着色器写 0：白发箍反补偿以后有 3.0，按亮度挡不住）
        {
            Name "GlowCut"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 Tap(float2 uv)
            {
                float4 s = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, uv, 0); float3 c = max(s.rgb, 0) * saturate(s.a); float l = max(c.r, max(c.g, c.b)), k = _GlowCut.y * _GlowCut.x + 1e-4;
                float q = clamp(l - _GlowCut.x + k, 0, 2 * k); q = q * q / (4 * k); return c * max(q, l - _GlowCut.x) / max(l, 1e-4);
            }
            float4 frag(V i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy; float3 c = 0; float w = 0;   // 每个采样先除以 (1 + 亮度) 再平均：只有一两个像素宽的高光不会一亮一灭
                for (int y = -1; y <= 1; y += 2) for (int x = -1; x <= 1; x += 2) { float3 s = Tap(i.uv + t * float2(x, y)); float q = 1 / (1 + max(s.r, max(s.g, s.b))); c += s * q; w += q; }
                return float4(c / w * .5, 1);
            }
            ENDHLSL
        }
        Pass   // 3 降一级：13 个双线性采样（五个 4×4 的盒子叠加），移动时不闪
        {
            Name "GlowDown"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 S(float2 uv, float x, float y) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, uv + _MainTex_TexelSize.xy * float2(x, y), 0).rgb; }
            float4 frag(V i) : SV_Target
            {
                float2 u = i.uv; float3 c = S(u, 0, 0) * .125;
                c += (S(u, -2, 2) + S(u, 2, 2) + S(u, -2, -2) + S(u, 2, -2)) * .03125;
                c += (S(u, 0, 2) + S(u, 0, -2) + S(u, -2, 0) + S(u, 2, 0)) * .0625;
                c += (S(u, -1, 1) + S(u, 1, 1) + S(u, -1, -1) + S(u, 1, -1)) * .125;
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass   // 4 测试：只输出映射出的眼睛 UV（r, g）和是否落在画面里（b）
        {
            Name "UV"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float ok; float2 e = EyeUV(i.uv, ok); return float4(e, ok, 1); }
            ENDHLSL
        }
        Pass   // 5 测试：只做弯屏映射，最近点取样，原值输出（测试台按物件涂色数像素用）
        {
            Name "Raw"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float ok; float2 e = EyeUV(i.uv, ok); return ok * SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, e, 0); }
            ENDHLSL
        }
        Pass   // 6 升一级：3×3 帐篷采样，按 _GlowCut.z 混进大一级（总能量不变）
        {
            Name "GlowUp"
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float3 S(float2 uv, float x, float y) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, uv + _MainTex_TexelSize.xy * float2(x, y), 0).rgb; }
            float4 frag(V i) : SV_Target
            {
                float2 u = i.uv; float3 c = S(u, 0, 0) * 4 + (S(u, 1, 0) + S(u, -1, 0) + S(u, 0, 1) + S(u, 0, -1)) * 2 + S(u, 1, 1) + S(u, -1, 1) + S(u, 1, -1) + S(u, -1, -1);
                return float4(c / 16, _GlowCut.z);
            }
            ENDHLSL
        }
        Pass   // 7 屏上看不见的边：把弯屏往上、往下接长，接出来的那两片只写深度，贴着镜头（FishHide）。上、下各 32 段
        {
            Name "Hide" ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex edge
            #pragma fragment none
            float4 edge(uint id : SV_VertexID) : SV_POSITION
            {
                uint s = id / 6, k = id % 6; float x = (s % 32 + (k == 1 || k == 2 || k == 4)) / 32. - .5, y = (k == 2 || k == 4 || k == 5 ? 3 : 1.25) * (s < 32 ? .5 : -.5);   // 从屏边再往外 12.5% 屏高开始，一直到画面外面
                float4 h = TransformWorldToHClip(mul(_ScreenToWorld, float4(ScreenPoint(float2(x * 1.02, y) + .5), 1)).xyz); h.z = UNITY_NEAR_CLIP_VALUE * .9999 * h.w; return h;
            }
            void none() { }
            ENDHLSL
        }
    }
}
