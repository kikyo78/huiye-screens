// The whole picture of a small screen from flat layers: no models, no lights, one pass. Each layer exists in sunlight, daylight, lamp light and nixie light (and, if a pack has them, the light of the desk lamps: K); the hour decides the mix.
Shader "Library3D/Layers"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Assets/Layers/Layers.hlsl"
        ENDHLSL
        Pass   // 0: the room on the curved screen
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_RoomS0); TEXTURE2D(_RoomS1); TEXTURE2D(_RoomS2); TEXTURE2D(_RoomS3); TEXTURE2D(_PlantsS0); TEXTURE2D(_PlantsS1); TEXTURE2D(_PlantsS2); TEXTURE2D(_PlantsS3); TEXTURE2D(_FrontS0); TEXTURE2D(_FrontS1); TEXTURE2D(_FrontS2); TEXTURE2D(_FrontS3); TEXTURE2D(_RoomK); TEXTURE2D(_PlantsK); TEXTURE2D(_FrontK); TEXTURE2D(_RoomD); TEXTURE2D(_RoomP); TEXTURE2D(_RoomN); TEXTURE2D(_PlantsD); TEXTURE2D(_PlantsP); TEXTURE2D(_PlantsN); TEXTURE2D(_FrontD); TEXTURE2D(_FrontP); TEXTURE2D(_FrontN); TEXTURE2D(_FrontW); TEXTURE2D(_PlantsMask); TEXTURE2D(_FrontMask); TEXTURE2D(_Digits); TEXTURE2D(_Screens); TEXTURE2D(_Content); TEXTURE2D(_RoomW); TEXTURE2D(_PlantsW); TEXTURE2D(_Pane); TEXTURE2D(_Frost);
            float4 _DigitBox, _Tubes; // box in 0..1, the three borders between the tubes
            #define LIT(n, uv) (Suns(_##n##S0, _##n##S1, _##n##S2, _##n##S3, uv) * _Sun + T(_##n##D, uv).rgb * _Day + T(_##n##P, uv).rgb * _Lamp + T(_##n##N, uv).rgb * _Nixie + T(_##n##K, uv).rgb * _Desk)
            float4 frag(V i) : SV_Target
            {
                int2 cell; float2 uv = Cell(i.uv, cell); float3 c = LIT(Room, uv) + T(_RoomW, uv).rgb * _Spill;
                float3 g = T(_Pane, uv).rgb; [branch] if (g.r > .004) { float open = 0; [unroll] for (int iq = 0; iq < 18; iq++) { float aq = iq * 1.0472 + (iq / 6) * .349; open += T(_Pane, uv + float2(cos(aq), sin(aq)) * (4 + 4 * (iq / 6)) / _Out.xy).r; } float k = smoothstep(.65, .97, open / 18); c += g.r * Frosted(WallLight(g.g / g.r * 3.2, g.b / g.r), float3(T(_Frost, uv + Sway(uv, 9, 0) * k).r, T(_Frost, uv + Sway(uv + .37, 6, 0) * k).g, T(_Frost, uv + Sway(uv + .71, 4, 0) * k).b)); }   // near, middle, far leaves sway apart; k: they keep still where the wall is only seen through gaps (a stair, a railing), where moving shadows look like crawling dots
                float3 s = P(_Screens, uv).rgb; if (s.b > .1) { float2 q = s.rg * 128 / float2(84, 64); c = P(_Content, float2((q.x + round(s.b * 4) - 1) / 3, 1 - q.y)).rgb + .02; }   // three monitors side by side in one picture
                float2 d = (uv - _DigitBox.xy) / _DigitBox.zw; if (all(d > 0) && all(d < 1)) { float n = d.x < _Tubes.x ? _Show.x : d.x < _Tubes.y ? _Show.y : d.x < _Tubes.z ? _Show.z : _Show.w; float3 q = T(_Digits, float2(d.x, (n + clamp(d.y, .01, .99)) / 10)).rgb; c += (q.r * float3(5, 1.1, .12) + q.g * float3(1.2, .16, .01) + q.b * float3(.7, .08, 0)) * _Nixie; }
                float2 m1 = T(_PlantsMask, uv).gb, w1 = Swing(uv, m1, 11), m2 = T(_FrontMask, uv).gb, w2 = Swing(uv, m2, 13); float a1 = T(_PlantsMask, w1).r, a2 = T(_FrontMask, w2).r;
                float tg = 0, win = 0; [branch] if ((1 - a1) * (1 - a2) > .002 && g.r <= .004) win = Window(uv, tg);   // the frosted wall (pane) is never the window, even when it stands beyond the window plane
                [branch] if (win > 0)   // the rainforest outside the window sways in the same wind as the plant wall; when it rains it is seen through wet glass, bent by the drops and spread by the water (Layers.hlsl)
                {
                    float2 sw = Sway(uv, 9, 0), o0 = uv + sw, push, frost; float glint, wet = WetGlass(uv, push, frost, glint), j = (Bayer(cell) + .5) * 1.0472, cj = cos(j), sj = sin(j), nb = 0; float3 b = 0, dry = Far(_Depth.SampleLevel(sampler_point_clamp, float2(o0.x, 1 - o0.y), 0), _DepthRange.xy) > tg + .5 && T(_Pane, o0).r <= .004 ? LIT(Room, o0) + T(_RoomW, o0).rgb * _Spill : c; int taps = wet > 0 ? 6 : 0;   // dry: the swaying forest; when it swings onto the frame, the frame stays
                    [loop] for (int k = 0; k < taps; k++) { float an = k * 1.0472 + .4; float2 r = float2(cos(an), sin(an)) * (k % 2 ? 1 : .55), o = uv + sw + (wet > 0 ? push + frost * float2(r.x * cj - r.y * sj, r.x * sj + r.y * cj) : 0); float ok = Far(_Depth.SampleLevel(sampler_point_clamp, float2(o.x, 1 - o.y), 0), _DepthRange.xy) > tg + .5 && T(_Pane, o).r <= .004; b += (LIT(Room, o) + T(_RoomW, o).rgb * _Spill) * ok; nb += ok; }   // only what still looks out of the window counts
                    b = nb > 0 ? b / nb : dry;
                    if (wet > 0) { b = lerp(b, dot(b, float3(.25, .6, .15)) * float3(.82, .86, .9), .35 * wet) * (1 - .15 * wet); c = lerp(dry, b, saturate(wet * 1.5)) + glint * (b * 1.5 + .004); } else c = dry;
                }
                if ((1 - a1) * (1 - a2) > .002) c += Air(uv);   // dust, steam, fireflies (Layers.hlsl); nothing unless the scene asks for them; skipped where leaves cover everything
                c = c * (1 - a1) + LIT(Plants, w1) + T(_PlantsW, w1).rgb * _Spill; [branch] if (1 - a2 > .002) c += Haze(uv) * (1 - .5 * a1);   // the haze also veils the plants, half as thick (they stand partway into the room), but not the front leaves
                c = c * (1 - a2) + LIT(Front, w2) + T(_FrontW, w2).rgb * _Spill;
                return Finish(c, cell);
            }
            ENDHLSL
        }
        Pass   // 1: the portrait screen: one sheet of frosted glass, leaves behind it (Blender~/glass_leaves.py). The light behind it and the light of the room follow the hour
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_Back); TEXTURE2D(_Front); float3 _Room; float _Dim;
            float4 frag(V i) : SV_Target
            {
                int2 cell; float2 uv = Cell(i.uv, cell); float2 w = Sway(uv, 24, .5);   // the leaves behind sway in the wind
                float3 l = WallLight(3.2 - uv.y * 1.9, .55) * _Dim, c = TM(_Back, uv + w).rgb * l + TM(_Front, uv + w).rgb * _Room;
                // rain: the rain filter is put over the whole picture (App.Draw), as on any frosted glass
                return Finish(c, cell);
            }
            ENDHLSL
        }
    }
}
