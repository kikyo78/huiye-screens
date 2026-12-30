// The eye's passes of the music box, as Blender made them, drawn by XmasView.Outlines into two targets that share nd's depth:
//   SV_Target0 = nd: normals in Blender's world (z up) as n * .5 + .5, and the distance from the eye mapped 55..95 -> 1..0.05,
//                both saved through Blender's colour curve (XmasLook.hlsl); nothing drawn (the sky) stays 0. Read by the outline rule.
//   SV_Target1 = eyeX: (look id, distance from the eye - 60 m, height m = Unity y - _XFloorY, light phase 0..1), cleared to 0.
//                The box is 69..80 m away, so G = 0 means nothing was drawn. Read (never resolved) by XmasAscii pass 4.
// Passes (XmasView draws them in the order 0, 1, 2): 0 geometry (both targets), 1 the moon halo (ids only), 2 flakes (ids only; snow falling in the box, in front of the halo);
//         3..5 the same three for the fallback without MSAA ids (XmasView.msIds off): eyeX alone, as SV_Target0, with its own depth.
Shader "Xmas3D/Normals"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "XmasLook.hlsl"
    float4x4 _XVP, _XToBlender; float3 _XEye; float _XFace, _XFloorY;   // face: +1 or -1, which way SV_IsFrontFace counts when the picture is drawn upside down
    float4 _XSnowMin, _XSnowMax;                                         // the glass box's inside in Unity's world: flakes outside it are not drawn
    float _XId;                                                          // the look id of the material: per draw (MaterialPropertyBlock, DrawMesh) or global (DrawRenderer)
    struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 ph : TEXCOORD2; float4 c : COLOR; };   // uv: the halo's disc; ph.x: per-bulb phase (XmasView.Phased); c.r: a flake's random 0..1 (particle colour)
    struct V { float4 h : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float2 uv : TEXCOORD2; nointerpolation float2 ph : TEXCOORD3; nointerpolation float fr : TEXCOORD4; };
    struct O { float4 n : SV_Target0; float4 x : SV_Target1; };
    V vert(A a) { V o; o.w = TransformObjectToWorld(a.p.xyz); o.h = mul(_XVP, float4(o.w, 1)); o.n = TransformObjectToWorldNormal(a.n); o.uv = a.uv; o.ph = a.ph; o.fr = a.c.r; return o; }
    float4 Outline(V i, bool front)
    {
        float3 n = normalize(i.n) * (front ? _XFace : -_XFace); n = mul((float3x3)_XToBlender, n);   // the back of a face shows the normal turned round, as in Blender
        float d = clamp(1 + (length(i.w - _XEye) - 55) * (.05 - 1) / (95 - 55), .05, 1);
        return float4(Look(n * .5 + .5), Look1(d));
    }
    float4 Ids(V i) { return float4(_XId, length(i.w - _XEye) - 60, i.w.y - _XFloorY, (_XId == 1 || _XId == 15) && i.ph.y > .5 ? (i.ph.y > 1.5 ? 1.02 : .02) + .96 * frac(i.ph.x) : 0)   /* a: 0 steady light, .02..98 fir bulb phase, 1.02..1.98 garland phase */; }
    float4 HaloIds(V i)   // the halo's strength 7 (1 - r)^2.6 (XmasHalo.shader): the core (>= 1) is the moon, the rest of the disc only where it is bright enough (pass 4)
    {
        float r = length(i.uv * 2 - 1); if (r >= 1) discard;
        float s = 7 * pow(saturate(1 - r), 2.6);
        return float4(s >= 1 ? 14 : 17, 0, 0, 0);   // distance and height 0: no fog, as in Blender's passes
    }
    ENDHLSL

    SubShader
    {
        Pass   // 0: geometry: outlines and ids
        {
            Name "Outline"
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            O frag(V i, bool front : SV_IsFrontFace) { O o; o.n = Outline(i, front); o.x = Ids(i); return o; }
            ENDHLSL
        }
        Pass   // 1: the moon halo, drawn after the geometry and before the flakes: ids only, no outlines (target 0 masked), hides nothing
        {
            Name "HaloId"
            ZWrite Off ZTest LEqual Cull Off ColorMask 0 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            O frag(V i) { O o; o.n = 0; o.x = HaloIds(i); return o; }
            ENDHLSL
        }
        Pass   // 2: flakes (snow inside the box): only a flag in eyeX.a = 2 + the flake's random (the surface behind keeps its id, distance and height); no outlines, no depth
        {
            Name "IdOnly"
            ZWrite Off ZTest LEqual Cull Off ColorMask 0 0 ColorMask A 1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            O frag(V i) { if (any(i.w < _XSnowMin.xyz) || any(i.w > _XSnowMax.xyz)) discard; O o; o.n = 0; o.x = float4(0, 0, 0, 2 + saturate(i.fr)); return o; }   // a: flake flag + its random, for its letter
            ENDHLSL
        }
        Pass   // 3: fallback, geometry into eyeX alone
        {
            Name "IdSolo"
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { return Ids(i); }
            ENDHLSL
        }
        Pass   // 4: fallback, the halo into eyeX alone
        {
            Name "HaloSolo"
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { return HaloIds(i); }
            ENDHLSL
        }
        Pass   // 5: fallback, flakes into eyeX alone
        {
            Name "IdOnlySolo"
            ZWrite Off ZTest LEqual Cull Off ColorMask A
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target { if (any(i.w < _XSnowMin.xyz) || any(i.w > _XSnowMax.xyz)) discard; return float4(0, 0, 0, 2 + saturate(i.fr)); }
            ENDHLSL
        }
    }
}
