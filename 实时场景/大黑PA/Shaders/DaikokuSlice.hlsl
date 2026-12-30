// 车穿过玻璃时的剖面。每台车有一块 4 厘米一格的小体积（08_实时/剖面/体素.py 做的），一格一个材质号：0 外面、1 车里的空气、2 起是实的。
// 切面上每一格先看玻璃那一点落在车里哪一格：实的就是切开的面；是空气就顺着视线往车里走，走到第一样东西为止，所以看得见切面后头的座椅、发动机。只在车碰到玻璃的时候画，一台一个四边形。
#ifndef DAIKOKU_SLICE
#define DAIKOKU_SLICE
StructuredBuffer<uint> _DaikokuSlice;                     // 所有车的体积接在一起，一个 uint 四格，x 走得最快，然后 y、z
float4x4 _DaikokuSliceTo;                                 // 车轴 → (a,b,h)，带缩放
float4 _DaikokuSliceLo, _DaikokuSliceN, _DaikokuSliceTint[2], _DaikokuSliceInk[64], _DaikokuSliceRect;   // 第 0 格的角（米）、一格多大；三个方向几格、从第几个字节起；这台车的车漆、车漆2（第一个的 w：多亮，已经除过曝光）；材质颜色和自己发多少光；画进的图盖住哪块格子
struct S { float4 h : SV_POSITION; sample float2 uv : TEXCOORD0; };
S SliceVert(uint id : SV_VertexID)
{
    float2 lo = 1e9, hi = -1e9; float d = 1e9; [unroll] for (uint k = 0; k < 8; k++) { float3 P = World(mul(_DaikokuSliceTo, float4(_DaikokuSliceLo.xyz + _DaikokuSliceN.xyz * _DaikokuSliceLo.w * float3(k & 1, k >> 1 & 1, k >> 2), 1)).xyz); float2 u = Unwrap(P); lo = min(lo, u); hi = max(hi, u); d = min(d, Far(P)); }
    S o; o.uv = lerp(lo, hi, float2(id == 1 || id == 2 || id == 4, id == 2 || id == 4 || id == 5)); o.h = Clip(o.uv, d, _DaikokuSliceRect); return o;   // 玻璃在所有东西前面，深度给最近的那个角就行
}
uint Cell(int3 c) { int3 n = (int3)_DaikokuSliceN.xyz; if (any(c < 0) || any(c >= n)) return 255; uint i = (uint)_DaikokuSliceN.w + c.x + n.x * (c.y + n.y * c.z); return _DaikokuSlice[i >> 2] >> (i & 3) * 8 & 255; }
float3 Ink(uint k) { return k == 2 ? _DaikokuSliceTint[0].rgb : k == 3 ? _DaikokuSliceTint[1].rgb : _DaikokuSliceInk[min(k, 63)].rgb; }
float4 SliceFrag(S i) : SV_Target
{
    float3 P = OnGlass(i.uv);
    float3x3 M = (float3x3)_DaikokuSliceTo; float3 at = float3(_DaikokuSliceTo._m03, _DaikokuSliceTo._m13, _DaikokuSliceTo._m23), q = float3(dot(P.xy, _DaikokuUa.xy) + _DaikokuUa.z, dot(P.xy, _DaikokuUb.xy) + _DaikokuUb.z, Height(P)) - at, D = -_DaikokuV.xyz; D = float3(dot(D.xy, _DaikokuUa.xy), dot(D.xy, _DaikokuUb.xy), D.z + _DaikokuUa.w * D.y);
    float k2 = dot(M._m00_m10_m20, M._m00_m10_m20), e = 1 / _DaikokuSliceLo.w; float3 g = (mul(q, M) / k2 - _DaikokuSliceLo.xyz) * e, d = mul(D, M) / k2 * e; int3 c = (int3)floor(g); uint k = Cell(c); if (k == 0 || k == 255) discard;
    float far = 0, face = 1; bool cut = k > 1;
    if (!cut)
    {
        d = abs(d) < 1e-4 ? 1e-4 : d; float3 inv = 1 / d, next = (c + step(0, d) - g) * inv, one = abs(inv); int3 go = (int3)sign(d);
        [loop] for (int j = 0; j < 160 && k < 2; j++) { if (next.x < next.y && next.x < next.z) { far = next.x; next.x += one.x; c.x += go.x; face = .66; } else if (next.y < next.z) { far = next.y; next.y += one.y; c.y += go.y; face = .80; } else { far = next.z; next.z += one.z; c.z += go.z; face = 1; } k = Cell(c); }
        if (k == 255) return float4(0, 0, 0, 1);
    }
    float3 col = Ink(k); if (k < 5) col = cut ? lerp(col, 1, .10) * 1.15 : col * .12 + .045;      // 切开的铁皮边总要看得见，黑车也一样；从里面看到的是内饰板，不是车漆
    else if (!cut) col *= .22 + .55 * exp(-far / 1.2); return float4((col * face + Ink(k) * _DaikokuSliceInk[min(k, 63)].a * (cut ? 1 : .6)) * _DaikokuSliceTint[0].w, 1);
}
#endif
