// 副屏的中控台：Blender 里一盏灯一层烘好的图（DaikokuDashBox），这里按时刻配上颜色加起来，再画表盘、指针和音响屏。参考实现是 10_副屏/烘/合.py。480×1920，第 0 行在下；1 个像素 = .40625 毫米
Shader "DaikokuPA/Dash"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #pragma target 4.5
        #include "Assets/DaikokuPA/Shaders/Daikoku.hlsl"
        static const float2 SIZE = float2(480, 1920); static const float MM = .40625;
        TEXTURE2D(_DaikokuDashOne); TEXTURE2D(_DaikokuDashHalo); TEXTURE2D(_DaikokuDashWide);
        /// 线性 → 屏幕：亮部收肩，留一点别的颜色，纯橙纯红才不会死板
        float3 Show(float3 c) { float m = Max3(c.r, c.g, c.b); c = c * .96 + m * .04; return pow(saturate(c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14)), 1 / 2.2); }
        ENDHLSL

        Pass   // 0 合成，线性
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            TEXTURE2D_ARRAY(_DaikokuDashLayers); TEXTURE2D_ARRAY(_DaikokuDashLever); TEXTURE2D_ARRAY(_DaikokuDashDial); TEXTURE2D(_DaikokuDashInk); TEXTURE2D(_DaikokuDashFont); TEXTURE2D(_DaikokuDashDots);
            float4 _DaikokuDashLamp[13];      // 每一层乘多少：天、光0–光8、表、屏、键
            float4 _DaikokuDashAt;            // 整个画面晃多少像素 xy；挡把在第几个位置（0 = 空挡，就是主图）；仪表灯多亮
            float4 _DaikokuDashNeedle;        // 三根针的角度（弧度，0 朝上，顺时针），音响屏多亮
            float4 _DaikokuDashDigits[3];     // 三个表的大字：台_字.png 里第几个，−1 = 没有；w 是几个字
            float4 _DaikokuDashBars[4];       // 频谱 16 根，每根几格 0–12
            static const float DIAL[3] = { 699, 585, 469 };
            /// 沿 u 方向的一根针：q 是离轴心的毫米数
            float Needle(float2 q, float2 u, float wide, float soft) { float l = dot(q, u), e = abs(q.x * u.y - q.y * u.x), w = wide * (1.25 - .55 * saturate(l / 40)); return saturate((w - e) / soft + .5) * saturate((l + 5) / soft + .5) * saturate((39.5 - l) / soft + .5); }
            float4 frag(Full i) : SV_Target
            {
                float2 p = i.h.xy - _DaikokuDashAt.xy, uv = p / SIZE; float3 c = 0, on = 0; int lever = (int)_DaikokuDashAt.z; bool low = lever > 0 && p.y < 560; float light = _DaikokuDashAt.w;
                float2 q = float2(p.x - 240, 0) * MM; int k = p.y * MM > 642 ? 0 : p.y * MM > 527 ? 1 : 2; q.y = p.y * MM - DIAL[k]; float r = length(q); bool dial = r < 48;
                [loop] for (int n = 0; n < 13; n++)
                {
                    float3 w = _DaikokuDashLamp[n].rgb; [branch] if (Max3(w.r, w.g, w.b) <= 0 || low && n == 10) continue;      // 表的背光照不到挡把那一块
                    c += w * (low ? SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuDashLever, sampler_linear_clamp, float2(uv.x, p.y / 560), (lever - 1) * 12 + (n < 10 ? n : n - 1), 0).rgb : SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuDashLayers, sampler_linear_clamp, uv, n, 0).rgb);
                    if (dial && n < 10) on += w * SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuDashDial, sampler_linear_clamp, uv, n, 0).rgb;
                }
                [branch] if (dial)
                {
                    float2 ink = SAMPLE_TEXTURE2D_LOD(_DaikokuDashInk, sampler_linear_clamp, uv, 0).rg; float4 say = _DaikokuDashDigits[k];
                    float2 d = q / MM + float2(say.w * 13, 47.5 * .66 / MM + 20); int at = (int)floor(d.x / 26);
                    if (at >= 0 && at < (int)say.w && d.y > 0 && d.y < 40) ink.r = max(ink.r, SAMPLE_TEXTURE2D_LOD(_DaikokuDashFont, sampler_linear_clamp, float2(say[at] * 28 + 1 + clamp(d.x - at * 26, .5, 25.5), d.y) / float2(336, 40), 0).r);
                    c += ink.r * (on * .82 + float3(1, .80, .52) * .62 * light) + ink.g * (on * float3(.75, .03, .02) + float3(1, .05, .03) * .75 * light);
                    float s, t; sincos(_DaikokuDashNeedle[k], s, t); float2 u = float2(s, t); float inside = saturate((47.5 - r) / MM + .5), l = dot(q, u), e = abs(q.x * u.y - q.y * u.x), body = Needle(q, u, .95, .42);
                    c *= 1 - .55 * inside * Needle(q - float2(1.1, -1.6), u, 1.3, 2.2);
                    c += float3(1, .17, .025) * (.05 * light * inside * exp(-e / 3.2) * saturate((l + 6) / 12) * saturate((44 - l) / 8));
                    c = lerp(c, on * float3(.9, .16, .05) + float3(1, .17, .025) * .95 * light, body);
                    c = lerp(c, on * (.05 * clamp(1.15 - r / 9 - q.x * .05 + q.y * .09, .2, 2)) + .0015, saturate((6.6 - r) / .42 + .5));
                }
                int2 g = (int2)floor(p) - int2(117, 844); [branch] if (all(g >= 0) && g.x < 320 && g.y < 84)      // 音响屏：160×42 点，一点 2 像素，点和点之间留条暗缝
                {
                    g.y = 83 - g.y; int2 o = g / 2; float dot_ = _DaikokuDashDots.Load(int3(o, 0)).r; int x = o.x - 78, y = 24 - o.y;
                    if (x >= 0 && x < 80 && x % 5 < 4 && y >= 0 && y % 2 == 0 && y / 2 < (int)_DaikokuDashBars[x / 20][x / 5 % 4]) dot_ = 1;
                    c += float3(1, .42, .075) * (_DaikokuDashNeedle.w * (dot_ * 1.05 * ((g.x & 1) ? .62 : 1) * ((g.y & 1) ? (g.x & 1) ? .484 : .62 : 1) + .004));
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass   // 1 亮的地方，缩到 120×480
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 frag(Full i) : SV_Target { float3 o = 0; [unroll] for (int k = 0; k < 4; k++) { float3 c = SAMPLE_TEXTURE2D_LOD(_DaikokuDashOne, sampler_linear_clamp, (i.h.xy * 4 + float2(k & 1, k >> 1) * 2 - 1) / SIZE, 0).rgb; o += min(c, 6) * smoothstep(.35, .6, Max3(c.r, c.g, c.b)) / 4; } return float4(o, 1); }
            ENDHLSL
        }
        Pass   // 2 大晕，横一遍竖一遍：方向在 _DaikokuDashStep
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 _DaikokuDashStep;
            float4 frag(Full i) : SV_Target { float3 o = 0; float n = 0; [loop] for (int k = -10; k <= 10; k++) { float w = exp(-k * k / 32.); o += w * SAMPLE_TEXTURE2D_LOD(_DaikokuDashHalo, sampler_linear_clamp, (i.h.xy + _DaikokuDashStep.xy * k) / float2(120, 480), 0).rgb; n += w; } return float4(o / n, 1); }
            ENDHLSL
        }
        Pass   // 3 上屏：光晕、色调，再带一点像素画的味道：2 像素一格、26 级加抖动，和原图各占一半
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 _DaikokuDashTo;      // 屏幕宽高；防烧屏挪几个像素
            float4 frag(Full i) : SV_Target
            {
                int2 p = clamp((int2)floor(i.h.xy * SIZE / _DaikokuDashTo.xy - _DaikokuDashTo.zw), 0, int2(479, 1919)), g = p / 2; float2 uv = (g * 2 + 1) / SIZE; float3 near = 0, cell = 0, own = 0;
                [unroll] for (int k = 0; k < 9; k++) near += SAMPLE_TEXTURE2D_LOD(_DaikokuDashHalo, sampler_linear_clamp, uv + (float2(k % 3, k / 3) - 1) * 6 / SIZE, 0).rgb * (k == 4 ? .2 : (k & 1) ? .12 : .08);
                near = near * .10 + SAMPLE_TEXTURE2D_LOD(_DaikokuDashWide, sampler_linear_clamp, uv, 0).rgb * .05;
                [unroll] for (int n = 0; n < 4; n++) { int2 o = int2(n & 1, n >> 1); float3 c = Show(_DaikokuDashOne.Load(int3(g * 2 + o, 0)).rgb + near); cell += c / 4; if (all(p == g * 2 + o)) own = c; }
                return float4(saturate(lerp(own, round(cell * 26 + Bayer((uint2)g & 7)) / 26, .5)), 1);
            }
            ENDHLSL
        }
    }
}
