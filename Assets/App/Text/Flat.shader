// Text, bars and pictures of Pen; the soft glow of the overlay.
Shader "Library3D/Flat"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Glow; float4 _Step, _Tint; struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
        V vert(float4 p : POSITION, float2 uv : TEXCOORD0, float4 c : COLOR) { V o; o.p = UnityObjectToClipPos(p); o.uv = uv; o.c = float4(GammaToLinearSpace(c.rgb), c.a); return o; }
        ENDHLSL
        Pass { Blend One OneMinusSrcAlpha   // 0: letters (the sheet has the distance to the edge: sharp at any size)
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float d = tex2D(_MainTex, i.uv).a, a = saturate((d - .5) / max(fwidth(d), 1e-4) + .5) * i.c.a; return float4(i.c.rgb * a, a); }
            ENDHLSL }
        Pass { Blend One OneMinusSrcAlpha   // 1: pictures, and bars with a white picture
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float4 t = tex2D(_MainTex, i.uv) * i.c; return float4(t.rgb * t.a, t.a); }
            ENDHLSL }
        Pass { Blend One Zero               // 2: soft, in one direction
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float4 s = 0; float w = 0; for (int k = -8; k <= 8; k++) { float g = exp(-k * k / 22.0); s += tex2D(_MainTex, i.uv + _Step.xy * k) * g; w += g; } return s / w; }
            ENDHLSL }
        Pass { Blend One OneMinusSrcAlpha   // 3: finished text and its glow onto the page
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { float4 t = tex2D(_MainTex, i.uv), g = tex2D(_Glow, i.uv); return float4(t.rgb + g.rgb * _Tint.rgb * _Tint.a, t.a + g.a * _Step.w * (1 - t.a)); }
            ENDHLSL }
        Pass { Blend One OneMinusSrcAlpha   // 4: field with round corners
            HLSLPROGRAM
            #pragma vertex vert4
            #pragma fragment frag
            struct R { float4 p : SV_POSITION; float3 q : TEXCOORD0; float3 s : TEXCOORD1; float4 c : COLOR; };
            R vert4(float4 p : POSITION, float3 q : TEXCOORD0, float3 s : TEXCOORD1, float4 c : COLOR) { R o; o.p = UnityObjectToClipPos(p); o.q = q; o.s = s; o.c = float4(GammaToLinearSpace(c.rgb), c.a); return o; }
            float4 frag(R i) : SV_Target { float2 d = abs(i.q.xy) - i.s.xy + i.s.z; float e = length(max(d, 0)) + min(max(d.x, d.y), 0) - i.s.z, w = max(fwidth(e), 1e-4), a = saturate(.5 - e / w); if (i.q.z > 0) a *= saturate(.5 + (e + i.q.z) / w); a *= i.c.a; return float4(i.c.rgb * a, a); }
            ENDHLSL }
        Pass { Blend One Zero   // 5: for the background: mirror, rain or smoke; for the whole picture: turned by 180 degrees. Only used when one of them is on
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 _End, _Rain;
            float H(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float N(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H(i), H(i + float2(1, 0)), f.x), lerp(H(i + float2(0, 1)), H(i + float2(1, 1)), f.x), f.y); }
            float4 frag(V i) : SV_Target
            {
                float2 uv = i.uv; if (_End.y > .5) uv.x = 1 - uv.x; if (_End.z > .5) uv = 1 - uv; float3 c; float t = _Rain.y, k = _Rain.x; float2 uq = _End.x > 1 ? (floor(uv * _Rain.zw / _End.x) + .5) * _End.x / _Rain.zw : uv, p = uq * _Rain.zw / 1080;   // _End.x: pixel cells of the background, so that the rain keeps them
                if (_End.w > .5 && _End.w < 1.5)
                {
                    float2 push = 0; float light = 0;   // drops that run down the glass and bend the picture, and thin streaks of rain behind them
                    for (int n = 0; n < 2; n++) { float g = n ? 9 : 5; float2 q = p * g; q.x += n * 3.7; float col = floor(q.x); float run = t * (.25 + .5 * H(float2(col, n))) ; q.y = q.y * .35 + run + H(float2(col, 7)) * 9; float2 id = float2(col, floor(q.y)), f = float2(frac(q.x) - .5 - (H(id) - .5) * .5, (frac(q.y) - .5) / .35); float d = length(f * float2(1, .8)), r = .10 + .12 * H(id + 3); float m = smoothstep(r, r * .4, d) * step(.45, H(id + 9)); push += f * m; light += m * smoothstep(.1, -.1, f.y) * .12; }
                    float2 sp = saturate(uq - push * .16 * k); if (_End.x > 1) sp = (floor(sp * _Rain.zw / _End.x) + .5) * _End.x / _Rain.zw; c = tex2D(_MainTex, sp).rgb + light * k; float s = N(float2(p.x * 90 + p.y * 7, p.y * 2.2 + t * 7)); c += smoothstep(.80, 1, s) * .10 * k;
                }
                else { c = tex2D(_MainTex, uv).rgb; if (_End.w > 1.5) { float2 q = p * 1.6 + float2(t * .05, -t * .03); float n = N(q) * .5 + N(q * 2.1 + t * .04) * .3 + N(q * 4.3 - t * .05) * .2; c = lerp(c, float3(.62, .64, .63), smoothstep(.35, .85, n) * .65 * k); } }
                return float4(c, 1);
            }
            ENDHLSL }
        Pass { Blend One Zero   // 6: picture to NV12 (BT.709, 16-235) for the video encoder: brightness in the first lines, then half as many lines of colour, U and V in turn. Line 0 is the top line of the picture
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            float4 _Nv;   // width, height, 1 = the picture lies on its side and is turned clockwise
            float3 At(float2 px) { float2 u = px / _Nv.xy; if (_Nv.z > .5) u = float2(u.y, 1 - u.x); float3 c = tex2Dlod(_MainTex, float4(u.x, 1 - u.y, 0, 0)).rgb; return float3(LinearToGammaSpaceExact(c.r), LinearToGammaSpaceExact(c.g), LinearToGammaSpaceExact(c.b)); }
            float4 frag(v2f_img i) : SV_Target
            {
                float2 p = floor(i.uv * float2(_Nv.x, _Nv.y * 1.5)); if (p.y < _Nv.y) return (16 + 219 * dot(At(p + .5), float3(.2126, .7152, .0722))) / 255;
                float x = floor(p.x / 2) * 2; float3 c = saturate(At(float2(x + 1, (p.y - _Nv.y) * 2 + 1))); float y = dot(c, float3(.2126, .7152, .0722)); return (128 + 224 * (p.x - x < .5 ? (c.b - y) / 1.8556 : (c.r - y) / 1.5748)) / 255;
            }
            ENDHLSL }
    }
}
