// The falling snow's own material (落雪): it draws nothing into the eye's colour picture (ColorMask 0), so the flakes leave no blocks in the under layer.
// It is there so that the particle system builds its billboards for the eye every frame; XmasView then draws the same particles into the id target
// (XmasNormals pass 2, look id 18), and XmasAscii turns a cell with a flake into a snow letter.
Shader "Xmas3D/Flake"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ColorMask 0 ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
