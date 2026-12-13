// What every flat-layer scene shares. A scene pack with its own shader starts with:  #include "Assets/Layers/Layers.hlsl"
// The program fills in, every frame: _Sun _Day _Lamp _Nixie _Desk (how strong each light is), _Out (width, height, pixel cell, palette), _Secs, _Wind, _Exposure,
// _SkyHigh _SkyLow _Glow _WallTop _WallLow _WallMix _WallGain _Spill (plant wall), _Show (the four digits of the time), _Readings (CPU degrees, CPU %, GPU degrees, GPU %),
// every picture of the scene as _Name, and the "values" of its scene.json.
#ifndef HUIYE_LAYERS
#define HUIYE_LAYERS
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
SAMPLER(sampler_linear_clamp); SAMPLER(sampler_point_clamp); SAMPLER(sampler_linear_mirror);
struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
V vert(uint id : SV_VertexID) { V o; o.uv = float2((id << 1) & 2, id & 2); o.h = float4(o.uv * 2 - 1, 0, 1); return o; }   // uv: 0,0 = top left
#define T(t, uv) SAMPLE_TEXTURE2D_LOD(t, sampler_linear_clamp, float2((uv).x, 1 - (uv).y), 0)
#define P(t, uv) SAMPLE_TEXTURE2D_LOD(t, sampler_point_clamp, float2((uv).x, 1 - (uv).y), 0)
#define TM(t, uv) SAMPLE_TEXTURE2D_LOD(t, sampler_linear_mirror, float2((uv).x, 1 - (uv).y), 0)   // leaves that sway past the edge: mirrored, not smeared
float3 _Sun, _Day, _Lamp, _Nixie, _Desk; float4 _Out;   // _Desk: the K layers (lamps on the desks), 0 when a pack has none;   // width, height, pixel cell (0 = none), limited palette
float _Secs, _Wind, _Exposure; float4 _Show, _Readings; float3 _Spill; TEXTURE3D(_Look); TEXTURE3D(_Palette);
float Bayer(int2 p) { int r = 0; for (int i = 0; i < 3; i++) { int x = (p.x >> i) & 1, y = (p.y >> i) & 1; r |= ((x ^ y) << 1 | y) << (2 * (2 - i)); } return (r + .5) / 64 - .5; }
float4 _Grid; float _Dither;   // _Grid: cells across the picture being drawn (x, y) and the scale from there to the screen (z, w), set by ScenePage; with 1.5 screen pixels to a cell the picture is drawn a cell to a pixel and spread out afterwards (Resources/CellUp.shader). _Dither: grain before the palette
float2 Cell(float2 uv, out int2 c) { if (_Out.z <= 0) { c = floor(uv * _Out.xy); return uv; } c = floor(uv * _Grid.xy); return (c + .5) / _Grid.xy * _Grid.zw; }
// leaves: where this point of the picture was before the wind moved it
float2 Swing(float2 uv, float2 m, float px) { float g = .65 + .35 * sin(_Secs * .5 + uv.x * 3), k = m.y * TWO_PI; return uv - m.x * px * _Wind * g * float2(sin(_Secs * 1.35 + k + uv.y * 5), .35 * sin(_Secs * 1.9 + k * 1.4)) / _Out.xy; }
// the plant wall: light behind frosted glass, brightest along the top edge; _WallMix: 0 = light of the outside, 1 = its own lamp
float3 _SkyHigh, _SkyLow, _Glow, _WallTop, _WallLow; float _WallMix, _WallGain, _WallFall;
float3 WallLight(float h, float z)   // h: height in metres, z: 0 = front, 1 = far end
{
    float y = saturate(h / 3.2), m = y - .5 + .12 * sin(z * 8.8), hot = max(_WallTop.r, max(_WallTop.g, _WallTop.b));
    float3 a = lerp(_SkyLow, _SkyHigh, smoothstep(0, 1, y)) * lerp(.7, 1.15, z) * (1 + .35 * y) + (_SkyHigh * 1.5 + _Glow * .10) * exp(-(3.3 - h) * _WallFall) * .8;
    float3 b = lerp(_WallLow * .34, _WallTop * .60, smoothstep(.05, 1, y)) * lerp(.82, 1.12, z) + lerp(_WallLow, _WallTop, y) * .42 * exp(-m * m * 9) + (_WallTop * 1.3 + hot * .75) * exp(-(3.3 - h) * _WallFall);
    return lerp(a, b, _WallMix) * _WallGain;
}
// leaves behind it (red near, green middle, blue far): the nearer, the darker; a little light is scattered everywhere
float3 Frosted(float3 l, float3 g) { float t = lerp(1, .42, g.b * .9); t = lerp(t, .20, g.g * .93); t = lerp(t, .09, g.r * .95); return l * (t * .97 + .03); }
// ---- the air: dust in the sunlight, steam, fireflies at night. Drawn here, not rendered: only depth.png and sunmap.png (shapes, Blender~/air_maps.py) come from Blender.
// Everything is placed in the room's own metres and seen along the ray from the eye through this pixel of the curved screen, so it stands in the same 3D as the picture.
// _Air: strength of dust, steam, fireflies (0 = none, the default); boxes: xyz corners, w of Lo: dust cell size / number of fireflies, w of Hi: their size in pixels
float4 _Air, _Eye, _ScreenGeo, _ScreenAt, _DepthRange, _DustLo, _DustHi, _FlyLo, _FlyHi, _Steam0, _Steam1, _Steam2, _Steam3; float _Night;
float4 _Haze;   // dust haze in the room, inside the dust box: x how thick (0 = none), y the shafts of the sun or moon in it, z the lamplight in it
float _Rain, _SideRain;   // rain outside, 0..1 (WeatherReadings); shown where a scene asks for it: _Air.w (cooler window), _SideRain (frosted glass of the portrait screen)
TEXTURE2D(_Depth); TEXTURE2D(_Sunmap0); TEXTURE2D(_Sunmap1); TEXTURE2D(_Sunmap2); TEXTURE2D(_Sunmap3);
float4 _SunW;   // how much of each sun set (the sun at four hours, "suns" in scene.json), together 1; a scene with one set: 1, 0, 0, 0
float4 _SunAt0, _SunRight0, _SunUp0, _SunAlong0, _SunRange0, _SunAt1, _SunRight1, _SunUp1, _SunAlong1, _SunRange1, _SunAt2, _SunRight2, _SunUp2, _SunAlong2, _SunRange2, _SunAt3, _SunRight3, _SunUp3, _SunAlong3, _SunRange3;
float4 Hash4(float3 p) { uint3 v = uint3(int3(p) + 4096) * uint3(1664525u, 1013904223u, 2654435769u); v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y; v ^= v >> 16u; uint w = v.x ^ v.y ^ v.z; w = w * 747796405u + 2891336453u; return float4(v & 0xffffu, w & 0xffffu) / 65535.; }
float Far(float4 q, float2 range) { return q.b > .5 ? lerp(range.x, range.y, (q.r * 65280 + q.g * 255) / 65535) : 1e9; }   // 16 bits in red and green; blue 0 = nothing there
float Lit(Texture2D map, float4 at, float4 right, float4 up, float4 along, float4 range, float3 p)   // 1 where the sun of this set reaches p
{
    float3 q = p - at.xyz; float2 uv = float2(dot(q, right.xyz), -dot(q, up.xyz)) / at.w + .5; if (any(uv < 0) || any(uv > 1)) return 1;
    return smoothstep(-.06, -.02, Far(map.SampleLevel(sampler_point_clamp, float2(uv.x, 1 - uv.y), 0), range.xy) - dot(q, along.xyz));
}
float SunLit(float3 p)
{
    float r = 0; [branch] if (_SunW.x > 0) r = _SunW.x * Lit(_Sunmap0, _SunAt0, _SunRight0, _SunUp0, _SunAlong0, _SunRange0, p);
    [branch] if (_SunW.y > 0) r += _SunW.y * Lit(_Sunmap1, _SunAt1, _SunRight1, _SunUp1, _SunAlong1, _SunRange1, p);
    [branch] if (_SunW.z > 0) r += _SunW.z * Lit(_Sunmap2, _SunAt2, _SunRight2, _SunUp2, _SunAlong2, _SunRange2, p);
    [branch] if (_SunW.w > 0) r += _SunW.w * Lit(_Sunmap3, _SunAt3, _SunRight3, _SunUp3, _SunAlong3, _SunRange3, p);
    return r;
}
// a sun layer of several sets: only those with a weight are read
float3 Suns(Texture2D a, Texture2D b, Texture2D c, Texture2D d, float2 uv)
{
    float3 r = 0; [branch] if (_SunW.x > 0) r = T(a, uv).rgb * _SunW.x; [branch] if (_SunW.y > 0) r += T(b, uv).rgb * _SunW.y; [branch] if (_SunW.z > 0) r += T(c, uv).rgb * _SunW.z; [branch] if (_SunW.w > 0) r += T(d, uv).rgb * _SunW.w; return r;
}
float Hz(float f) { return round(f * 500) / 500; }   // _Secs wraps every 1000π s: a frequency that is a multiple of 1/500 goes on without a jump
// leaves behind frosted glass in the wind: a slow sway, a quick flutter, and gusts that come and go; px: about how far, in pixels of the screen
float _Breeze, _Gust;   // the wind outside (ScenePage: from the weather when it is on, times the 墙里植物 slider; .55 when not known) and how gusty, 0..1
float2 Sway(float2 uv, float px, float flutter)
{
    float t = _Secs, g = 1 - _Gust * .65 * (.5 - .5 * sin(t * Hz(.21) + 1.7 * sin(t * Hz(.083))));   // gusts come and go; the gustier, the deeper the lulls
    float2 q = uv * _Out.xy / 300;   // phases change every ~300 screen pixels: leaf clusters move apart, not as one sheet
    float2 a = float2(sin(t * Hz(1.6) + q.y * 1.9 + q.x * 1.3) + .6 * sin(t * Hz(2.7) + q.y * 3.1 - q.x * 2.2), .5 * cos(t * Hz(1.4) + q.x * 2.4 + q.y * 1.1));   // sway, 0.22 to 0.43 Hz
    float2 f = float2(sin(t * Hz(11.3) + q.x * 6.3 + q.y * 4.1), cos(t * Hz(13.8) + q.y * 5.7 - q.x * 3.9)) * .3 * flutter * (1 - .6 * _Rain);   // flutter, about 2 Hz; wet leaves are heavy
    return (a * g + f * g * g) * px * _Breeze / _Out.xy;
}
float Spot(float3 p, float3 e, float3 d, float far, float r, out float t) { float3 q = p - e; t = dot(q, d); return t > far ? 0 : exp(-dot(q - d * t, q - d * t) / (r * r)); }   // a soft dot, hidden behind the room
// haze: the air of the room inside the dust box, thicker the longer a ray goes through it; the sun or moon draws shafts in it, the lamps a warm glow. Layers.shader lays it over the plants (they stand in the room), under the front leaves (they stand out of the screen)
float3 Haze(float2 uv)
{
    if (_Haze.x <= 0) return 0;
    float RAD = _ScreenGeo.x / (3 * PI), X = (uv.x - .5) * _ScreenGeo.x, th = clamp(X / RAD, -PI / 4, PI / 4), e = X - th * RAD, ca = cos(_ScreenGeo.w), sa = sin(_ScreenGeo.w);
    float3 p = float3(RAD * sin(th) + e * .70710678, (.5 - uv.y) * _ScreenGeo.y, RAD * cos(th) - RAD - abs(e) * .70710678);
    float3 w = _ScreenGeo.z * float3(ca * p.x + sa * p.z, p.y, ca * p.z - sa * p.x) + _ScreenAt.xyz, E = _Eye.xyz, D = normalize(w - E), c = 0;
    float far = Far(_Depth.SampleLevel(sampler_point_clamp, float2(uv.x, 1 - uv.y), 0), _DepthRange.xy), T = _Secs;
        float3 lo = _DustLo.xyz, hi = _DustHi.xyz, a = (lo - E) / D, b = (hi - E) / D, n = min(a, b), f = max(a, b); float t0 = max(max(n.x, n.y), n.z), t1 = min(min(min(f.x, f.y), f.z), far);
        if (t0 < t1)
        {
            float len = t1 - t0, j = Bayer(int2(uv * _Out.xy)) + .5, lit = 0;
            [loop] for (int i = 0; i < 6; i++) lit += SunLit(E + D * (t0 + (i + j) / 6 * len));
            float3 mid = E + D * (t0 + .5 * len); float drift = .8 + .2 * sin(mid.x * .7 + T * .05 + 1.3 * sin(mid.z * .5 - T * .03)) * sin(mid.y * .9 + mid.z * .4 + T * .04);   // slow, large swirls
            float thick = (1 - exp(-len * .05 * _Haze.x)) * drift;
            c += thick * (_Sun * float3(1, .6, .27) * lit / 6 * 2 * _Haze.y + (_Lamp + _Desk) * float3(1, .72, .45) * .12 * _Haze.z + _Day * float3(1, .66, .34) * .06);
        }
    return c;
}
float3 Air(float2 uv)
{
    if (!any(_Air.xyz)) return 0;
    float RAD = _ScreenGeo.x / (3 * PI), X = (uv.x - .5) * _ScreenGeo.x, th = clamp(X / RAD, -PI / 4, PI / 4), e = X - th * RAD, ca = cos(_ScreenGeo.w), sa = sin(_ScreenGeo.w);
    float3 p = float3(RAD * sin(th) + e * .70710678, (.5 - uv.y) * _ScreenGeo.y, RAD * cos(th) - RAD - abs(e) * .70710678);
    float3 w = _ScreenGeo.z * float3(ca * p.x + sa * p.z, p.y, ca * p.z - sa * p.x) + _ScreenAt.xyz, E = _Eye.xyz, D = normalize(w - E);
    float far = Far(_Depth.SampleLevel(sampler_point_clamp, float2(uv.x, 1 - uv.y), 0), _DepthRange.xy), px = _ScreenGeo.x * _ScreenGeo.z / _Out.x / length(w - E) * max(_Out.z * .45, 1), T = _Secs, t; float3 c = 0;   // px: one pixel (or about half a pixel block), in metres per metre of distance
    if (_Air.x > 0)   // dust: one mote in most cells of a grid, walked along the ray
    {
        float3 lo = _DustLo.xyz, hi = _DustHi.xyz, g = _DustLo.w, a = (lo - E) / D, b = (hi - E) / D, n = min(a, b), f = max(a, b); float t0 = max(max(n.x, n.y), n.z), t1 = min(min(min(f.x, f.y), f.z), far);
        if (t0 < t1)
        {
            float3 s = sign(D), N = floor((hi - lo) / g + 1e-3), cell = floor((E + D * (t0 + 1e-3) - lo) / g), next = (lo + (cell + max(s, 0)) * g - E) / D, dt = abs(g / D); float dust = 0, near = 0;
            for (int i = 0; i < 48; i++)
            {
                float4 h = Hash4(cell);
                if (h.w < .6 && all(cell >= 0) && all(cell < N))   // whole cells inside the box only: a mote is never cut
                {
                    float3 m = lo + (cell + .25 + .5 * h.xyz) * g + g * .15 * float3(sin(T * .33 + h.x * 40), .8 * sin(T * .2 + h.y * 40) + .2 * sin(T * .6 + h.z * 40), cos(T * .27 + h.z * 40));
                    float k = Spot(m, E, D, far, dot(m - E, D) * px * _DustHi.w, t); if (k > .01) { float sk = k * (.04 + pow(.5 + .5 * sin(T * Hz(.9 + h.x * 1.6) + h.y * 31), 10)) * (.5 + h.z); dust += sk * SunLit(m); near += sk; }   // mostly faint, now and then a glint
                }
                float z = min(min(next.x, next.y), next.z); if (z > t1) break; float3 ax = step(next, z.xxx); cell += ax * s; next += ax * dt;
            }
            c += near * (_Lamp + _Desk) * float3(1, .72, .45) * .35 * _Air.x;   // the lamps light the motes too, also where no sun or moon reaches
            c += dust * _Sun * float3(1, .6, .27) * 1.3 * (1 - .85 * _Night) * _Air.x;   // only a little in the moonlight
        }
    }
    if (_Air.y > 0)   // steam: puffs rising from up to four places, growing and fading
    {
        float4 src[4] = { _Steam0, _Steam1, _Steam2, _Steam3 }; float steam = 0;
        for (int k = 0; k < 4; k++)
        {
            if (src[k].w <= 0) continue; float3 o = src[k].xyz, q = o + float3(.05, .5, 0) - E; float tm = dot(q, D); if (length(q - D * tm) > .75) continue;   // the ray passes far from this plume
            for (int j = 0; j < 14; j++)
            {
                float u = frac(j / 14. + T * (754 / (1000 * PI)) + k * .37), r = (.02 + .02 * frac(j * .618)) * (1 + 2 * u), z;
                float3 m = o + float3(sin(u * 5 + j * 6) * .06 * u + .10 * u + .08 * u * sin(T * .6 + k * 2 + j * .5), u * .95, sin(u * 4 + j * 9) * .05 * u);   // a slow sway that grows with height breaks the column
                steam += Spot(m, E, D, far, r, z) * sin(PI * pow(u, .6)) * src[k].w;
            }
        }
        c += steam * (_Day * float3(1, .66, .34) * 1.9 * .5 + (_Lamp + _Desk) * float3(1, .7, .45) * .2) * .32 * _Air.y;
    }
    if (_Air.z > 0 && _Night > .01 && D.z < 0 && far > (_FlyHi.z - E.z) / D.z + .5)   // fireflies: only at night, only where the ray goes out through the window (_FlyHi.z: the window); depth.png has nothing outside the window, so they fly among the leaves there
    {
        float fly = 0;
        for (int i = 0; i < min((int)_FlyLo.w, 64); i++)
        {
            float4 h = Hash4(float3(i, 7, 3)); float3 m = lerp(_FlyLo.xyz + float3(.7, .4, .4), _FlyHi.xyz - float3(.7, .4, .4), h.xyz) + float3(sin(T * Hz(.21 * (.6 + h.x)) + h.y * 6.3) * .7, sin(T * Hz(.29 * (.6 + h.y)) + h.z * 6.3) * .4, cos(T * Hz(.17 * (.6 + h.z)) + h.x * 6.3) * .4);
            float k = Spot(m, E, D, far, dot(m - E, D) * px * _FlyHi.w * 2.5, t);   // frames and walls hide them; depth.png leaves out what is outside the window   // the halo, 2.5 times the size; the core is its 6.25th power
            fly += (pow(k, 6.25) + .12 * k) * pow(.5 + .5 * sin(T * Hz(.2513 * (4 + floor(h.w * 5))) + h.x * 25), 8);   // short flashes, long dark gaps
        }
        c += fly * float3(1, .8, .25) * _Night * 3.5 * _Air.z * (1 - _Rain * _Air.w);   // they stay in when it rains
    }
    return c;
}
// ---- rain on the window, as on frosted glass: where the ray leaves through the window (its plane: _FlyHi.z, as for the fireflies)
float H1(float2 p) { return Hash4(float3(p, 0)).x; }   // whole numbers in
float Pace(float perSecond) { return round(perSecond * 1000 * PI) / (1000 * PI); }   // _Secs wraps after 1000 pi s: a pace that runs whole steps by then, so nothing jumps
// 1 where the ray from the eye through this point of the screen goes out through the window (its plane: _FlyHi.z); tg: how far to that plane. Only scenes with a depth map (_DepthRange) have windows here
float Window(float2 uv, out float tg)
{
    tg = 0; if (_DepthRange.y <= 0) return 0;
    float RAD = _ScreenGeo.x / (3 * PI), X = (uv.x - .5) * _ScreenGeo.x, th = clamp(X / RAD, -PI / 4, PI / 4), e = X - th * RAD, ca = cos(_ScreenGeo.w), sa = sin(_ScreenGeo.w);
    float3 p3 = float3(RAD * sin(th) + e * .70710678, (.5 - uv.y) * _ScreenGeo.y, RAD * cos(th) - RAD - abs(e) * .70710678);
    float3 w = _ScreenGeo.z * float3(ca * p3.x + sa * p3.z, p3.y, ca * p3.z - sa * p3.x) + _ScreenAt.xyz, E = _Eye.xyz, D = normalize(w - E);
    if (D.z > -.02) return 0; tg = (_FlyHi.z - E.z) / D.z; return tg > 0 && Far(_Depth.SampleLevel(sampler_point_clamp, float2(uv.x, 1 - uv.y), 0), _DepthRange.xy) > tg + .5 ? 1 : 0;
}
// on the window (call where Window() is 1): returns how wet (0: dry). push: where to look instead (uv), the drops bend the view; frost: how far the wet glass spreads the view (uv); glint: light caught by the drops
float WetGlass(float2 uv, out float2 push, out float2 frost, out float glint)
{
    push = 0; frost = 0; glint = 0; float wet = _Rain * _Air.w; if (wet <= .001) return 0;
    float2 p = float2(uv.x, 1 - uv.y) * _Out.xy / 1080 * 1.6, bend = 0;   // the drops of the rain filter (Flat.shader pass 5), a little smaller
    for (int n = 0; n < 2; n++)
    {
        float g = n ? 9 : 5; float2 q = p * g; q.x += n * 3.7; float col = floor(q.x), sp = Pace(.25 + .5 * H1(float2(col, n))), N = max(1, round(sp * 1000 * PI)); q.y = q.y * .35 + _Secs * sp + H1(float2(col, 7)) * 9;
        float2 id = float2(col, floor(q.y) - N * floor(floor(q.y) / N)), f = float2(frac(q.x) - .5 - (H1(id) - .5) * .5, (frac(q.y) - .5) / .35); float d = length(f * float2(1, .8)), r = .10 + .12 * H1(id + 3);   // id: the rows repeat when _Secs wraps, so the drops stay the same
        float m = smoothstep(r, r * .4, d) * step(.6 - .25 * wet, H1(id + 9)); bend += f * m; glint += m * smoothstep(.1, -.1, f.y) * .12;
    }
    push = float2(-bend.x, bend.y) * (108 * wet) / _Out.xy; frost = (4 + 10 * wet) / _Out.xy; glint *= wet; return wet;   // push: the same in x and y
}
float4 Finish(float3 c, int2 cell)
{
    c = saturate((log2(max(c * exp2(_Exposure), 1e-6)) + 12.5) / 21); c = SAMPLE_TEXTURE3D_LOD(_Look, sampler_linear_clamp, c * 47 / 48 + .5 / 48, 0).rgb;
    if (_Out.w > 0) c = lerp(c, SAMPLE_TEXTURE3D_LOD(_Palette, sampler_point_clamp, saturate(c + Bayer(cell) * _Dither), 0).rgb, _Out.w); return float4(SRGBToLinear(c), 1);
}
#endif
