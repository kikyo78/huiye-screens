// 大黑PA 公用：坐标、雾、灯、色调映射、抖动。数字都从 常数.json 来（DaikokuView.Setup 传），公式和 08_实时/验算.py 逐项对过。
// 场景坐标 (a 往里, b 往右, h 上)，米；世界 (x 右, y 往里, z 上)，带 9° 斜切。图和 RenderTexture 都按 Unity 的惯例：第 0 行是画面最下面一行，所以 SV_Position 可以直接拿去 Load。
#ifndef DAIKOKU_INCLUDED
#define DAIKOKU_INCLUDED
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
SAMPLER(sampler_linear_clamp); SAMPLER(sampler_trilinear_clamp); SAMPLER(sampler_point_clamp); SAMPLER(sampler_linear_repeatU_clampV);
static const float2 CELLS = float2(672, 324);
float4 _DaikokuO, _DaikokuRx, _DaikokuRu, _DaikokuV;      // O、右、上、指向眼睛；w 依次是 1/眼睛多远、展开表的 u0、1/(u1−u0)、MH
float4 _DaikokuUa, _DaikokuUb;                            // a、b 两个方向（世界 x、y）；z 是 a0、b0，w 是 tan9°、地面往下落多少
TEXTURE2D(_DaikokuUnwrap);

float3 World(float3 q) { float2 p = (q.x - _DaikokuUa.z) * _DaikokuUa.xy + (q.y - _DaikokuUb.z) * _DaikokuUb.xy; return float3(p, q.z - _DaikokuUa.w * p.y - _DaikokuUb.w); }
float3 WorldDir(float3 d) { float2 p = d.x * _DaikokuUa.xy + d.y * _DaikokuUb.xy; return float3(p, d.z - _DaikokuUa.w * p.y); }                          // 物体上的方向（切线）
float3 WorldNormal(float3 n) { float2 p = n.x * _DaikokuUa.xy + n.y * _DaikokuUb.xy; return float3(p.x, p.y + _DaikokuUa.w * n.z, n.z); }               // 法线：斜切的逆转置，没有归一
float Height(float3 P) { return P.z + _DaikokuUa.w * P.y + _DaikokuUb.w; }                                                                         // 世界 → 离路面多高
float Far(float3 P) { return -dot(P, _DaikokuV.xyz); }     // 深度 d，越大越远，和「深」同一个数
/// 世界 → 展开图 0–1（x 右、y 上）。眼睛在一万一千米外，k 是这一点远近的缩放：不乘的话 30 米远处会差一格
float2 Unwrap(float3 P)
{
    float3 p = P - _DaikokuO.xyz; float k = 1 / (1 - dot(p, _DaikokuV.xyz) * _DaikokuO.w), u = dot(p, _DaikokuRx.xyz) * k, v = dot(p, _DaikokuRu.xyz) * k;
    float2 t = SAMPLE_TEXTURE2D_LOD(_DaikokuUnwrap, sampler_linear_clamp, float2((saturate((u - _DaikokuRx.w) * _DaikokuRu.w) * 1023 + .5) / 1024, .5), 0).rg;
    return float2(t.x, (v - t.y) / _DaikokuRu.z / _DaikokuV.w + .5);
}
/// 画进一张小图：rect ＝ 这张图盖住的那块格子（左、下、宽、高）。不经过相机和 Unity 的投影，上下翻转和深度反向自己处理
float4 Clip(float2 uv, float d, float4 rect)
{
    float2 c = (uv * CELLS - rect.xy) / rect.zw * 2 - 1; float z = saturate((d + 20) / 120);
#if UNITY_UV_STARTS_AT_TOP
    c.y = -c.y;
#endif
#if UNITY_REVERSED_Z
    z = 1 - z;
#endif
    return float4(c, z, 1);
}
float4 _DaikokuGlass;                                     // 屏幕那层玻璃：x 是弯的半径（中间一段圆弧，两边 45° 平板），其余看用的地方
float Glass(float x) { float r = _DaikokuGlass.x; x = abs(x); return x < r * .70710678 ? r - sqrt(max(r * r - x * x, 0)) : x - r * .41421356; }   // 世界 y 比它小就在玻璃外面
float4 _DaikokuLevel;                                     // 常数里的「平」、「框斜」的左半边和右半边。地面往里斜 9°，屏幕的框在场景里也跟着斜，土层上沿才和水冷屏的边框平行：玻璃上高 H 的点，世界 z ＝ H − 框斜·y − 平。两边的斜度是用户在真屏上拉出来的，中间 y ＝ 0，接得上
float3 OnGlass(float2 uv) { float r = _DaikokuGlass.x, s = (uv.x - .5) * 3 * PI, w = max(abs(s) - PI / 4, 0), t = min(abs(s), PI / 4), y = (1 - cos(t) + w * .70710678) * r; return float3((sin(t) + w * .70710678) * (s < 0 ? -r : r), y, (uv.y - .5) * _DaikokuV.w - (s < 0 ? _DaikokuLevel.y : _DaikokuLevel.z) * y - _DaikokuLevel.x); }   // 屏幕上这一点在玻璃的哪里：中间四分之一圆，两边平板
struct Full { float4 h : SV_POSITION; };
Full FullVert(uint id : SV_VertexID) { Full o; o.h = float4(float2((id << 1) & 2, id & 2) * 2 - 1, 0, 1); return o; }

