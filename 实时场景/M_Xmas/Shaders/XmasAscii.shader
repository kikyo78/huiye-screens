// The eye's pictures -> the 2240 x 1080 of the curved screen -> look R4 ("荧光雾夜 + 暖窗 + 草莓红"): phosphor-green letters in 8 x 18 cells
// on a dark teal night, fog before the letters, per-class letter colours, glow after the letters, vignette and grain.
// Step for step the look worked out on Blender's pictures first; the check run (Blender's pictures and passes in) must equal that reference.
// Every pass draws one triangle over its target; i.uv is the target's own (0, 0 bottom left); x, y below count pixels from the top left.
// Colours are 0..255 until the last line of pass 3. Passes (XmasView.Draw order):
//   0 colour -> mapC   1 normals -> mapN   4 / 7 / 9 ids and fog -> mapX (live MSAA ids / check files / live ids without MSAA)
//   2 cells -> cells, cells2, cells3   5 prefilter -> D1, A1, W1   6 downsample (one level per draw)   8 warm field   3 composite -> Screen
Shader "Xmas3D/Ascii"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
    #include "XmasLook.hlsl"
    SamplerState sampler_PointClamp, sampler_LinearClamp;
    Texture2D _UV, _EyeC, _EyeN, _EyeD, _MapC, _MapN, _MapX, _Cells, _Cells2, _Cells3, _Field, _Glyphs, _GlyphsBlur, _Grain, _MistNoise, _CheckId, _CheckDH, _EyeX1, _XSrc;
    Texture2D _D1, _D2, _D3, _D4, _D5, _D6, _D7, _D8, _A1, _A2, _A3, _A4, _A5, _A6, _W1, _W2, _W3, _W4, _W5, _W6;
    float4 _EyeC_TexelSize, _EyeN_TexelSize, _XSize, _MistOff, _Twinkle;
    float4x4 _XEyeInvVP, _XToB; float4 _XEyePos, _XWorldPos, _XAxis, _XDip, _XDipA;   // live only: the mist dip in front of the tower's foot (XmasView.mistDip)   // _XSize: the id picture (eyeX or the check files); _MistOff: noise texels; _Twinkle: (amplitude, period s, phase of the clock 0..1, 0)
    float _Check, _Show, _GlowBreath, _StarBreath, _RedBreath, _Flame;   // _Flame: the fires' flicker on the warm glow (1 in check)
    float4 _XMeteor, _XMeteor2, _XSpark, _XSpark2, _XGlint, _XGlintDip;   // live only, all zero in check (XmasView.Effects): shooting star head px + flight (screen y down) / (tail cells, brightness); sparkles centre px + ring half axes px / (count, clock, ring out); glints (chance per cell and slot, slot, slot frac, ice Unity y) / iceDip
    float4 _XSteamP2, _XSteamBox2;   // a second plume (the roast), as _XSteamP / _XSteamBox
    float4 _XSteamP, _XSteamS, _XSteamR, _XSteamBox; float _XSteamT;   // live only (XmasView.Steam): plume foot (Unity world, w = amount; 0 off), shape (r0 m, height m, rise m/s, sway m), the eye's right, the plume's box in eye UV (V from the top), the puffs' clock
    #if defined(XFLAT)
    float4 _XScr, _XGrid, _XMist; Texture2D _XSnowCells;   // the side screen (camera C, XmasView): (W, H), (cols, rows, y0), mist noise texels per eye UV, sky snow per cell (RG8, rows bottom-first)
    #define XSW ((int)_XScr.x)
    #define XSH ((int)_XScr.y)
    #define XNC ((int)_XGrid.x)
    #define XNR ((int)_XGrid.y)
    #define XY0 ((int)_XGrid.z)
    #else
    #define XSW 2240
    #define XSH 1080
    #define XNC 280
    #define XNR 60
    #define XY0 0
    #endif
    static const float3 BG = float3(20, 33, 33);   // #142121
    static const float3 TOP[14] = { float3(64, 176, 134), float3(0, 0, 0), float3(0, 0, 0), float3(0, 0, 0), float3(84, 180, 122), float3(100, 198, 174), float3(88, 188, 148),
                                    float3(60, 186, 112), float3(98, 200, 168), float3(80, 190, 158), float3(116, 194, 104), float3(104, 198, 170), float3(54, 150, 124), float3(76, 176, 124) };   // plain letter colours by kind
    static const float3 PAL[19] = { float3(0, 0, 0), float3(1, 1, 1), float3(1, .9, 0), float3(1, .1, .1), float3(.72, .48, 0), float3(.5, 1, 1), float3(.13, .31, 1), float3(0, .69, .19), float3(.85, .9, 1),
                                    float3(0, .4, .6), float3(.8, .5, .3), float3(1, .5, .8), float3(.2, .2, .45), float3(.45, .45, .2), float3(.6, .7, 1), float3(1, .6, .2), float3(1, .8, .3), float3(.3, .3, .5), float3(1, .2, 1) };   // show 4 (18 falling snow: magenta)
    static const float DXS[5] = { -128, -64, 0, 64, 128 };
    struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
    V vert(uint id : SV_VertexID) { V o; float2 c = float2((id << 1) & 2, id & 2) * 2 - 1; o.h = float4(c, 0, 1); o.uv = float2(c.x * .5 + .5, .5 - c.y * .5); return o; }
    float4 At(Texture2D t, float2 size, int x, int y) { return t.SampleLevel(sampler_PointClamp, float2(x + .5, size.y - y - .5) / size, 0); }   // the texel x, y from the top
    float4 Ld(Texture2D t, int2 s, int x, int y) { return t.Load(int3(x, s.y - 1 - y, 0)); }                                                   // the same texel, by index
    float4 Bil(Texture2D t, int2 s, float2 q)   // exact bilinear, clamped; q in texels from the top left, texel centres at integers
    {
        float2 f0 = floor(q), f = q - f0; int2 a = clamp(int2(f0), 0, s - 1), b = clamp(int2(f0) + 1, 0, s - 1);
        return (Ld(t, s, a.x, a.y) * (1 - f.x) + Ld(t, s, b.x, a.y) * f.x) * (1 - f.y) + (Ld(t, s, a.x, b.y) * (1 - f.x) + Ld(t, s, b.x, b.y) * f.x) * f.y;
    }
    int Mir(int i, int n) { int m = 2 * n; i = ((i % m) + m) % m; return i >= n ? m - 1 - i : i; }   // the GPU's MIRROR addressing on texel indices
    float4 BilM(Texture2D t, int2 s, float2 q)
    {
        float2 f0 = floor(q), f = q - f0; int2 a = int2(f0); int ax = Mir(a.x, s.x), bx = Mir(a.x + 1, s.x), ay = Mir(a.y, s.y), by = Mir(a.y + 1, s.y);
        return (Ld(t, s, ax, ay) * (1 - f.x) + Ld(t, s, bx, ay) * f.x) * (1 - f.y) + (Ld(t, s, ax, by) * (1 - f.x) + Ld(t, s, bx, by) * f.x) * f.y;
    }
    float4 Tent(Texture2D t, float2 uv)   // a glow level up to the screen: the mean of 4 hardware bilinear taps half a level texel around the pixel
    {
        uint w, h; t.GetDimensions(w, h); float2 o = .5 / float2(w, h);
        return (t.SampleLevel(sampler_LinearClamp, uv + float2(-o.x, -o.y), 0) + t.SampleLevel(sampler_LinearClamp, uv + float2(o.x, -o.y), 0)
              + t.SampleLevel(sampler_LinearClamp, uv + float2(-o.x, o.y), 0) + t.SampleLevel(sampler_LinearClamp, uv + float2(o.x, o.y), 0)) * .25;
    }
    float Lum(float3 c) { return (c.r * .2126 + c.g * .7152) + c.b * .0722; }
    uint XPcg(uint u) { uint s = u * 747796405u + 2891336453u; uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u; return (w >> 22u) ^ w; }
    float Shoulder(float v) { return v > 190 ? 190 + 65 * (1 - exp(-(v - 190) / 65)) : v; }
    float4 Tap(Texture2D t, float4 ts, int2 p) { p = clamp(p, 0, int2(ts.zw) - 1); return At(t, ts.zw, p.x, p.y); }
    float3 Colour(int2 p) { float3 c = Tap(_EyeC, _EyeC_TexelSize, p).rgb; return _Check > 0 ? c : Look(max(c, 0)); }   // as Blender saved eye.png
    float4 Shape(int2 p) { return _Check > 0 ? float4(Tap(_EyeN, _EyeN_TexelSize, p).rgb, Tap(_EyeD, _EyeN_TexelSize, p).r) : Tap(_EyeN, _EyeN_TexelSize, p); }
    #if defined(XFLAT)
    float2 Where(V i) { int2 p = int2(i.uv * float2(XSW, XSH)); return float2(p.x + .5, XSH - p.y - .5) / float2(XSW, XSH); }   // the side: the screen is the eye's picture 1:1 (U, V from the top)
    #else
    float2 Where(V i) { int2 p = int2(i.uv * float2(2240, 1080)); return _UV.SampleLevel(sampler_PointClamp, (p + .5) / float2(2240, 1080), 0).rg; }   // U, V of the eye's picture, V from the top (full-screen passes only)
    #endif
    float2 Corner(float2 uv, out float2 f) { float2 q = uv * _EyeC_TexelSize.zw - .5, p = floor(q); f = q - p; return p; }   // to_screen: bilinear, edges clamped
    float4 MC(int x, int y) { return At(_MapC, float2(XSW, XSH), x, y); }
    float4 MN(int x, int y) { return At(_MapN, float2(XSW, XSH), x, y); }
    float4 MX(int x, int y) { return At(_MapX, float2(XSW, XSH), x, y); }
    float4 CE(int ci, int cj) { return At(_Cells, float2(XNC, XNR), ci, cj); }
    float4 C2(int ci, int cj) { return At(_Cells2, float2(XNC, XNR), ci, cj); }
    #if defined(XFLAT)
    float2 EyeAt(int x, int y) { return float2(x + .5, y + .5) / float2(XSW, XSH); }   // the side: 1:1
    int Row(int y) { return y < XY0 ? -1 : (y - XY0) / 18; }   // the cell row of screen pixel y (-1 or XNR and more: the margins)
    float4 CEp(int x, int y) { int r = Row(y); return r >= 0 && r < XNR ? CE(x >> 3, r) : float4(0, 0, 0, -1); }   // the cell under screen pixel x, y; no letter in the margins
    float4 C2p(int x, int y) { int r = Row(y); return r >= 0 && r < XNR ? C2(x >> 3, r) : float4(0, 0, 0, 0); }
    int2 Dim(Texture2D t) { uint w, h; t.GetDimensions(w, h); return int2(w, h); }
    #define XS4 Dim(_W4)
    #define XS5 Dim(_W5)
    #define XS6 Dim(_W6)
    #else
    float2 EyeAt(int x, int y) { return At(_UV, float2(XSW, XSH), x, y).rg; }   // the eye picture's (U, V from the top) at screen pixel x, y
    #define XS4 int2(140, 68)
    #define XS5 int2(70, 34)
    #define XS6 int2(35, 17)
    #endif
    float S(float4 q) { return q.a * 8 + dot(q.rgb * 2 - 1, float3(.3, .6, .75)) * .5; }   // the field the outline's direction is taken from
    // mapX.r = id + .5 light phase, or id + 32 + .5 random where a falling flake is in front (live only): the surface's id stays readable under the flake
    bool XF(float r) { return r > 24; }
    int XId(float r) { if (r < 0) return (int)(-r) - 1; int i = (int)r; return i >= 32 ? i - 32 : i; }   // r < 0: steam in front (live passes 4/9), the surface's id under it
    bool XSteam(float r) { return r < 0; }
    float XSteamD(float r) { return 2 * frac(-r); }   // steam density 0..1
    int St(int x, int y) { return x >= 0 && x < XSW && y >= 0 && y < XSH && XId(MX(x, y).r) == 2 ? 1 : 0; }   // a star pixel (no snow letter right next to the star)
    int Fl(int x, int y) { return x >= 0 && x < XSW && y >= 0 && y < XSH && XF(MX(x, y).r) ? 1 : 0; }   // a falling flake's pixel (pass 2)
    #if defined(XFLAT)
    float Glyph(Texture2D t, int g, int x, int y) { return g >= 0 ? At(t, float2(160, 18), g * 8 + (x & 7), (y - XY0) % 18).r : 0; }   // the side: the grid starts at y0
    #else
    float Glyph(Texture2D t, int g, int x, int y) { return g >= 0 ? At(t, float2(160, 18), g * 8 + (x & 7), y % 18).r : 0; }   // coverage of letter g at screen pixel x, y
    #endif
    // pass 4's rule: the screen pixel's look id, fog = 1 - (1 - mist)(1 - haze); mist: low banks by height on lake and snow, haze: far by distance
    float4 IdFog(float2 e, float id, float dist, float height, float ph, int x, int y)   // ph: eyeX.a = the light phase 0..1, or 2 + a flake's random
    {
        bool flk = ph >= 2; float rnd = saturate(ph - 2); bool tw = !flk && ph > .01, gar = tw && ph >= 1; float lp = saturate((frac(ph) - .02) / .96);
        float lumC = Lum(MC(x, y).rgb);
        if (id == 14 || id == 17) id = lumC > .008 ? 14 : 0;   // the halo disc is the moon where it is bright enough, else sky
        float drawn = dist > 0 ? 1 : 0;
        if (_Show > 5.5 && _Show < 6.5) return float4(id, height, drawn > 0 ? dist - 60 : 0, 0);   // show 6: height and distance instead of the fog
        #if defined(XFLAT)
        float n = smoothstep(.22, .80, BilM(_MistNoise, int2(2240, 1080), float2(e.x * _XMist.x + _MistOff.x, e.y * _XMist.y + _MistOff.y)).r);   // the side: the cooler's grain per metre (XmasView.mistScale); 2240 x 1080 is the noise's own size
        #else
        float n = smoothstep(.22, .80, BilM(_MistNoise, int2(2240, 1080), float2(e.x * 2239 + _MistOff.x, e.y * 1079 + _MistOff.y)).r);
        #endif
        float mh = smoothstep(.03, .10, height) * exp(-max(height - .14, 0) / .20);
        float mp = .6 + .4 * smoothstep(70.5, 74.5, dist);
        float mist = .80 * mh * mp * (.10 + .90 * n) * drawn;
        if (_XDip.x > 0 && drawn > 0 && _Check < .5)   // live only: less mist on the ice right in front of the tower's foot (Blender's darker band there; ring r0..r1 round the axis, angles a0..a1 from the view)
        {
            float2 nd = float2(e.x * 2 - 1, 1 - e.y * 2); float4 pn = mul(_XEyeInvVP, float4(nd, -1, 1)), pf = mul(_XEyeInvVP, float4(nd, 1, 1));
            float3 wp = _XEyePos.xyz + normalize(pf.xyz / pf.w - pn.xyz / pn.w) * dist, b = mul((float3x3)_XToB, wp - _XWorldPos.xyz);
            float2 rel = b.xy - _XAxis.xy; float rr = length(rel), phi = degrees(atan2(rel.y, rel.x) - _XAxis.z); phi -= 360 * floor((phi + 180) / 360);
            float wR = (1 - smoothstep(_XDip.y, _XDip.z, rr)) * smoothstep(_XDip.y - .15, _XDip.y, rr), wA = smoothstep(_XDipA.x, _XDipA.x + _XDipA.z, phi) * (1 - smoothstep(_XDipA.y - _XDipA.z, _XDipA.y, phi));
            float wH = smoothstep(9, 16, phi) * (1 - smoothstep(29, 36, phi));   // the ice highlight's arc keeps more of its mist
            mist *= 1 - _XDip.x * wR * wA * (1 - _XDipA.w * wH);
        }
        float haze = .62 * smoothstep(74.6, 78.0, dist) * drawn;
        float keep = (id == 1 || id == 2 || id == 3 || id == 15 || id == 16 || id == 19) ? .35 : ((id == 11 || id == 20) ? .5 : 1);
        float mm = (id == 1 || id == 2 || id == 5 || id == 6 || id == 10 || id == 15) ? 0 : 1;
        mist *= keep * mm; haze *= keep;
        float fog = 1 - (1 - mist) * (1 - haze);
        return float4(id + (flk ? 32 + .5 * rnd : tw ? (gar ? .52 : .02) + .46 * lp : 0), fog, mist, haze);   // frac(r): 0 steady, .02.. fir bulb, .52.. garland (phase in .46)   // RGBAHalf; readers take XId(r) as the id, 2 frac(r) as the light phase or the flake's random
    }
    float SHash(float i) { i -= 256 * floor(i / 256); return XPcg((uint)i + 7919u) / 4294967296.0; }   // lattice hash, period 256
    float SNoise(float v) { float i = floor(v), f = v - i; f = f * f * (3 - 2 * f); return lerp(SHash(i), SHash(i + 1), f); }
    float SteamOne(float2 e, float dist, float4 P, float4 B, float seed)   // one plume's density at this pixel (eye UV e); 0 outside it or behind a surface
    {
        if (P.w <= 0 || any(e < B.xy) || any(e > B.zw)) return 0;
        float2 nd = float2(e.x * 2 - 1, 1 - e.y * 2); float4 pn = mul(_XEyeInvVP, float4(nd, -1, 1)), pf = mul(_XEyeInvVP, float4(nd, 1, 1));
        float3 d = normalize(pf.xyz / pf.w - pn.xyz / pn.w), o = _XEyePos.xyz - P.xyz;
        float t = -dot(o.xz, d.xz) / max(dot(d.xz, d.xz), 1e-6); float3 q = o + d * t;   // the ray's point nearest the plume's upright axis
        float u = q.y / _XSteamS.y; if (u < 0 || u > 1 || (dist > 0 && dist < t)) return 0;
        float w = dot(q.xz, normalize(_XSteamR.xz)), cx = _XSteamS.w * u * (SNoise(u * 2 - _XSteamT + 57 + seed) * 2 - 1), r = _XSteamS.x * (1 + 1.8 * u);
        float core = 1 - smoothstep(.35 * r, r, abs(w - cx)), puffs = smoothstep(.30, .70, SNoise(u * 4.5 - _XSteamT + seed)), fade = smoothstep(0, .12, u) * pow(1 - u, 1.4);
        return saturate(core * puffs * fade * P.w * 1.6);
    }
    float Steam(float2 e, float dist) { return max(SteamOne(e, dist, _XSteamP, _XSteamBox, 0), SteamOne(e, dist, _XSteamP2, _XSteamBox2, 31)); }   // the soup pot, the roast
    float4 SteamMark(float4 o, float2 e, float dist)   // plain surfaces only: not lights 1/15, star 2, moon 14, nose 19, nor a flake (r >= 24)
    {
        int id = (int)o.r; if (o.r >= 24 || id == 1 || id == 2 || id == 14 || id == 19) return o;   // the rooms' warm lights (15) may be veiled: the soup pot stands in the stove's fire
        float s = Steam(e, dist); if (s > .02) o.r = -(id + 1 + .5 * min(s, .998)); return o;
    }
    ENDHLSL

    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass   // 0: the colour on the screen (unfogged)
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float4 frag(V i) : SV_Target
            {
                float2 f, p = Corner(Where(i), f);
                return float4((Colour(p) * (1 - f.x) + Colour(p + int2(1, 0)) * f.x) * (1 - f.y) + (Colour(p + int2(0, 1)) * (1 - f.x) + Colour(p + int2(1, 1)) * f.x) * f.y, 1);
            }
            ENDHLSL
        }
        Pass   // 1: normals and distance on the screen
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float4 frag(V i) : SV_Target
            {
                float2 uv = Where(i), q = uv * _EyeN_TexelSize.zw - .5, p = floor(q), f = q - p;
                return (Shape(p) * (1 - f.x) + Shape(p + int2(1, 0)) * f.x) * (1 - f.y) + (Shape(p + int2(0, 1)) * (1 - f.x) + Shape(p + int2(1, 1)) * f.x) * f.y;
            }
            ENDHLSL
        }
        Pass   // 2: one texel per cell (280 x 60): cells = (colour, letter; -1 none), cells2 = (kind K, light glow gD, star glow emis, red source), cells3 = room share
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            struct CellOut { float4 c : SV_Target0; float4 c2 : SV_Target1; float c3 : SV_Target2; };
            CellOut frag(V i)
            {
                #if defined(XFLAT)
                int2 c = int2(i.uv * float2(XNC, XNR)); int ci = c.x, cj = XNR - 1 - c.y;
                #else
                int2 c = int2(i.uv * float2(280, 60)); int ci = c.x, cj = 59 - c.y;
                #endif
                float L = 0, E = 0, Fs = 0, xx = 0, yy = 0, xy = 0, ws = 0, wl = -1, fq = 0, fr = 0; int n3 = 0, nroom = 0, nf = 0, nNose = 0, nSk = 0, nStar = 0, ns = 0; float sd = 0;
                float acc[17]; [unroll] for (int k0 = 0; k0 < 17; k0++) acc[k0] = 0;
                [loop] for (int ly = 0; ly < 18; ly++)
                    [loop] for (int lx = 0; lx < 8; lx++)
                    {
                        #if defined(XFLAT)
                        int x = ci * 8 + lx, y = cj * 18 + ly + XY0;
                        #else
                        int x = ci * 8 + lx, y = cj * 18 + ly;
                        #endif
                        float4 X = MX(x, y); float fog = X.g; float3 fc = MC(x, y).rgb * (1 - fog) + .19 * fog; float lf = Lum(fc);   // letters are picked from the fogged picture
                        L += lf; Fs += fog;
                        if (XSteam(X.r)) { ns++; sd += XSteamD(X.r); }   // steam in front (live only); the surface under it still votes
                        bool flake = XF(X.r); if (flake) { nf++; fr = 2 * frac(X.r); }   // falling snow (live only): counted; the surface under it still votes
                        int kx = XId(X.r); nNose += kx == 19 ? 1 : 0; nSk += kx == 20 ? 1 : 0;   // run-time ids (live only): the nose, the skaters
                        nStar += kx == 2 ? 1 : 0;   // star pixels: a sparkle or a shooting star never takes such a cell
                        #if defined(XFLAT)
                        float4 l = MN(x - 1, y), r = MN(x + 1, y), u = MN(x, y - 1), d = MN(x, y + 1); bool ix = x > 0 && x < XSW - 1, iy = y > 0 && y < XSH - 1;   // sob(): 0 on the border
                        #else
                        float4 l = MN(x - 1, y), r = MN(x + 1, y), u = MN(x, y - 1), d = MN(x, y + 1); bool ix = x > 0 && x < 2239, iy = y > 0 && y < 1079;   // sob(): 0 on the border
                        #endif
                        float3 nx = ix ? (r.rgb * 2 - 1) - (l.rgb * 2 - 1) : 0, ny = iy ? (d.rgb * 2 - 1) - (u.rgb * 2 - 1) : 0; float dx = ix ? r.a - l.a : 0, dy = iy ? d.a - u.a : 0;
                        if (sqrt(dot(nx, nx) + dot(ny, ny)) * (1 - fog) > .35 || sqrt(dx * dx + dy * dy) * (1 - fog) > .006)   // outlines fade in the fog
                        { float sx = ix ? S(r) - S(l) : 0, sy = iy ? S(d) - S(u) : 0; E += 1; xx += sx * sx; yy += sy * sy; xy += sx * sy; }
                        if ((lx & 1) == 1 && ly % 3 == 1)   // the 24 id samples: x in 1 3 5 7, y in 1 4 7 10 13 16, weighted by brightness
                        {
                            int k = clamp(kx == 19 ? 3 : kx == 20 ? 11 : kx, 0, 16); float w = lf + .02;
                            [unroll] for (int kk = 0; kk < 17; kk++) acc[kk] += kk == k ? w : 0;
                            ws += w; n3 += k == 3 ? 1 : 0; nroom += (k == 5 || k == 10) ? 1 : 0;
                            if ((k == 1 || k == 15) && w > wl && !flake) { wl = w; fq = frac(X.r); }   // the brightest bulb's phase, for the twinkle
                        }
                    }
                L /= 144; E /= 144; float Fc = Fs / 144; xx /= 144; yy /= 144; xy /= 144;
                float sh[17]; [unroll] for (int k1 = 0; k1 < 17; k1++) sh[k1] = acc[k1] / ws;
                // the letter: brightness ramp, or an outline letter where the cell is mostly outline
                float t = pow(saturate((L - .1) / (.85 - .1)), 1.15); int g = t < .04 ? -1 : min(15, (int)(t * 16));
                if (E > .16)
                {
                    float a = xy == 0 && xx == yy ? 0 : degrees(.5 * atan2(2 * xy, xx - yy)); a -= 180 * floor(a / 180);   // the way the shape changes across; the outline runs at right angles to it
                    g = a < 22 || a > 158 ? 16 : a > 68 && a < 112 ? 17 : a < 90 ? 18 : 19; t = max(t, .55);   // 16..19: the letters | - / and the back slash
                }
                // the kind: the plain class with the largest share (ties keep the lower id), then each later rule wins
                int K = 0; float best = sh[0];
                if (sh[4] > best) { K = 4; best = sh[4]; }
                [unroll] for (int pk = 6; pk <= 13; pk++) if (sh[pk] > best) { K = pk; best = sh[pk]; }
                if (sh[5] >= .25) K = 5;
                if (sh[16] >= .17) K = 16;
                if (sh[3] >= .17 || n3 >= 5) K = 3;
                if (sh[1] + sh[15] >= .13) K = sh[15] > sh[1] ? 15 : 1;
                if (sh[2] >= .08) K = 2;
                if (sh[14] > 0 && sh[0] + sh[14] >= .999) K = 14;
                if (K == 14)   // the moon: no letter in its core, sparse hashed dots outside
                {
                    #if defined(XFLAT)
                    uint idx = (uint)(cj * XNC + ci); float h1 = float(XPcg(idx)) / 4294967296.0, h2 = float(XPcg(idx + (uint)(XNC * XNR))) / 4294967296.0;
                    #else
                    uint idx = (uint)(cj * 280 + ci); float h1 = float(XPcg(idx)) / 4294967296.0, h2 = float(XPcg(idx + 16800u)) / 4294967296.0;
                    #endif
                    bool dt = L < .151 && h1 < .50 * smoothstep(.008, .13, L);
                    g = dt ? (h2 < .85 * smoothstep(.05, .15, L) ? 2 : 1) : -1;
                }
                // the nose and the skaters (live only, by material / object): the nose strawberry red at full; a skater a bold mint-white figure, its red at a lower bar
                bool isNose = nNose >= 6;
                if (!isNose && nSk >= 18 && K != 2) { if (sh[3] >= .25) K = 3; else { K = 20; t = max(t, .85); if (g < 16) g = max(g, (int)(t * 16)); } }
                if (isNose) { K = 19; t = 1; g = nNose >= 40 ? 15 : 11; }
                // the colour
                float s = saturate(t), ramp = .70 + .30 * pow(s, .6); float3 col;
                if (K == 1) col = float3(120, 236, 190) + (float3(185, 255, 233) - float3(120, 236, 190)) * saturate(s * 1.3);
                else if (K == 15) col = float3(255, 182, 76) + (float3(255, 236, 190) - float3(255, 182, 76)) * saturate(s * 1.3);
                else if (K == 14) col = float3(56, 150, 120) + (float3(165, 245, 218) - float3(56, 150, 120)) * smoothstep(.01, .15, L);
                else if (K == 2) col = float3(245, 184, 72) + (float3(255, 232, 168) - float3(245, 184, 72)) * smoothstep(.5, 1, s);
                else if (K == 3) col = float3(240, 48, 56) + (float3(255, 70, 70) - float3(240, 48, 56)) * s;
                else if (K == 16) col = float3(240, 186, 76) * (.70 + .30 * s);
                else if (K == 19) col = float3(255, 64, 64);
                else if (K == 20) col = float3(161, 247, 214) + (float3(168, 254, 221) - float3(161, 247, 214)) * s;
                else col = TOP[K] * ramp;
                bool fill = K == 3 && g >= 0 && g < 16; float RF = fill ? .70 + .30 * s : 1;   // red fill letters: dimmer, half towards rose
                if (fill) { col = col * RF; col = col * .5 + float3(232, 190, 178) * RF * .5; }
                float fw = Fc * ((K == 3 || K == 19) ? .05 : (K == 1 || K == 2 || K == 14 || K == 15 || K == 16 || K == 20) ? .25 : .80);   // the fog tints the letters too
                col = col * (1 - fw) + float3(110, 176, 156) * (.5 + .5 * s) * fw;
                float Y = Lum(col) / 255;
                float gD = K == 1 ? smoothstep(.76, .84, Y) * 1.0 : K == 15 ? smoothstep(.66, .76, Y) * 3.0 * _Flame : 0;
                #if defined(XFLAT)
                float emis = K == 2 ? 2.5 * _XScr.z * smoothstep(.66, .88, Y) : 0;   // the side: sideStar also tames the star letters' own bloom (its star is 1.6x larger)
                #else
                float emis = K == 2 ? 2.5 * smoothstep(.66, .88, Y) : 0;
                #endif
                float redSrc = K == 3 ? RF : K == 19 ? 1.6 : 0;   // the nose: about a cell of red glow
                if ((K == 1 || K == 15) && _Twinkle.x > 0 && fq > .01)   // live only: the fir bulbs each by its own phase, the garland's packets climbing; other lights steady
                {
                    bool gar = fq > .51; float lp = (fq - (gar ? .52 : .02)) / .46;
                    float u = .5 + .5 * sin(6.2831853 * ((gar ? _Twinkle.w : _Twinkle.z) + lp)), on = smoothstep(.55, .92, u), dim = gar ? _Twinkle.y : _Twinkle.x, f = dim + (1 - dim) * on;
                    col *= f; gD *= f; if (dim < .98 && on > .6 && g >= 0) g = on > .9 ? 15 : 11;   // below the shoulder at rest; a lit bulb is o, at its peak @
                }
                bool skyC = K == 0 && E <= .16 && g < 4 && nStar == 0;    // plain night sky: no outline, at most . : , ; no star pixel (shooting star, sparkles)
                bool iceC = K == 9 && nSk == 0 && nNose == 0 && g < 16;   // bare ice: no skater, no nose, no outline letter (glints)
                int nst = 0;
                #if defined(XFLAT)
                float2 sk = round(_XSnowCells.Load(int3(ci, XNR - 1 - cj, 0)).rg * 255);   // r: 16ths of the box's flakes this cell gives up (16 sky band, 17 beside a reading); g: 1 + a sky flake's level, 0 none
                if (nf >= 2 || sk.y > 0)   // one flake lights one cell (a sky flake: only nst counts here)
                #else
                if (nf >= 2)   // one flake lights one cell: the cell holding most of it (its part beside each border against the neighbour's part; ties go left and up)
                #endif
                {
                    int nl = 0, nr = 0, nu = 0, nd = 0;
                    #if defined(XFLAT)
                    [loop] for (int fy = 0; fy < 18; fy++) [loop] for (int fx = 1; fx <= 6; fx++) { nl += Fl(ci * 8 - fx, (cj * 18 + XY0) + fy); nr += Fl(ci * 8 + 7 + fx, (cj * 18 + XY0) + fy); nst += St(ci * 8 - fx, (cj * 18 + XY0) + fy) + St(ci * 8 + 7 + fx, (cj * 18 + XY0) + fy); }
                    [loop] for (int gx = 0; gx < 8; gx++) [loop] for (int gy = 1; gy <= 6; gy++) { nu += Fl(ci * 8 + gx, (cj * 18 + XY0) - gy); nd += Fl(ci * 8 + gx, (cj * 18 + XY0) + 17 + gy); nst += St(ci * 8 + gx, (cj * 18 + XY0) - gy) + St(ci * 8 + gx, (cj * 18 + XY0) + 17 + gy); }
                    #else
                    [loop] for (int fy = 0; fy < 18; fy++) [loop] for (int fx = 1; fx <= 6; fx++) { nl += Fl(ci * 8 - fx, cj * 18 + fy); nr += Fl(ci * 8 + 7 + fx, cj * 18 + fy); nst += St(ci * 8 - fx, cj * 18 + fy) + St(ci * 8 + 7 + fx, cj * 18 + fy); }
                    [loop] for (int gx = 0; gx < 8; gx++) [loop] for (int gy = 1; gy <= 6; gy++) { nu += Fl(ci * 8 + gx, cj * 18 - gy); nd += Fl(ci * 8 + gx, cj * 18 + 17 + gy); nst += St(ci * 8 + gx, cj * 18 - gy) + St(ci * 8 + gx, cj * 18 + 17 + gy); }
                    #endif
                    if (!(nf > nl && nf >= nr && nf > nu && nf >= nd)) nf = 0;
                }
                #if defined(XFLAT)
                if (nf >= 2 && ((((uint)round(fr * 16)) * 7u + 3u) & 15u) < (uint)sk.x) nf = 0;   // the box flake makes way (a permutation of its 16 random levels)
                if (sk.y > 0) { nf = 2; fr = (sk.y - 1) / 16; }   // a sky flake: the K=18 rule below (letter, brightness, glow); still not on or beside the star, lights, nose
                #endif
                if (nf >= 2 && K != 2 && K != 1 && K != 15 && K != 19 && nst == 0)   // not on the star (nor right beside it), the lights or the nose. A falling flake in front: a snow letter * + or . with its own brightness (its random), a faint glow; the picture behind stays the under layer. Not on the star
                { K = 18; g = fr < .35 ? 9 : fr < .60 ? 7 : 1; float bri = .62 + .38 * (XPcg((uint)round(fr * 16) + 101u) / 4294967296.0); col = float3(205, 252, 232) * bri * .78 * (g == 1 ? .9 : 1); gD = .15 * bri; emis = 0; redSrc = 0; }
                // live only (zero in check): they take plain sky / bare ice cells only, so whatever stands in front keeps its letters
                if (_XMeteor2.y > 0 && skyC)
                {
                    float2 mp = float2(ci + .5, cj + .5), mh = (_XMeteor.xy - float2(0, XY0)) / float2(8, 18), md = normalize(_XMeteor.zw / float2(8, 18));   // in cells: this cell, the head, the flight
                    bool mx = abs(md.x) >= abs(md.y); float mk = mx ? (mp.x - mh.x) / md.x : (mp.y - mh.y) / md.y;   // along the flight to this column (row); < 0 behind the head
                    float mo = mx ? mp.y - (mh.y + mk * md.y) : mp.x - (mh.x + mk * md.x), mb = -mk;   // one cell per column (row)
                    if (mo > -.5 && mo <= .5 && mb > -.5 && mb <= max(_XMeteor2.x, .5))
                    {
                        float mbr = _XMeteor2.y * pow(saturate(1 - max(mb, 0) / max(_XMeteor2.x, 1)), 1.4);
                        float ma = degrees(atan2(_XMeteor.w, _XMeteor.z)) + 90; ma -= 180 * floor(ma / 180);   // the outline letters' rule
                        g = mb <= .5 ? 9 : mb > .75 * _XMeteor2.x ? 1 : (ma < 22 || ma > 158 ? 16 : ma > 68 && ma < 112 ? 17 : ma < 90 ? 18 : 19);   // head *, tail | - / \ along the flight, its end .
                        K = 21; col = (float3(150, 214, 192) + (float3(228, 255, 244) - float3(150, 214, 192)) * mbr) * (.45 + .55 * mbr); gD = (mb <= .5 ? 1.0 : .35) * mbr; emis = 0; redSrc = 0;
                    }
                }
                #if defined(XFLAT)
                bool spOk = sk.x < 16.5;   // the side: not beside a reading
                #else
                bool spOk = true;   // the side screen (later): not beside a reading
                #endif
                if (_XSpark2.x > 0 && skyC && K != 21 && spOk)
                {
                    float2 so = float2(ci * 8 + 4, cj * 18 + 9 + XY0) - _XSpark.xy, sq = so / (_XSpark.zw * (_XSpark2.z + .3));
                    if (dot(sq, sq) < 1)   // only cells near the star test the sparkles
                    {
                        float sv = 0; int sn = min((int)_XSpark2.x, 12);
                        [loop] for (int k2 = 0; k2 < sn; k2++)
                        {
                            float cyc = _XSpark2.y - .3 * k2 / sn, f2 = frac(cyc); uint hh = XPcg((uint)(floor(cyc) + 4096) * 16u + (uint)k2);   // each burst a new place
                            float ang = radians(-200 + 220 * (hh / 4294967296.0)), rho = 1 + (_XSpark2.z - 1) * (XPcg(hh) / 4294967296.0);   // the star's top half and a little below its arms
                            int2 at = int2(floor((_XSpark.xy + float2(cos(ang), sin(ang)) * rho * _XSpark.zw - float2(0, XY0)) / float2(8, 18)));
                            if (at.x == ci && at.y == cj) sv = max(sv, smoothstep(0, .04, f2) * (1 - smoothstep(.10, .28, f2)));
                        }
                        if (sv > .05) { K = 22; g = sv > .75 ? 9 : sv > .4 ? 7 : 1; col = (float3(245, 184, 72) + (float3(255, 232, 168) - float3(245, 184, 72)) * sv) * (.55 + .45 * sv); gD = 0; emis = 1.2 * sv; redSrc = 0; }   // gold; its glow in the A chain breathes with _StarBreath
                    }
                }
                if (_XGlint.x > 0 && iceC && K == 9)   // K still 9: no falling flake in front
                {
                    uint gi = (uint)(cj * XNC + ci); float gl = _XGlint.z + XPcg(gi + (uint)(2 * XNC * XNR)) / 4294967296.0, gs = _XGlint.y + floor(gl), gf = frac(gl);   // each cell on its own beat
                    float gh = XPcg(gi * 7u + (uint)gs * 16807u + 101u) / 4294967296.0;
                    if (gh < _XGlint.x)
                    {
                        float2 ge = EyeAt(ci * 8 + 4, cj * 18 + 9 + XY0), gn = float2(ge.x * 2 - 1, 1 - ge.y * 2);
                        float4 g0 = mul(_XEyeInvVP, float4(gn, -1, 1)), g1 = mul(_XEyeInvVP, float4(gn, 1, 1)); float3 gv = normalize(g1.xyz / g1.w - g0.xyz / g0.w);
                        float3 gw = _XEyePos.xyz + gv * ((_XGlint.w - _XEyePos.y) / min(gv.y, -1e-4)), gb = mul((float3x3)_XToB, gw - _XWorldPos.xyz);   // where it meets the ice
                        float2 gr = gb.xy - _XAxis.xy; float grr = length(gr), gp = degrees(atan2(gr.y, gr.x) - _XAxis.z); gp -= 360 * floor((gp + 180) / 360);
                        float wR = 1 - smoothstep(_XGlintDip.y, _XGlintDip.z, grr), wA = smoothstep(_XDipA.x, _XDipA.x + _XDipA.z, gp) * (1 - smoothstep(_XDipA.y - _XDipA.z, _XDipA.y, gp)), wH = smoothstep(9, 16, gp) * (1 - smoothstep(29, 36, gp));
                        float dp = 1 - _XGlintDip.x * wR * wA * (1 - _XDipA.w * wH);   // XmasIce's Dip(): the dark ring in front of the tower's foot keeps its glints few
                        float gbr = smoothstep(0, .08, gf) * (1 - smoothstep(.2, .9, gf)) * (1 - .5 * Fc);
                        if (gh < _XGlint.x * dp * dp && gbr > .08 && gbr * 15 > g) { K = 23; g = gbr > .7 ? 9 : gbr > .35 ? 7 : 1; col = float3(205, 252, 232) * (.5 + .5 * gbr); gD = .35 * gbr; emis = 0; redSrc = 0; }   // only where it outshines the cell's own letter
                    }
                }
                if (ns >= 10 && K < 18 && K != 1 && K != 2 && K != 3 && K != 14)   // steam in front: dim mint-white . : ~ by its density; not on lights, star, red, moon, snow letters, nose, skaters or the effects
                {
                    float sv = sd / 144;
                    if (sv > .05) { K = 24; g = sv > .40 ? 6 : sv > .18 ? 2 : 1; float bri = .45 + .55 * saturate(sv * 1.6); col = float3(214, 246, 236) * bri * .62; gD = .10 * bri; emis = 0; redSrc = 0; }
                }
                CellOut o; o.c = float4(col, g); o.c2 = float4(K, gD, emis, redSrc); o.c3 = nroom / 24.0; return o;
            }
            ENDHLSL
        }
        Pass   // 3: the screen
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float4 frag(V i) : SV_Target
            {
                #if defined(XFLAT)
                int2 p = int2(i.uv * float2(XSW, XSH)); int x = p.x, y = XSH - 1 - p.y; int sw = (int)round(_Show);
                #else
                int2 p = int2(i.uv * float2(2240, 1080)); int x = p.x, y = 1079 - p.y; int sw = (int)round(_Show);
                #endif
                float3 Fc0 = MC(x, y).rgb; float4 X = MX(x, y); int id = XId(X.r); float fog = X.g, lumC = Lum(Fc0);
                if (sw == 1) return float4(floor(saturate(Fc0) * 255) / 255, 1);   // the 3D picture
                if (sw == 2 || sw == 3) { float4 q = MN(x, y); return float4(sw == 3 ? q.aaa : q.rgb, 1); }   // normals, distance
                if (sw == 4) return float4(XF(X.r) ? PAL[18] : PAL[clamp(id, 0, 18)], 1);   // look ids (falling snow: magenta)
                if (sw == 5) return float4(X.b, X.g, X.a, 1);   // mist, fog, haze
                if (sw == 6) return float4(saturate(X.g / 6), saturate(X.b / 20), saturate(X.g * 2), 1);   // height 0..6 m, distance 60..80 m, height 0..0.5 m
                float3 fc = Fc0 * (1 - fog) + .19 * fog; float lumF = Lum(fc);
                #if defined(XFLAT)
                if (Row(y) < 0 || Row(y) >= XNR) lumF = 0;   // the 6 px margins: ground only
                #endif
                #if defined(XFLAT)
                float4 ce = CEp(x, y), c2 = C2p(x, y); int K = (int)c2.r, g = (int)ce.a;
                #else
                float4 ce = CE(x >> 3, y / 18), c2 = C2(x >> 3, y / 18); int K = (int)c2.r, g = (int)ce.a;
                #endif
                float a = Glyph(_Glyphs, g, x, y), ab = Glyph(_GlyphsBlur, g, x, y);
                #if defined(XFLAT)
                float2 qc = float2((x + .5) / 8 - .5, (y - XY0 + .5) / 18 - .5);
                #else
                float2 qc = float2((x + .5) / 8 - .5, (y + .5) / 18 - .5);
                #endif
                float tW = Bil(_Field, int2(XNC, XNR), qc).r, tR = tW * Bil(_Cells3, int2(XNC, XNR), qc).r;   // warm tint, and warm rooms
                // under layer: the fogged picture's brightness as a green lift; star, red, warm and moon pixels have their own
                float3 lift0 = .20 * lumF * float3(.20, 1, .64) * 255;
                float3 base = BG + (K == 2 ? .30 : 1) * lift0;
                if (id == 2) base = (BG + lift0 * .25) * .80 + float3(168, 120, 48) * .20;
                if (id == 3 && K == 3) { float3 ru = BG + (base - BG) * .5; float am = .10 * (1 - .5 * fog); base = ru * (1 - am) + float3(150, 64, 60) * am; }
                if (id == 15) base = (BG + (base - BG) * .30) * .80 + float3(150, 100, 40) * .20;
                float3 lift = base - BG, U = float3(1, .62, .30), liftw = U * (Lum(lift) / Lum(U));
                base = BG + (lift * (1 - tR) + liftw * tR) * (1 + .3 * tR);
                if (id == 14) base += .20 * smoothstep(.012, .40, lumC) * float3(120, 240, 196);
                // letters and the phosphor bleed around them
                float3 lc = ce.rgb, lb = ce.rgb;
                if (K == 3) { float hh = .22 * smoothstep(.9, 1, a); lc = lc * (1 - hh) + float3(255, 198, 186) * hh; }
                if (K == 10 || K == 5) { float3 Am = float3(240, 150, 60); lc = (lc * (1 - tW) + Am * (Lum(lc) / Lum(Am)) * tW) * (1 + .05 * tW); lb = lc; }
                float bw = K == 3 ? .15 : (K == 2 || K == 16) ? 0 : .22;
                float3 col = base * (1 - a) + lc * a;
                col += bw * lb * max(ab - a, 0);
                // D chain: bloom of the light letters, air glow and the lit mist (wide), moon glow
                float2 uv = i.uv; float gb = _GlowBreath;
                float4 d1 = Tent(_D1, uv), d2 = Tent(_D2, uv), d3 = Tent(_D3, uv), d4 = Tent(_D4, uv), d5 = Tent(_D5, uv), d6 = Tent(_D6, uv), d7 = Tent(_D7, uv), d8 = Tent(_D8, uv);
                float3 bloom = .0763 * d1.rgb + .6048 * d2.rgb + .2368 * d3.rgb + .4448 * d4.rgb + .3164 * d5.rgb + .3469 * d6.rgb + .3328 * d7.rgb + .0405 * d8.rgb;
                float3 wide = .2778 * d7.rgb + .7129 * d8.rgb;
                float moonG = .0745 * d4.a + .0528 * d5.a + .0863 * d6.a + .2318 * d7.a + .1151 * d8.a;
                float lit = saturate(Lum(wide * gb) / 3.2);
                float3 gD = bloom * gb + 2.6 * (wide * gb) * float3(.74, 1, .90) + moonG * float3(120, 240, 196);
                float3 gM = X.b * (float3(7, 17, 16) + float3(20, 48, 42) * lit) + X.a * float3(7, 18, 17);
                col = col + bloom * gb + 2.6 * (wide * gb) * float3(.74, 1, .90) + moonG * float3(120, 240, 196);   // spelled out (not + gD): the same order of sums as look_u
                col = col + X.b * (float3(7, 17, 16) + float3(20, 48, 42) * lit) + X.a * float3(7, 18, 17);       // the mist lit by the glow, the haze
                // accent chain: the star's gold glow (rgb), the red halo (a)
                float4 a1 = Tent(_A1, uv), a2 = Tent(_A2, uv), a3 = Tent(_A3, uv), a4 = Tent(_A4, uv), a5 = Tent(_A5, uv), a6 = Tent(_A6, uv);
                float3 starG = (.06007696 * a1.rgb + .47566932 * a2.rgb + .23586039 * a3.rgb + .33492988 * a4.rgb + .18589848 * a5.rgb + .18363646 * a6.rgb) * (2.3 * _StarBreath);
                float redH = (.50 * a1.a + .70 * a2.a + .26 * a3.a + .05 * a4.a) * _RedBreath;
                float3 starA = starG * (1 - .5 * a);
                float3 gR = (redH * 2.2 * (1 - .8 * a * (K == 3 ? 1 : 0))) * float3(255, 40, 64);
                col += starA;
                col += gR;
                // warm rooms: amber grade of the gaps, warm haze from the W chain
                float wz = tR * (1 - a); col *= 1 - wz + wz * float3(1, .60, .42);
                float Gw = .20 * Tent(_W3, uv).r + .40 * Tent(_W4, uv).r + .40 * Tent(_W5, uv).r;
                float3 gW = (75 * (Gw / (Gw + .03)) * gb * _Flame * (1 - a)) * float3(1, .55, .20);
                col += gW;
                if (sw == 7) return float4(saturate((gD + gM + starA + gR + gW) / 255), 1);   // the glow added, before the shoulder
                // shoulder: on the brightest channel (keeps the hue), blended to per channel where the star's glow dominates
                float m = max(col.r, max(col.g, col.b));
                float3 cm = m > 190 ? col * ((190 + 65 * (1 - exp(-(m - 190) / 65))) / max(m, 1e-3)) : col;
                float3 cp = float3(Shoulder(col.r), Shoulder(col.g), Shoulder(col.b));
                float wS = max(saturate(Lum(starA) / max(Lum(col), 1)), K == 2 ? a : 0);
                col = cm * (1 - wS) + cp * wS;
                // vignette on the eye's picture, static grain
                #if defined(XFLAT)
                float2 e = Where(i); float vu = (e.x - .5) * .6, vv = e.y - .5;   // the side: by the screen (preview.py vig .20 .25 .85)
                col *= 1 - .20 * smoothstep(.25, .85, sqrt(vu * vu + vv * vv));
                #else
                float2 e = Where(i); float vx = (e.x - .482) * 1.9, vy = e.y - .62;
                col *= 1 - .20 * smoothstep(.25, .85, sqrt(vx * vx + vy * vy));
                #endif
                float gr = (round(At(_Grain, float2(256, 256), x & 255, y & 255).r * 255) - 128) / 40;
                col = clamp(col + 2.4 * gr, 0, 255);
                return float4(col / 255, 1);   // ARGB32: the GPU rounds to 8 bit
            }
            ENDHLSL
        }
        Pass   // 4: ids and fog, live: the eye's ids read from the 4x MSAA target, sample 0 (never averaged)
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            Texture2DMS<float4, 4> _EyeX;   // XmasView: antiAliasing 4, bindTextureMS
            float4 frag(V i) : SV_Target
            {
                #if defined(XFLAT)
                int2 p = int2(i.uv * float2(XSW, XSH)); int x = p.x, y = XSH - 1 - p.y; float2 e = Where(i);
                #else
                int2 p = int2(i.uv * float2(2240, 1080)); int x = p.x, y = 1079 - p.y; float2 e = Where(i);
                #endif
                int2 s = int2(_XSize.xy), q = clamp(int2(e * _XSize.xy), 0, s - 1);
                float4 X = _EyeX.Load(int2(q.x, s.y - 1 - q.y), 0); float dist = X.g > 0 ? 60 + X.g : 0;
                float4 o = IdFog(e, round(X.r), dist, X.b, X.a, x, y);
                return (_XSteamP.w > 0 || _XSteamP2.w > 0) && abs(_Show - 6) > .5 ? SteamMark(o, e, dist) : o;   // show 6 keeps its height/distance encoding
            }
            ENDHLSL
        }
        Pass   // 5: prefilter to 1120 x 540: D1 = light and warm letter glow (rgb) + moon source (a), A1 = star glow (rgb) + red source (a), W1 = warm light pixels
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            struct PreOut { float4 d : SV_Target0; float4 a : SV_Target1; float w : SV_Target2; };
            PreOut frag(V i)
            {
                #if defined(XFLAT)
                int2 p = int2(i.uv * float2((XSW + 1) / 2, (XSH + 1) / 2)); int px = p.x, py = (XSH + 1) / 2 - 1 - p.y; float4 D = 0, A = 0; float Wt = 0;   // D1 is half the screen, rounded up
                #else
                int2 p = int2(i.uv * float2(1120, 540)); int px = p.x, py = 539 - p.y; float4 D = 0, A = 0; float Wt = 0;
                #endif
                [unroll] for (int k = 0; k < 4; k++)   // (2px, 2py), (2px+1, 2py), (2px, 2py+1), (2px+1, 2py+1), in this order
                {
                    int x = 2 * px + (k & 1), y = 2 * py + (k >> 1);
                    #if defined(XFLAT)
                    float4 ce = CEp(x, y), c2 = C2p(x, y); int K = (int)c2.r; float a = Glyph(_Glyphs, (int)ce.a, x, y);
                    #else
                    float4 ce = CE(x >> 3, y / 18), c2 = C2(x >> 3, y / 18); int K = (int)c2.r; float a = Glyph(_Glyphs, (int)ce.a, x, y);
                    #endif
                    int id = XId(MX(x, y).r); float lumC = Lum(MC(x, y).rgb);
                    D += float4(((ce.rgb * c2.g) * (K == 15 ? float3(1, .84, .52) : float3(.74, 1, .91))) * a, id == 14 ? smoothstep(.08, .40, lumC) : 0);
                    A += float4(((ce.rgb * float3(1.5, 1.05, .45)) * c2.b) * a, c2.a * a);
                    Wt += id == 15 ? 1 : 0;
                }
                PreOut o; o.d = D * .25; o.a = A * .25; o.w = Wt * .25; return o;
            }
            ENDHLSL
        }
        Pass   // 6: dual-filter downsample of _XSrc into the next level: (4 B(c) + the 4 diagonal taps one source texel away) / 8
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float4 frag(V i) : SV_Target
            {
                uint w, h; _XSrc.GetDimensions(w, h); float2 o = 1 / float2(w, h);
                float4 c = _XSrc.SampleLevel(sampler_LinearClamp, i.uv, 0);
                float4 s = _XSrc.SampleLevel(sampler_LinearClamp, i.uv + float2(o.x, o.y), 0) + _XSrc.SampleLevel(sampler_LinearClamp, i.uv + float2(-o.x, o.y), 0)
                         + _XSrc.SampleLevel(sampler_LinearClamp, i.uv + float2(o.x, -o.y), 0) + _XSrc.SampleLevel(sampler_LinearClamp, i.uv + float2(-o.x, -o.y), 0);
                return (4 * c + s) * .125;
            }
            ENDHLSL
        }
        Pass   // 7: ids and fog, check: the exported passes (check/eye_id.bytes, check/eye_dh.bytes)
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float4 frag(V i) : SV_Target
            {
                #if defined(XFLAT)
                int2 p = int2(i.uv * float2(XSW, XSH)); int x = p.x, y = XSH - 1 - p.y; float2 e = Where(i);
                #else
                int2 p = int2(i.uv * float2(2240, 1080)); int x = p.x, y = 1079 - p.y; float2 e = Where(i);
                #endif
                int2 q = clamp(int2(e * _XSize.xy), 0, int2(_XSize.xy) - 1);
                float id = round(At(_CheckId, _XSize.xy, q.x, q.y).r * 255); float2 v = round(At(_CheckDH, _XSize.xy, q.x, q.y).rg * 65535);
                float dist = v.x > 0 ? 60 + v.x / 1000 : 0, height = v.y > 0 ? v.y / 1000 - 10 : 0;
                return IdFog(e, id, dist, height, 0, x, y);
            }
            ENDHLSL
        }
        Pass   // 8: warm tint field, one texel per cell: 30 taps of W4..W6 around the cell centre (dx -128..128 px; dy 0 and 54 px up)
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float WTap(Texture2D t, int2 s, float px, float py) { return Bil(t, s, float2((px / XSW) * s.x - .5, (py / XSH) * s.y - .5)).r; }
            float frag(V i) : SV_Target
            {
                #if defined(XFLAT)
                int2 c = int2(i.uv * float2(XNC, XNR)); float px = c.x * 8 + 4, py = (XNR - 1 - c.y) * 18 + 9 + XY0, f = 0;
                #else
                int2 c = int2(i.uv * float2(280, 60)); float px = c.x * 8 + 4, py = (59 - c.y) * 18 + 9, f = 0;
                #endif
                [unroll] for (int k4 = 0; k4 < 5; k4++) { f += .045 * WTap(_W4, XS4, px + DXS[k4], py); f += .015 * WTap(_W4, XS4, px + DXS[k4], py - 54); }
                [unroll] for (int k5 = 0; k5 < 5; k5++) { f += .075 * WTap(_W5, XS5, px + DXS[k5], py); f += .025 * WTap(_W5, XS5, px + DXS[k5], py - 54); }
                [unroll] for (int k6 = 0; k6 < 5; k6++) { f += .030 * WTap(_W6, XS6, px + DXS[k6], py); f += .010 * WTap(_W6, XS6, px + DXS[k6], py - 54); }
                return .85 * smoothstep(.10, .55, f / (f + .008));
            }
            ENDHLSL
        }
        Pass   // 9: ids and fog, live without MSAA ids (XmasView.msIds off): eyeX is a plain texture
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ XFLAT
            float4 frag(V i) : SV_Target
            {
                #if defined(XFLAT)
                int2 p = int2(i.uv * float2(XSW, XSH)); int x = p.x, y = XSH - 1 - p.y; float2 e = Where(i);
                #else
                int2 p = int2(i.uv * float2(2240, 1080)); int x = p.x, y = 1079 - p.y; float2 e = Where(i);
                #endif
                int2 s = int2(_XSize.xy), q = clamp(int2(e * _XSize.xy), 0, s - 1);
                float4 X = Ld(_EyeX1, s, q.x, q.y); float dist = X.g > 0 ? 60 + X.g : 0;
                float4 o = IdFog(e, round(X.r), dist, X.b, X.a, x, y);
                return (_XSteamP.w > 0 || _XSteamP2.w > 0) && abs(_Show - 6) > .5 ? SteamMark(o, e, dist) : o;
            }
            ENDHLSL
        }
    }
}
