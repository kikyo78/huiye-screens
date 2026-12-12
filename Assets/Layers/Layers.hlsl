// What every flat-layer scene shares. A scene pack with its own shader starts with:  #include "Assets/Layers/Layers.hlsl"
// The program fills in, every frame: _Sun _Day _Lamp _Nixie (how strong each light is), _Out (width, height, pixel cell, palette), _Secs, _Wind, _Exposure,
// _SkyHigh _SkyLow _Glow _WallTop _WallLow _WallMix _WallGain _Spill (plant wall), _Show (the four digits of the time), _Readings (CPU degrees, CPU %, GPU degrees, GPU %),
// every picture of the scene as _Name, and the "values" of its scene.json.
#ifndef HUIYE_LAYERS
#define HUIYE_LAYERS
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
SAMPLER(sampler_linear_clamp); SAMPLER(sampler_point_clamp);
struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
V vert(uint id : SV_VertexID) { V o; o.uv = float2((id << 1) & 2, id & 2); o.h = float4(o.uv * 2 - 1, 0, 1); return o; }   // uv: 0,0 = top left
#define T(t, uv) SAMPLE_TEXTURE2D_LOD(t, sampler_linear_clamp, float2((uv).x, 1 - (uv).y), 0)
#define P(t, uv) SAMPLE_TEXTURE2D_LOD(t, sampler_point_clamp, float2((uv).x, 1 - (uv).y), 0)
float3 _Sun, _Day, _Lamp, _Nixie; float4 _Out;   // width, height, pixel cell (0 = none), limited palette
float _Secs, _Wind, _Exposure; float4 _Show, _Readings; float3 _Spill; TEXTURE3D(_Look); TEXTURE3D(_Palette);
float Bayer(int2 p) { int r = 0; for (int i = 0; i < 3; i++) { int x = (p.x >> i) & 1, y = (p.y >> i) & 1; r |= ((x ^ y) << 1 | y) << (2 * (2 - i)); } return (r + .5) / 64 - .5; }
float2 Cell(float2 uv, out int2 c) { c = floor(uv * _Out.xy / max(_Out.z, 1)); return _Out.z > 0 ? (c + .5) * _Out.z / _Out.xy : uv; }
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
float4 Finish(float3 c, int2 cell)
{
    c = saturate((log2(max(c * exp2(_Exposure), 1e-6)) + 12.5) / 21); c = SAMPLE_TEXTURE3D_LOD(_Look, sampler_linear_clamp, c * 47 / 48 + .5 / 48, 0).rgb;
    if (_Out.w > 0) c = lerp(c, SAMPLE_TEXTURE3D_LOD(_Palette, sampler_point_clamp, saturate(c + Bayer(cell) * .05), 0).rgb, _Out.w); return float4(SRGBToLinear(c), 1);
}
#endif
