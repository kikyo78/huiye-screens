// The colour curve Blender's pictures went through: view "Standard" with the file's look "Medium High Contrast" and exposure +0.55,
// measured per channel: 4096 values for linear x = 1.5 u², u = 0..1 (0.1 -> 105/255, 0.5 -> 240/255, from 0.57 on white).
#ifndef XMAS_LOOK
#define XMAS_LOOK
Texture2D _XLook;
float Look1(float x) { float u = sqrt(saturate(x / 1.5)) * 4095, i = floor(u); return lerp(_XLook.Load(int3(i, 0, 0)).r, _XLook.Load(int3(min(i + 1, 4095), 0, 0)).r, u - i); }
float3 Look(float3 c) { return float3(Look1(c.r), Look1(c.g), Look1(c.b)); }
#endif
