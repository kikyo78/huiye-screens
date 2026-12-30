// 屋里的空气：薄雾、光柱、灯下和楼梯口的暖雾、尘埃。在眼睛空间里画（弯屏展开之前），左右两半是同一台相机、同一条视线，折线处天然接得上。
// 光柱是一块斜棱柱：窗洞沿太阳方向推进屋里。视线进出它的两个点直接算，中间只取 6 + 3 个点；取的是「日光小图」——FishRoom.hlsl 的 roomSun 按（窗上位置，走了多远）打成的一张 256² 的图，
// 所以光柱和地上的光斑是同一个函数：光斑挪到哪、叶子晃到哪，光柱下端就在哪。
// 0 日光小图；1 低分辨率走一遍（雾 + 到面的距离）；2 4×4 抹平抖动；3 按深度放大、盖到画面上；4 尘埃
Shader "DaFeiYu/Mist"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" } ZTest Always ZWrite Off Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4 _AirRect;    // 日光小图盖住的窗平面：左、下、宽、高（窗洞四周多留一点，影子的软边在里面）
        float4 _AirFar;     // 小图四个通道各是离窗多远（沿光线，BU）
        float4x4 _AirFromWin;   // （窗上的 u、v，沿光线走了多远）→ 房间里的位置
        float3 winPoint(float2 uv, float t) { return mul(_AirFromWin, float4(uv, t, 1)).xyz; }
        ENDHLSL

        Pass   // 0 日光小图
        {
            Name "AirSun"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "FishRoom.hlsl"
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 v : POSITION, float2 uv : TEXCOORD0) { V o; o.h = TransformObjectToHClip(v.xyz); o.uv = uv; return o; }
            float4 frag(V i) : SV_Target { float2 w = _AirRect.xy + i.uv * _AirRect.zw; return float4(roomSun(winPoint(w, _AirFar.x)), roomSun(winPoint(w, _AirFar.y)), roomSun(winPoint(w, _AirFar.z)), roomSun(winPoint(w, _AirFar.w))); }
            ENDHLSL
        }

        Pass   // 1 低分辨率走一遍
        {
            Name "AirMarch"
            HLSLPROGRAM
            #pragma vertex full
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _AIR_DIRECT
            #include "FishMist.hlsl"
            #define TAPS 6
            // 视线穿过一块平板（a + s·d 在 lo…hi 之间）的进出点，和已有的一段取交
            void slab(float a, float d, float lo, float hi, inout float s0, inout float s1) { d = abs(d) < 1e-5 ? 1e-5 : d; float x = (lo - a) / d, y = (hi - a) / d; s0 = max(s0, min(x, y)); s1 = min(s1, max(x, y)); }
            // 一团光把沿途的雾照亮多少：解析积分，r 让它在中心不发散；隔远了很快收掉，不然整面墙都跟着泛白
            float glowAlong(float3 O, float3 D, float3 P, float r, float s0, float s1) { float3 q = P - O; float m = dot(q, D), e = max(dot(q, q) - m * m, 0), d = sqrt(e + r * r); return (atan((s1 - m) / d) - atan((s0 - m) / d)) / d * exp(-e / (r * r * 5)); }
            // 沿视线走到 s 的地方有多少太阳：日光小图 × 她和家具的影子 × 离窗越远越淡，紧贴着窗的那一截也薄（不然隔着它看窗外全是白的） × 她身前的雾薄一截（她才浮得出来）
            float tap(float3 e, float3 D, float3 q0, float3 dq, float s, float lod) { float3 q = q0 + dq * s; float g = beam(q, lod); if (_AirHi.w > .01 && g > .002) g *= lerp(1, shade(e + D * s), _AirHi.w); return g * exp(-q.z * _AirBeam.a) * smoothstep(0, .9, q.z) * lerp(_AirSheet.w, 1, smoothstep(_AirLo.w - .9, _AirLo.w, s)); }
            struct O2 { float4 fog : SV_Target0; float near : SV_Target1; };
            O2 frag(F i)
            {
                O2 o; float raw = rawDepth(i.uv); float3 w = ComputeWorldSpacePosition(i.uv, raw, UNITY_MATRIX_I_VP), e = unity_OrthoParams.w > .5 ? ComputeWorldSpacePosition(i.uv, UNITY_NEAR_CLIP_VALUE, UNITY_MATRIX_I_VP) : _WorldSpaceCameraPos;
                float3 D = w - e; float far = length(D); D /= far; float3 O = toRoom(e), d = mul((float3x3)_FishToRoom, D); o.near = far; float3 c = 0;
                float s0 = 0, s1 = far; slab(O.x, d.x, _AirLo.x, _AirHi.x, s0, s1); slab(O.y, d.y, _AirLo.y, _AirHi.y, s0, s1); slab(O.z, d.z, _AirLo.z, _AirHi.z, s0, s1); float len = max(s1 - s0, 0);
                // 薄雾：走得越远越厚，她身后的再厚一截，她就从雾里浮出来。大而慢的起伏，别是一张死的灰片
                float3 mid = O + d * (s1 - .35 * len); float roll = .82 + .18 * sin(mid.x * 1.9 + _AirThick.w * 2 + 1.3 * sin(mid.z * 1.4 - _AirThick.w)) * sin(mid.y * 2.3 + mid.z * 1.1 + _AirThick.w * 3);
                float a = _AirHaze.a * (1 - exp(-(_AirThick.x * len + _AirThick.y * max(s1 - max(s0, _AirLo.w), 0)) * roll)); c += _AirHaze.rgb * a;
                if (len > 0)
                {
                    c += _AirWin.rgb * (glowAlong(O, d, _AirWinAt.xyz, _AirWin.a, s0, s1) * roll);
                    UNITY_BRANCH if (_AirStair.a > 0) c += _AirStair.rgb * glowAlong(O, d, _AirStairAt.xyz, _AirStairAt.w, s0, s1);
                    UNITY_BRANCH if (_AirLamp.a > 0)   // 台灯：只有灯罩口以下的那个锥里有光。按张角匀着取 5 个点，近处密远处疏，不用抖动
                    {
                        float3 q = _AirLampAt.xyz - O; float m = dot(q, d), r = sqrt(max(dot(q, q) - m * m, 0) + _AirLampAt.w * _AirLampAt.w), t0 = atan((s0 - m) / r), t1 = atan((s1 - m) / r), sum = 0;
                        for (int k = 0; k < 5; k++) { float3 p = O + d * (m + r * tan(lerp(t0, t1, (k + .5) / 5))) - _AirLampAt.xyz; float l = length(p); sum += smoothstep(_AirLampDir.w - .16, _AirLampDir.w + .34, dot(p, _AirLampDir.xyz) / max(l, 1e-4)) * exp(-l * l * 2.2); }
                        c += _AirLamp.rgb * (sum / 5 * (t1 - t0) / r);
                    }
                    // 光柱
                    UNITY_BRANCH if (_AirBeam.r + _AirBeam.b > 1e-6)
                    {
                        float3 q0 = float3(dot(float4(O, 1), _FishLeafU), dot(float4(O, 1), _FishLeafV), dot(float4(O, 1), _FishLeafT)), dq = float3(dot(d, _FishLeafU.xyz), dot(d, _FishLeafV.xyz), dot(d, _FishLeafT.xyz)); float b0 = s0, b1 = s1;
                        slab(q0.x, dq.x, _AirRect.x, _AirRect.x + _AirRect.z, b0, b1); slab(q0.y, dq.y, _AirRect.y, _AirRect.y + _AirRect.w, b0, b1); slab(q0.z, dq.z, .02, 12, b0, b1); float run = b1 - b0;
                        if (run > 0)
                        {
                            uint2 px = uint2(i.h.xy) & 3; float j = (((px.x ^ px.y) & 1) * 8 + (px.y & 1) * 4 + (((px.x ^ px.y) >> 1) & 1) * 2 + (px.y >> 1) + .5) / 16;   // 4×4 的拜耳格：下一遍正好按 4×4 抹平
                            // 雾不是匀的：在窗洞正中、迎着视线的那一片最浓。条纹是沿着光走的，只要不是把四格窗全平均掉，窗棂和叶影就还看得出来
                            float2 half_ = _AirRect.zw * .5, w0 = (q0.xy - _AirRect.xy) / half_ - 1, dw = dq.xy / half_; float per = length(dw); float m0 = dot(w0, dw) / per;
                            float texel = length(dq.xy / _AirRect.zw) * 256, all_ = 0;
                            // 别处淡淡的一层：3 个点，取得很糊
                            float wide = log2(max(texel * run / 3 * .5, 1)); for (int n = 0; n < 3; n++) all_ += tap(e, D, q0, dq, b0 + (n + j) / 3 * run, wide); all_ *= _AirSheet.y * run / 3;
                            // 最浓的那一片：6 个点全放在它里面，所以窗棂和叶影是清楚的
                            float mid_ = -m0 / per, w2 = 1.9 * _AirSheet.x / per, c0 = max(b0, mid_ - w2), c1 = min(b1, mid_ + w2), part = c1 - c0;
                            if (part > 0)
                            {
                                float lod = log2(max(texel * part / TAPS * .5, 1)), sum = 0, wt = 0; for (int k = 0; k < TAPS; k++) { float s = c0 + (k + j) / TAPS * part, m = (s - mid_) * per / _AirSheet.x, f = exp(-m * m); sum += tap(e, D, q0, dq, s, lod) * f; wt += f; }
                                float g = sum / wt; all_ += lerp(g, g * g / _AirSheet.z, _AirThick.z) * wt / TAPS * part;   // 再把反差拉开一些。0 还是 0，光柱不会长到光斑外面去
                            }
                            c += _AirBeam.rgb * all_;
                        }
                    }
                }
                float3 ps = toRoom(w), k0 = ps - _AirSignA.xyz, k1 = ps - _AirSignB.xyz; float thin = 1 - _AirSignA.w * (exp(-dot(k0, k0) * _AirSignB.w) + exp(-dot(k1, k1) * _AirSignB.w));   // 墙上两块指示牌前面的雾薄一点，字才清楚
                o.fog = float4(max(c, 0), a) * thin; return o;
            }
            ENDHLSL
        }

        Pass   // 2 把 4×4 的抖动抹平，隔着东西的不混
        {
            Name "AirBlur"
            HLSLPROGRAM
            #pragma vertex full
            #pragma fragment frag
            #include "FishMist.hlsl"
            float4 frag(F i) : SV_Target
            {
                int2 p = int2(i.h.xy), hi = int2(_AirSize.xy) - 1; float z = LOAD_TEXTURE2D(_AirNear, p).r, w = 0; float4 c = 0;
                for (int y = -2; y < 2; y++) for (int x = -2; x < 2; x++) { int2 q = clamp(p + int2(x, y), 0, hi); float e = (LOAD_TEXTURE2D(_AirNear, q).r - z) * 7, k = 1 / (1 + e * e * e * e); c += LOAD_TEXTURE2D(_AirFog0, q) * k; w += k; }
                return c / w;
            }
            ENDHLSL
        }

        Pass   // 3 按深度放大：四个邻居里只要和自己在同一个面上的
        {
            Name "AirBlend" Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex full
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _AIR_DIRECT
            #include "FishMist.hlsl"
            float4 frag(F i) : SV_Target
            {
                float raw = rawDepth(i.uv); float3 w = ComputeWorldSpacePosition(i.uv, raw, UNITY_MATRIX_I_VP); float z = unity_OrthoParams.w > .5 ? lerp(_ProjectionParams.z, _ProjectionParams.y, raw) - _ProjectionParams.y : length(w - _WorldSpaceCameraPos);
                float2 u = i.uv * _AirSize.xy - .5, b = floor(u), f = u - b; int2 hi = int2(_AirSize.xy) - 1; float4 c = 0; float s = 0;
                for (int k = 0; k < 4; k++) { int2 o = int2(k & 1, k >> 1), q = clamp(int2(b) + o, 0, hi); float e = (LOAD_TEXTURE2D(_AirNear, q).r - z) * 9, g = (o.x ? f.x : 1 - f.x) * (o.y ? f.y : 1 - f.y) / (1e-3 + e * e * e * e) + 1e-6; c += LOAD_TEXTURE2D(_AirFog, q) * g; s += g; }
                c /= s; return float4(c.rgb, _AirOnly > .5 ? 1 : c.a);
            }
            ENDHLSL
        }

        Pass   // 4 尘埃：位置是时刻的函数，没有状态。亮度在顶点里算好，没被照到的直接扔掉
        {
            Name "AirDust" ZTest LEqual Blend One One, Zero One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "FishMist.hlsl"
            float4 H4(uint n) { uint3 v = uint3(n, n ^ 0x9E3779B9u, n * 7u + 3u) * uint3(1664525u, 1013904223u, 2654435769u); v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16u; uint w = v.x ^ v.y ^ v.z; w = w * 747796405u + 2891336453u; return float4(v & 0xffffu, w & 0xffffu) / 65535.; }
            struct V { float4 h : SV_POSITION; float3 uv : TEXCOORD0; nointerpolation float3 c : TEXCOORD1; };
            V vert(uint id : SV_VertexID)
            {
                uint n = id / 6, k = id % 6; float2 q = float2(k == 1 || k == 2 || k == 4, k == 2 || k == 4 || k == 5) * 2 - 1; V o; o.h = float4(0, 0, -1, 1); o.uv = 0; o.c = 0; int grp = n < _AirCount.x ? 0 : n < _AirCount.y ? 1 : n < _AirCount.z ? 2 : 3;
                uint own = n - (uint)(grp == 0 ? 0 : grp == 1 ? _AirCount.x : grp == 2 ? _AirCount.y : _AirCount.z) + (uint)grp * 4099u; float4 h = H4(own + 11), g = H4(own + 7919);   // 每组自己从头编号：别的组开关、增减时，这一组的颗粒不会一起换位置
                float3 lo = grp == 0 ? _AirMoteLo.xyz : grp == 1 ? _AirLampAt.xyz - _AirLampBox.xyz : grp == 2 ? _AirStairAt.xyz - float3(.55, .85, .55) : _AirMoteLo.xyz, hi = grp == 0 ? _AirMoteHi.xyz : grp == 1 ? _AirLampAt.xyz + _AirLampBox.xyz : grp == 2 ? _AirStairAt.xyz + float3(1.1, .55, 1.1) : _AirMoteHi.xyz;
                // 一个周期里走整数圈，折回来正好接上。再叠两层绕动：大的那层按位置定相位，挨着的几颗一起被气流带着走；小的那层各走各的。合起来每秒飘二三十个像素
                float T = _AirTime * 6.2831853; float3 turns = round((g.xyz - float3(.5, .40, .5)) * float3(26, 16, 26)), f = frac(h.xyz + turns * _AirTime), p = lo + f * (hi - lo), edge = smoothstep(0, .06, f) * smoothstep(0, .06, 1 - f); float3 flow = f.yzx * 12.566371 + f.zxy * 6.2831853, a = h.yzx * 40;
                p += .075 * sin(T * float3(61, 47, 53) + flow) + .018 * sin(T * floor(130 + 90 * g.zxy) + a);
                // 光在这里有多亮
                float3 qz = float3(dot(float4(p, 1), _FishLeafU), dot(float4(p, 1), _FishLeafV), dot(float4(p, 1), _FishLeafT)); float3 wp = mul(_AirToWorld, float4(p, 1)).xyz; float2 in_ = (qz.xy - _AirRect.xy) / _AirRect.zw; float lit = qz.z > .05 && all(in_ == saturate(in_)) ? beam(qz, grp == 3 ? 3 : 1) : 0;
                if (lit > .01 && _AirHi.w > .01) lit *= lerp(1, shade(wp), _AirHi.w); float3 L = _AirDustSun.rgb * lit;
                if (_AirLamp.a > 0) { float3 r = p - _AirLampAt.xyz; float l = length(r); L += _AirDustLamp.rgb * smoothstep(_AirLampDir.w - .05, _AirLampDir.w + .3, dot(r, _AirLampDir.xyz) / max(l, 1e-4)) / (l * l + .10) * exp(-l * .8); }
                if (_AirStair.a > 0) { float3 r = p - _AirStairAt.xyz; L += _AirDustStair.rgb / (dot(r, r) + .12) * exp(-dot(r, r) * 1.2); }
                if (_AirDustTop.a > 0) L += _AirDustTop.rgb / (max(_AirDustTop.a - p.y, .1) * .6 + .6);   // 厨房的灯带：越高越亮
                // 大多很暗，偶尔转到亮面闪一下
                float glint = pow(.5 + .5 * sin(T * floor(130 + 210 * g.w) + h.w * 40), 7), bright = (grp == 3 ? .55 + .45 * glint : .10 + (.55 + .9 * h.w) * glint) * edge.x * edge.y * edge.z;
                float3 E = unity_OrthoParams.w > .5 ? wp - UNITY_MATRIX_V[2].xyz * -8 : _WorldSpaceCameraPos, dir = wp - E; float z = unity_OrthoParams.w > .5 ? 1 : length(dir); dir = normalize(dir);
                // 别在她脸前面闪：眼睛 → 这一颗的连线擦过她的头，而它又在头前面
                float3 hd = _AirHead.xyz - wp; float along = dot(hd, dir); bright *= along > 0 ? smoothstep(.80, 1.25, length(hd - dir * along) / _AirHead.w) : 1;
                float px = _AirDust.w * z, core = _AirDust.x * (.55 + .9 * h.w * h.w) * (grp == 3 ? 1.6 : 1), blur = unity_OrthoParams.w > .5 ? (grp == 3 ? .05 : .004) : abs(z - _AirDust.y) * _AirDust.z * (grp == 3 ? 1 : .35) + (grp == 3 ? .035 : 0), R = max(sqrt(core * core + blur * blur), px * 1.15);
                float3 c = L * bright * (grp == 3 ? .034 : min(core * core / (R * R), 1) * .9 + .06 * min(core / R, 1)); c /= 1 + .8 * max(c.r, max(c.g, c.b)); float top = max(c.r, max(c.g, c.b)); if (top < .0015) return o; c *= smoothstep(.0015, .006, top);   // 太暗的不画；快到那儿时先淡掉，不然大圆斑会一下子没了
                float round_ = grp == 3;   // 只有近处那几颗是圆斑；别的不管多大都是边缘化开的一点，不然像硬白点
                wp += (UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y) * R * lerp(1.7, 1.08, round_); o.h = TransformWorldToHClip(wp); o.uv = float3(q * lerp(1.7, 1.08, round_), round_); o.c = c; return o;
            }
            float4 frag(V i) : SV_Target { float r = length(i.uv.xy), spot = exp(-r * r * 2.2) * smoothstep(1.7, 1.2, r), disc = smoothstep(1.06, .86, r) * (.72 + .28 * r * r); return float4(i.c * lerp(spot, disc, i.uv.z), 0); }
            ENDHLSL
        }

        Pass   // 5 测试：光柱的脚和光斑对不对得上（FishMist.Foot）
        {
            Name "AirFoot"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "FishRoom.hlsl"
            #include "FishMist.hlsl"
            float _AirPlane; struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(float4 v : POSITION, float2 uv : TEXCOORD0) { V o; o.h = TransformObjectToHClip(v.xyz); o.uv = uv; return o; }
            float4 frag(V i) : SV_Target
            {
                float3 lo = _AirLo.xyz, hi = _AirHi.xyz, p = _AirPlane < .5 ? float3(lerp(lo.x, hi.x, i.uv.x), 0, lerp(lo.z, hi.z, i.uv.y)) : _AirLo.x > -.5 ? float3(0, lerp(0, hi.y, i.uv.y), lerp(lo.z, hi.z, i.uv.x)) : float3(lerp(-.7, .7, i.uv.x), lerp(0, hi.y, i.uv.y), lo.z);
                float4 q = float4(p, 1); float3 w = float3(dot(q, _FishLeafU), dot(q, _FishLeafV), dot(q, _FishLeafT)); float2 in_ = (w.xy - _AirRect.xy) / _AirRect.zw; return float4(roomSun(p), w.z > .02 && all(in_ == saturate(in_)) ? beam(w, 0) : 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
