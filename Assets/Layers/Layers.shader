// The whole picture of a small screen from flat layers: no models, no lights, one pass. Each layer exists in sunlight, daylight, lamp light and nixie light; the hour decides the mix.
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
            TEXTURE2D(_RoomS); TEXTURE2D(_RoomD); TEXTURE2D(_RoomP); TEXTURE2D(_RoomN); TEXTURE2D(_PlantsS); TEXTURE2D(_PlantsD); TEXTURE2D(_PlantsP); TEXTURE2D(_PlantsN); TEXTURE2D(_FrontS); TEXTURE2D(_FrontD); TEXTURE2D(_FrontP); TEXTURE2D(_FrontN); TEXTURE2D(_FrontW); TEXTURE2D(_PlantsMask); TEXTURE2D(_FrontMask); TEXTURE2D(_Digits); TEXTURE2D(_Screens); TEXTURE2D(_Content); TEXTURE2D(_RoomW); TEXTURE2D(_PlantsW); TEXTURE2D(_Pane); TEXTURE2D(_Frost);
            float4 _DigitBox, _Tubes; // box in 0..1, the three borders between the tubes
            #define LIT(n, uv) (T(_##n##S, uv).rgb * _Sun + T(_##n##D, uv).rgb * _Day + T(_##n##P, uv).rgb * _Lamp + T(_##n##N, uv).rgb * _Nixie)
            float4 frag(V i) : SV_Target
            {
                int2 cell; float2 uv = Cell(i.uv, cell); float3 c = LIT(Room, uv) + T(_RoomW, uv).rgb * _Spill;
                float3 g = T(_Pane, uv).rgb; if (g.r > .004) c += g.r * Frosted(WallLight(g.g / g.r * 3.2, g.b / g.r), T(_Frost, uv + _Wind * float2(sin(_Secs * .7 + uv.x * 9), .3 * cos(_Secs * .9)) * 1.6 / _Out.xy).rgb);
                float3 s = P(_Screens, uv).rgb; if (s.b > .1) { float2 q = s.rg * 128 / float2(84, 64); c = P(_Content, float2((q.x + round(s.b * 4) - 1) / 3, 1 - q.y)).rgb + .02; }   // three monitors side by side in one picture
                float2 d = (uv - _DigitBox.xy) / _DigitBox.zw; if (all(d > 0) && all(d < 1)) { float n = d.x < _Tubes.x ? _Show.x : d.x < _Tubes.y ? _Show.y : d.x < _Tubes.z ? _Show.z : _Show.w; float3 q = T(_Digits, float2(d.x, (n + clamp(d.y, .01, .99)) / 10)).rgb; c += (q.r * float3(5, 1.1, .12) + q.g * float3(1.2, .16, .01) + q.b * float3(.7, .08, 0)) * _Nixie; }
                float2 m = T(_PlantsMask, uv).gb; float2 w = Swing(uv, m, 11); c = c * (1 - T(_PlantsMask, w).r) + LIT(Plants, w) + T(_PlantsW, w).rgb * _Spill;
                m = T(_FrontMask, uv).gb; w = Swing(uv, m, 13); c = c * (1 - T(_FrontMask, w).r) + LIT(Front, w) + T(_FrontW, w).rgb * _Spill;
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
                int2 cell; float2 uv = Cell(i.uv, cell); float s = _Secs * .42; float2 w = float2(sin(s + uv.y * 4.1) + .5 * sin(s * 1.7 + uv.y * 9 + uv.x * 2), .5 * cos(s * .8 + uv.x * 3)) * 2.2 * _Wind / _Out.xy;   // the leaves behind move a little
                float3 c = T(_Back, uv + w).rgb * WallLight(3.2 - uv.y * 1.9, .55) * _Dim + T(_Front, uv + w).rgb * _Room; return Finish(c, cell);
            }
            ENDHLSL
        }
    }
}
