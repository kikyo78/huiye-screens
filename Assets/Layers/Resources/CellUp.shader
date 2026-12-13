// Pixel style with cells that are not a whole number of screen pixels (1.5): the scene was drawn one cell to a pixel (ScenePage); here each screen pixel takes
// its share of the cells it covers, so that every cell looks the same size (as the web version, v07 outFrag). Whole numbers never come here.
Shader "Hidden/Huiye/CellUp"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/Layers/Layers.hlsl"
            TEXTURE2D(_Low); float4 _Up;   // _Up: screen width, height, screen pixels to a cell; _Low: the cells, one a pixel
            float4 _LowSize;               // its width and height in cells
            float3 C(float2 c) { return P(_Low, (c + .5) / _LowSize.xy).rgb; }
            float4 frag(V i) : SV_Target
            {
                float2 p = i.uv * _Up.xy / _Up.z, h = .5 / _Up.z, a = floor(p - h + 1e-4), b = floor(p + h - 1e-4), w = saturate((p + h - b) * _Up.z);   // in cells; w: share of the second cell
                return float4(lerp(lerp(C(a), C(float2(b.x, a.y)), w.x), lerp(C(float2(a.x, b.y)), C(b), w.x), w.y), 1);
            }
            ENDHLSL
        }
    }
}
