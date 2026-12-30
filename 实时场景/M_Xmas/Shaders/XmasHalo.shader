// The moon's halo as parts/scenery.py _moon() made it in Blender: an emission disc, colour (.75, .83, 1), strength 7 * (1 - r)^2.6,
// r the distance from its centre (spherical gradient of the object coordinates; the disc's UVs are those coordinates * .5 + .5).
// Drawn before the glass, so the frosted panel in front of it darkens it as in Blender: with Blender's own numbers it matches 目标_3D.png.
// (glTF's version of it, a texture with alpha, fades far too fast.)
Shader "Xmas3D/Halo"
{
    Properties { _Colour ("Colour (linear, as Blender has it)", Vector) = (.75, .83, 1, 0) _Strength ("Strength", Float) = 7 _Power ("Fall-off", Float) = 2.6 }   // a Color property would be taken for sRGB
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Halo" Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Colour; float _Strength, _Power; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A a) { V o; o.h = TransformObjectToHClip(a.p.xyz); o.uv = a.uv; return o; }
            half4 frag(V i) : SV_Target { return half4(_Colour.rgb * _Strength * pow(saturate(1 - length(i.uv * 2 - 1)), _Power), 1); }   // opaque, as Blender's emission shader is
            ENDHLSL
        }
    }
}
