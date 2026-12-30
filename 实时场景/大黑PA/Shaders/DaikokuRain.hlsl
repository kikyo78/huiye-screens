// 下雨。一滴一个小四边形，全在顶点着色器里按时间算出来，不记上一帧。前面一批落在看得见的地方，落地溅一下（积水上是一圈水纹）；接着一批只是从空中划过去；最后一批从桥底边上往下滴。
// 雨落到哪由 _DaikokuRainMap 说了算（08_实时/雨/烘雨.py 从天上往下量的高度），桥底下就没有雨。一格一格画，不糊边，过得了抖动和色表。
#ifndef DAIKOKU_RAIN
#define DAIKOKU_RAIN
struct Drip { float4 p; };
StructuredBuffer<Drip> _DaikokuDrips;                                    // 会滴水的点：世界 x、y、桥底多高、落到多高
float4 _DaikokuRainAt, _DaikokuRainN;                                    // 第几秒、雨多大 0–1、1/曝光、（空）；三批各多少滴
struct R { float4 h : SV_POSITION; nointerpolation float4 at : TEXCOORD0; nointerpolation float4 c : TEXCOORD1; nointerpolation float2 more : TEXCOORD2; };   // at：最下面一格（格）、往上一格往右偏多少、多长（负的是溅起来的第几下）；c：颜色、多浓；more：离镜头多远、是不是水纹
float3 Dice(uint a, uint b, uint c) { uint3 v = uint3(a, b, c) * 1664525u + 1013904223u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16u; v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; return v * (1 / 4294967296.0); }
TEXTURE2D(_DaikokuCarTex); TEXTURE2D(_DaikokuTraffic); float _DaikokuTrafficOn; float4 _DaikokuCarRect, _DaikokuFoot[2], _DaikokuFootAt[2];
float OnCar(float2 cell) { float2 uv = (cell - _DaikokuCarRect.xy) / max(_DaikokuCarRect.zw, 1); return _DaikokuCarRect.z > 0 && all(uv > 0) && all(uv < 1) ? SAMPLE_TEXTURE2D_LOD(_DaikokuCarTex, sampler_linear_clamp, uv, 0).a : 0; }
float OnRide(float2 cell) { return _DaikokuTrafficOn > 0 ? _DaikokuTraffic.Load(int3(cell, 0)).a : 0; }
/// 这一滴照到多少光：四周的天光（雾的颜色），加上路灯、大灯、尾灯。灯光里的雨最显眼
float3 Lit(float3 P) { float3 E = 0, L; float far; [loop] for (int l = 0; l < (int)_DaikokuLamps.y; l++) { if (_DaikokuLampP[l].w > 0) E += Lamp(_DaikokuLampP[l], _DaikokuLampD[l], _DaikokuLampC[l], P, L, far); } float top = Max3(E.r, E.g, E.b) + 1e-5, most = 1.1 * _DaikokuRainAt.z; E *= .16; top *= .16; E *= most / (most + top); return (_DaikokuFogA.rgb + _DaikokuFogB.rgb) / max(_DaikokuFogA.a + _DaikokuFogB.a, .01) * .9 + E; }
R RainVert(uint id : SV_VertexID)
{
    R o; o.h = 0; o.at = 0; o.c = 0; o.more = 0; uint n = id / 6, k = id % 6, kind = n < (uint)_DaikokuRainN.x ? 0 : n < (uint)(_DaikokuRainN.x + _DaikokuRainN.y) ? 1 : 2; uint s0 = kind == 0 ? n : kind == 1 ? n - (uint)_DaikokuRainN.x + 4096 : n - (uint)(_DaikokuRainN.x + _DaikokuRainN.y) + 8192;      // 每批各编各的号：雨慢慢变大时，前一批多一滴，后一批不会整批换位置
    float t = _DaikokuRainAt.x, heavy = _DaikokuRainAt.y;
    float3 wind = float3(.13, .05, -1), one = Dice(s0, 7, 1), P; float speed = 7.5 + 2 * one.y, life = kind == 0 ? .52 + .14 * one.z : kind == 1 ? .50 + .2 * one.z : .9 + 1.6 * one.z; if (kind == 2) { float4 p = _DaikokuDrips[n - (uint)(_DaikokuRainN.x + _DaikokuRainN.y)].p; life = max(life, sqrt((p.z - p.w) / 4.9) + .14); }      // 桥高的那几滴要多给点时间才落得到地
    float go = t / life + one.x, turn = floor(go), at = (go - turn) * life, fall = .34, len = (.38 + .30 * one.y) * (.7 + .3 * heavy), strong = .55 + .2 * one.x; float3 q = Dice(s0, (uint)turn, 2), q2 = Dice(s0, (uint)turn, 3); bool ring = false; float2 land = 0;
    if (kind < 2)
    {
        float2 cell = floor(q.xy * CELLS); int3 m = int3(cell, 0); float4 p = _DaikokuPos.Load(m); if (p.w <= 0) return o; P = World(p.xyz); float3 S = P; float car = OnCar(cell + .5), rider = OnRide(cell); land = cell;
        if (kind == 0)
        {
            float3 a = SAMPLE_TEXTURE2D_LOD(_DaikokuNormal, sampler_point_clamp, (cell + .5) / CELLS, 0).rgb * 2 - 1; if (a.z < .55) return o; if (P.z < _DaikokuRainMap.SampleLevel(sampler_point_clamp, (P.xy - _DaikokuRainBox.xy) * _DaikokuRainBox.zw, 0).r - .25) return o;
            if (car > .5 || rider > .97) { if ((car > .5 ? OnCar(cell + float2(.5, 7.5)) : OnRide(cell + float2(0, 6))) > .5) return o; if (car > .5) P = World(float3(_DaikokuFoot[0].xy, 1.2)); }      // 落在车上：只有靠上边的那几格是朝天的（车顶、机盖、行李箱盖）
            else ring = _DaikokuAlbedo.Load(m).a > .55;
        }
        else
        {
            float3 G = OnGlass((cell + .5) / CELLS); float deep = dot(P - G, -_DaikokuV.xyz); if (q2.x * 26 > deep) return o; P = G - _DaikokuV.xyz * deep * q2.y; if (P.z < _DaikokuRainMap.SampleLevel(sampler_point_clamp, (P.xy - _DaikokuRainBox.xy) * _DaikokuRainBox.zw, 0).r) return o; strong *= .85;
        }
    }
    else { Drip d = _DaikokuDrips[n - (uint)(_DaikokuRainN.x + _DaikokuRainN.y)]; if (one.y > .25 + .75 * heavy) return o; P = float3(d.p.xy, d.p.w); float high = d.p.z - d.p.w; fall = sqrt(high / 4.9); wind = float3(0, 0, -1); speed = 9.8 * at; len = clamp(speed / 28, .05, .30); strong = .75; float2 uv = Unwrap(P); land = floor(uv * CELLS); if (any(uv < 0) || any(uv > 1)) return o; }
    float2 corner = float2(k == 1 || k == 2 || k == 4, k == 2 || k == 4 || k == 5), lo, size; float3 c = Lit(P + float3(0, 0, .3)); o.more.x = Far(P);
    if (kind == 1 || at < fall)
    {
        float up = kind == 0 ? speed * (fall - at) : kind == 1 ? speed * (life / 2 - at) : max(P.z + 4.9 * (fall * fall - at * at), P.z) - P.z; float3 B = P - wind * up, T = B - wind * len; if (kind == 1) strong *= saturate(min(at, life - at) * 12);
        if (kind == 1) { float floor_ = _DaikokuRainMap.SampleLevel(sampler_point_clamp, (P.xy - _DaikokuRainBox.xy) * _DaikokuRainBox.zw, 0).r; if (B.z < floor_) return o; }
        float2 b = Unwrap(B) * CELLS, e = Unwrap(T) * CELLS; if (kind == 0) { float2 fix = land + .5 - Unwrap(P) * CELLS; b += fix; e += fix; } float tall = max(e.y - b.y, 2), lean_ = (e.x - b.x) / tall; o.at = float4(floor(b) + .5, lean_, tall); lo = float2(floor(min(b.x, e.x)) - 1, floor(b.y)); size = float2(abs(e.x - b.x) + 3, ceil(tall) + 1);
    }
    else
    {
        float step_ = floor((at - fall) * 30); if (kind == 0 && step_ > (ring ? 7 : 3) || kind == 2 && step_ > 3) return o; o.at = float4(land + .5, 0, -1 - step_); lo = land - float2(8, 3); size = float2(17, 8); strong = ring ? .7 * (1 - step_ / 8) : 1 - .2 * step_; o.more.y = ring;
    }
    o.c = float4(c, strong * (.55 + .45 * heavy)); o.h = Clip((lo + corner * size) / CELLS, 0, float4(0, 0, CELLS)); return o;
}
float4 RainFrag(R i) : SV_Target
{
    float2 p = floor(i.h.xy) + .5, d = p - i.at.xy; float a = i.c.a;
    if (i.at.w > 0) { if (d.y < 0 || d.y > i.at.w || abs(d.x - i.at.z * d.y) > .5) discard; a *= 1 - .7 * d.y / i.at.w; }      // 一道雨：下面亮、上面淡
    else if (i.more.y > .5) { float r = 1 + .75 * (-1 - i.at.w), e = length(d * float2(1, 2.6)); if (abs(e - r) > .55) discard; }      // 水纹：越来越大的一圈
    else { float s = -1 - i.at.w; float2 q = abs(d); if (!(s < 1 ? q.x < .6 && d.y > -.6 && d.y < 1.6 : s < 2 ? (q.x < 1.6 && q.x > .6 && d.y > .4 && d.y < 1.6) || (q.x < .6 && q.y < .6) : s < 3 ? q.x < 2.6 && q.x > 1.4 && d.y > .4 && d.y < 1.6 : q.x < 2.6 && q.x > 1.4 && q.y < .6)) discard; }      // 溅：先跳起来，往两边分开，落下
    int3 m = int3(i.h.xy, 0); float4 at = _DaikokuPos.Load(m); if (at.w > 0 && (at.z < -.3 || Far(World(at.xyz)) < i.more.x - .5)) discard; if (_DaikokuFootAt[0].z > 0 && i.more.x > Far(World(float3(_DaikokuFoot[0].xy, .6))) + 1 && OnCar(i.h.xy) > .5) discard;      // 前面有东西挡着；比路面低 30 厘米的只有土层和管子的切面，上面没有雨
    return float4(i.c.rgb * a, a);
}
#endif
