// 热气：几张薄薄的「纱」往上飘，一边飘一边打褶。褶子叠起来的地方看着浓，摊开的地方几乎透明，所以是一缕缕带卷的细丝，不是一团雾。
// 网格是 (横 s, 竖 u) 的方格，形状全在顶点里算：中线左右摆、纱面沿横向对折。浓度 = 横向被压缩了多少。一个发射口一次绘制，CPU 每帧只改几个数。
Shader "DaFeiYu/Steam"
{
    Properties
    {
        _Amount ("量", Float) = 0 _Clock ("时刻", Float) = 0 _Size ("最宽、高、几缕从多宽的口子里出来、往上走的快慢", Vector) = (.3, .7, .02, .3) _Alpha ("最浓", Float) = .5
        _Lean ("吹偏（发射口局部，BU）", Vector) = (0,0,0,0) _Burst ("刚喷出来的一大团（1 → 0 散成缕）", Float) = 0 _Soft ("碰到东西多远开始淡（BU，0 = 没有深度图）", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" } Blend One OneMinusSrcAlpha ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _FISH_STEAM_HALF
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _Amount, _Clock, _Alpha, _Burst, _Soft; float4 _Size, _Lean, _FishSky, _FishSun, _FishGlow[8];
            struct A { float4 p : POSITION; float2 id : TEXCOORD1; };
            struct V { float4 h : SV_POSITION; centroid float4 k : TEXCOORD0; centroid float4 w : TEXCOORD1; float eye : TEXCOORD2; };   // k：浓淡、对折的相位、对折多深、边缘多软；w：横、花纹相位、第几张、上下错动那一项。centroid：细三角形不往外插
            float H(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); float n = i.x + i.y * 57; return lerp(lerp(H(n), H(n + 1), f.x), lerp(H(n + 57), H(n + 58), f.x), f.y); }
            #define FOLD 2.5
            // 这个像素后面的东西有多远（原始深度）。_FISH_STEAM_HALF：从自己那张半张的图里取（第 1 遍写的，一个通道一个像素），不要 URP 的整屏深度图
            #ifdef _FISH_STEAM_HALF
            TEXTURE2D_FLOAT(_FishSteamDeep);
            float behind(float2 p) { uint2 q = uint2(p); return LOAD_TEXTURE2D(_FishSteamDeep, q >> 1)[(q.x & 1) + (q.y & 1) * 2]; }
            #else
            float behind(float2 p) { return SampleSceneDepth(p * _ScreenSize.zw); }
            #endif
            // 第 i 张纱上 (横 s, 竖 u) 这一点在哪。w 对折的相位，fold 对折多深，q 花纹相位（跟着时间往上走），ys 横着走一格会升多少
            float3 veil(float s, float u, float i, float4 r, float t, out float w, out float fold, out float q, out float wide, out float ys)
            {
                float up = pow(max(u, 1e-5), .85), grow = smoothstep(.02, .5, u); q = up * 5.2 - t * 4.4 * (.9 + .2 * H(i + 3));
                wide = _Size.x * lerp(.13, .52, grow * (.30 + .70 * u)) * (1 + _Burst * 2); fold = .80 * smoothstep(.04, .40, u); w = s * FOLD + q * 1.35 + r.w;
                float mid = (.46 * sin(q + r.x * .25) + .22 * sin(q * 1.83 + r.y) + .10 * sin(q * 3.1 + r.z)) * grow * _Size.x * (.40 + .60 * u);   // 各张纱的大摆几乎同相，像同一股气分出来的几缕；越往上摆得越开
                float3 c = float3(mid + (s * .34 + fold * .42 * sin(w)) * wide + (r.x / 6.2832 - .5) * _Size.z, _Size.y * u, (r.z / 6.2832 - .5) * wide * .5);
                float p = s * 2.1 + q * 1.7 + r.y, k = _Size.y * .055 * grow; c.y += k * sin(p); ys = k * 2.1 * cos(p); c += _Lean.xyz * u * u; if (_Burst > 0) c.x += (r.y / 6.2832 - .5) * _Size.x * 1.2 * _Burst * smoothstep(0, .3, u); return c;
            }
            V vert(A a)
            {
                V o; float s = a.p.x, u = a.p.y, i = a.id.x, t = _Clock * _Size.w, w, fold, q, wide, ys, x0, x1, x2, x3, x4; float4 r = float4(H(i + 1), H(i + 7), H(i + 13), H(i + 29)) * 6.2832;
                float3 c = veil(s, u, i, r, t, w, fold, q, wide, ys), d = veil(s, u + .004, i, r, t, x0, x1, x2, x3, x4) - c; float up = pow(max(u, 1e-5), .85), grow = smoothstep(.02, .5, u), slope = d.x / max(d.y, .0008), st = min(sqrt(1 + slope * slope), 2.2), puff = lerp(.30 + 1.05 * N(float2(up * 3.1 - t * 2.6, i * 9.1 + 3)), 1, _Burst * .7);   // puff：一阵浓一阵淡，也往上走
                o.k = float4(puff * smoothstep(0, .12, u) * (1 - u) * (1.3 - .6 * u) * lerp(.55, 1, grow), w, fold, lerp(.48 + .25 * u + .30 * (1 - grow), 1.1, saturate(_Burst)) * st); o.w = float4(s, q, i, -slope * ys / wide);   // 最后一项：纱面上下也在错动，褶子真正的位置要把它算进去，不然边是硬的
                o.k.w = max(o.k.w, sqrt(unity_OrthoParams.w * 50 * fold * st / (wide * _ScreenSize.x * .5 * UNITY_MATRIX_P._m00)));   // 厨房（正交相机）：纱越窄，边越要软。离褶子 X 个像素处 dx² ≈ X·4.8·fold / 纱宽几个像素，不管的话窄的地方一个像素就从没有跳到最浓。书桌（透视）这一项是 0，照旧
                float3 wp = TransformObjectToWorld(c); o.h = TransformWorldToHClip(wp); o.eye = -TransformWorldToView(wp).z; return o;
            }
            float4 frag(V i) : SV_Target
            {
                float dx = .34 + i.k.z * .42 * FOLD * cos(i.k.y) + i.w.w, c2 = i.k.w * i.k.w, d2 = dx * dx, side = saturate(1 - i.w.x * i.w.x);   // dx：纱面被横向压缩成多少，变号的地方就是褶子
                float wisp = 4 * c2 * d2 / ((d2 + c2) * (d2 + c2));                                                                                // 褶子上正好是 0，往里一点最浓，摊开的地方又淡下去：一条两边都软的细缕
                float silk = .55 + .75 * N(float2(i.w.x * 4.3 + i.w.z * 11, i.w.y * .9)), a = saturate(i.k.x) * wisp * side * side * silk * _Amount * _Alpha; a = 1 - exp(-1.7 * a);
                if (_Soft > 0) { float raw = behind(i.h.xy), z = unity_OrthoParams.w > .5 ? lerp(_ProjectionParams.z, _ProjectionParams.y, raw) : LinearEyeDepth(raw, _ZBufferParams); a *= smoothstep(0, 1, (z - i.eye) / _Soft); }
                float3 sky = max(_FishSky.rgb, .02); sky = sky * sky * 1.25 + _FishSun.rgb * _FishSun.rgb * .12 + _FishGlow[4].rgb * .05 + .10; float lit = .5 + .5 * dx / sqrt(d2 + .06);
                return float4(sky * lerp(float3(.58, .60, .64), float3(1.10, 1.07, 1.02), lit) * a, a);   // 纱的一面朝亮、一面背光带点蓝灰：在米白的锅身前面、深色的锅盖前面都看得见。天光是 Gamma 色，平方近似换回线性
            }
            ENDHLSL
        }
        Pass   // 1 半张深度（FishFx.HalfDepth）：只盖住这个发射口的热气到得了的那块屏，一个通道存一个像素，取 4 个采样里最远的（和 URP 拷深度图时一样，CopyDepthPass.hlsl）。LightMode 是自己起的名字，相机不会自己画它
        {
            Name "SteamDepth" Tags { "LightMode" = "FishSteamDepth" } Blend Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Burst; float4 _Size, _Lean; Texture2DMS<float, 4> _FishCamDeep;
            float4 vert(uint id : SV_VertexID) : SV_POSITION
            {
                // 第 0 遍 veil() 的每一项都取到最大：大摆 .78、对折 (.34 + .336) × .52、喷出来时再宽，加上口子和吹偏。改 veil() 时这里要跟着改
                float3 r = float3(_Size.x * (.78 + .352 * (1 + _Burst * 2) + .6 * _Burst) + _Size.z * .5, 0, _Size.x * .13 * (1 + _Burst * 2)), lo = float3(-r.x, -.06 * _Size.y, -r.z) + min(_Lean.xyz, 0), hi = float3(r.x, 1.06 * _Size.y, r.z) + max(_Lean.xyz, 0);
                float2 a = 1e9, b = -1e9; for (uint k = 0; k < 8; k++) { float4 h = TransformWorldToHClip(TransformObjectToWorld(lerp(lo, hi, float3(k & 1, (k >> 1) & 1, k >> 2)))); a = min(a, h.xy / h.w); b = max(b, h.xy / h.w); }
                float2 pad = 8 * _ScreenSize.zw;   // 四周多留 4 个像素
                return float4(id == 1 || id == 2 || id == 4 ? b.x + pad.x : a.x - pad.x, id == 2 || id == 4 || id == 5 ? b.y + pad.y : a.y - pad.y, UNITY_NEAR_CLIP_VALUE, 1);
            }
            float far4(int2 p)
            {
                float4 z = float4(_FishCamDeep.Load(p, 0), _FishCamDeep.Load(p, 1), _FishCamDeep.Load(p, 2), _FishCamDeep.Load(p, 3));
            #if UNITY_REVERSED_Z
                return min(min(z.x, z.y), min(z.z, z.w));
            #else
                return max(max(z.x, z.y), max(z.z, z.w));
            #endif
            }
            float4 frag(float4 h : SV_POSITION) : SV_Target { int2 p = int2(h.xy) * 2; return float4(far4(p), far4(p + int2(1, 0)), far4(p + int2(0, 1)), far4(p + 1)); }
            ENDHLSL
        }
    }
}
