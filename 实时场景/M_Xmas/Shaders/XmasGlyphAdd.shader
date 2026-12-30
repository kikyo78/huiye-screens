// One letter of the glyph atlas, added onto a page (its coverage in r, times the vertex colour): XmasSidePage's snow in the side screen's sky band.
Shader "Xmas3D/GlyphAdd"
{
    Properties { _MainTex ("Glyphs", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; float4 c : COLOR; };
            V vert(A a) { V o; o.h = UnityObjectToClipPos(a.p); o.uv = a.uv; o.c = a.c; return o; }
            float4 frag(V i) : SV_Target { return float4(tex2D(_MainTex, i.uv).r * i.c.rgb, 0); }
            ENDHLSL
        }
    }
}