// ---------------- 光 ----------------
float4 _DaikokuFogA, _DaikokuFogB, _DaikokuFogAt;          // 雾的颜色 × 亮（线性）× 这套光占多少，a ＝ 最浓 × 占多少；_FogAt：从 y 的哪里到哪里
float3 Fog(float3 c, float y) { float k = smoothstep(_DaikokuFogAt.x, _DaikokuFogAt.y, y); return c * (1 - k * (_DaikokuFogA.a + _DaikokuFogB.a)) + k * (_DaikokuFogA.rgb + _DaikokuFogB.rgb); }
float4 _DaikokuMix;                                       // B 那套光占多少、曝光倍数、雨、光晕强度
float Cloudy() { return 1 - .8 * saturate(_DaikokuMix.z * 1.6); }      // 下雨天阴，太阳那份还剩多少
/// 一盏灯：p 位置（w = 1）或照来的方向（w = 0，太阳）；d 朝哪边、w 是光锥边上的余弦；c 每球面度的瓦数（太阳是每平米的瓦数），w 是从锥边到全亮的余弦差，0 = 面光（按余弦）
float3 Lamp(float4 p, float4 d, float4 c, float3 P, out float3 L, out float far)
{
    float3 v = p.xyz - P * p.w; far = max(length(v), .05); L = v / far; float k = -dot(L, d.xyz), r = far * far; if (p.w == 0) far = 4;   // 太阳：v 是单位向量，照度不随远近变；far 只给 Gloss 用，高光撑宽 .25/8 弧度，比真太阳（半径半度）宽三四倍，车动起来亮点才不闪
    return c.rgb * (c.w > 0 ? smoothstep(d.w, d.w + c.w, k) : saturate(k)) / r;
}
/// 一盏有大小的灯在粗糙面上的高光（GGX），返回要乘照度的数，已经乘过 n·l。size ＝ 灯的半径，把高光撑宽到灯那么大
float Gloss(float3 N, float3 V, float3 L, float rough, float size, float far, float F0)
{
    float a = max(rough * rough, .002), w = saturate(a + size / (2 * far)), nl = saturate(dot(N, L)), nv = saturate(dot(N, V)) + 1e-3; float3 H = normalize(L + V); float nh = saturate(dot(N, H)), vh = saturate(dot(V, H));
    float q = nh * nh * (w * w - 1) + 1, D = w * w / (PI * q * q), G = .5 / (nl * sqrt(nv * nv * (1 - a * a) + a * a) + nv * sqrt(nl * nl * (1 - a * a) + a * a) + 1e-5), F = F0 + (1 - F0) * pow(1 - vh, 5);
    return D * G * F * nl;
}
#define LAMPS 32
float4 _DaikokuLampP[LAMPS], _DaikokuLampD[LAMPS], _DaikokuLampC[LAMPS]; float4 _DaikokuLamps;   // 依次：场景的灯 [0, x)，其中 B 那套光从 w 起，每套的头一盏投影；车带来的灯里会在湿地上映出来的 [x, y)、只照亮地面的 [y, z)
/// 顺着灯光落到路面上的那一点
float3 Fall(float4 l, float3 P) { float h = max(Height(P), 0), H = l.z + _DaikokuUa.w * l.y + _DaikokuUb.w * l.w; return (P * H - l.xyz * h) / (H - l.w * h); }
TEXTURE2D(_DaikokuPlateA); TEXTURE2D(_DaikokuPlateB); TEXTURE2D(_DaikokuAlbedo); TEXTURE2D(_DaikokuPos);
/// 第 k 盏（投影的那盏）照不照得到 P：顺着光落到路面上，那一格的底图要是比「反照率 × 这套光的各盏灯」暗得多，就是被门架、高架挡住了。影子早就烘在底图里，不用另存。share：这套光占多少
float Seen(TEXTURE2D(plate), float share, int k, int end, float3 P)
{
    float2 cell = Unwrap(Fall(_DaikokuLampP[k], P)) * CELLS; int3 m = int3(cell, 0); float4 at = _DaikokuPos.Load(m); if (any(cell < 0) || any(cell >= CELLS) || at.w <= 0 || abs(at.z) > .4) return 1;
    float3 Q = World(at.xyz), N = normalize(float3(0, _DaikokuUa.w, 1)), E = 0; [loop] for (int i = k; i < end; i++) { float3 L; float far; float3 e = Lamp(_DaikokuLampP[i], _DaikokuLampD[i], _DaikokuLampC[i], Q, L, far); E += e * saturate(dot(N, L)); }
    E *= _DaikokuAlbedo.Load(m).rgb * INV_PI; return smoothstep(.35, .75, Max3(plate.Load(m).r, plate.Load(m).g, plate.Load(m).b) * share / max(Max3(E.r, E.g, E.b), 1e-5));
}

// ---------------- 出格 ----------------
/// Khronos PBR Neutral，再转 sRGB。c 已经乘过曝光
float3 Display(float3 c)
{
    float x = Min3(c.r, c.g, c.b); c -= x < .08 ? x - 6.25 * x * x : .04; float p = Max3(c.r, c.g, c.b);
    if (p > .76) { float n = 1 - .0576 / (p - .52); c = lerp(c * n / p, n.xxx, 1 - 1 / (.15 * (p - n) + 1)); }
    c = saturate(c); return c <= .0031308 ? c * 12.92 : 1.055 * pow(max(c, 1e-9), 1 / 2.4) - .055;
}
/// 8×8 拜耳，−.5 到 .5。p 从左上角数
float Bayer(uint2 p) { uint r = 0; [unroll] for (uint i = 0; i < 3; i++) { uint x = (p.x >> i) & 1, y = (p.y >> i) & 1; r |= ((x ^ y) << 1 | y) << (2 * (2 - i)); } return (r + .5) / 64 - .5; }
#endif
