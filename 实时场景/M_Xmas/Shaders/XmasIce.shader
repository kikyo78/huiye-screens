// The ice of the lake: nearly black (base .004/.006/.012, metallic .35, roughness .05), so what shows is the mirror image of the box above it.
// _XIceReflection: the mirrored camera's picture (XmasView.Mirror), half size, its mip levels as a slight blur; Schlick fresnel with F0 of that material.
Shader "Xmas3D/Ice"
{
    Properties { _Base ("Base", Color) = (.004, .006, .012, 1) _F0 ("F0", Float) = .027 _Blur ("Blur (mip level)", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_XIceReflection); SAMPLER(sampler_XIceReflection);
        CBUFFER_START(UnityPerMaterial) float4 _Base; float _F0, _Blur; CBUFFER_END
        float4x4 _XIceToB; float4 _XIceOrigin, _XIceAxis, _XIceDip, _XIceDipA;   // globals from XmasView: the tower's foot keeps the mirror dark in a ring (Blender's SSR saw nothing of the rooms there)
        float Dip(float3 w)
        {
            if (_XIceDip.x <= 0) return 1;
            float3 b = mul((float3x3)_XIceToB, w - _XIceOrigin.xyz); float2 rel = b.xy - _XIceAxis.xy; float rr = length(rel), phi = degrees(atan2(rel.y, rel.x) - _XIceAxis.z); phi -= 360 * floor((phi + 180) / 360);
            float wR = 1 - smoothstep(_XIceDip.y, _XIceDip.z, rr), wA = smoothstep(_XIceDipA.x, _XIceDipA.x + _XIceDipA.z, phi) * (1 - smoothstep(_XIceDipA.y - _XIceDipA.z, _XIceDipA.y, phi));
            float wH = smoothstep(9, 16, phi) * (1 - smoothstep(29, 36, phi));
            return 1 - _XIceDip.x * wR * wA * (1 - _XIceDipA.w * wH);
        }
        float4 _XIceSheen;   // live only (XmasView; 0 = off): (gain, how far the band has come 0..1, width m, 0)
        float Sheen(float3 w)   // a soft band of moonlight square to the view, from behind the tower towards you
        {
            if (_XIceSheen.x <= 0) return 0;
            float3 b = mul((float3x3)_XIceToB, w - _XIceOrigin.xyz); float s = dot(b.xy - _XIceAxis.xy, float2(cos(_XIceAxis.z), sin(_XIceAxis.z)));   // m along the view from the tower's axis, + towards the eye
            float q = (s - lerp(-4.5, 4.2, _XIceSheen.y)) / _XIceSheen.z; return _XIceSheen.x * exp(-q * q);   // starts and ends off the ice: no pop when it wraps
        }
        struct A { float4 p : POSITION; float3 n : NORMAL; };
        struct V { float4 h : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
        V vert(A a) { V o; o.w = TransformObjectToWorld(a.p.xyz); o.h = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(a.n); return o; }
        ENDHLSL
        Pass
        {
            Name "Ice" Tags { "LightMode" = "UniversalForward" } Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target
            {
                float c = saturate(abs(dot(normalize(i.n), normalize(GetWorldSpaceViewDir(i.w))))), F = _F0 + (1 - _F0) * pow(1 - c, 5);
                float3 r = SAMPLE_TEXTURE2D_LOD(_XIceReflection, sampler_XIceReflection, GetNormalizedScreenSpaceUV(i.h), _Blur).rgb;
                return half4(_Base.rgb * _GlossyEnvironmentColor.rgb + (r + Sheen(i.w) * float3(.75, .83, 1)) * F * Dip(i.w), 1);   // Sheen 0: exactly r * F * Dip as before
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
