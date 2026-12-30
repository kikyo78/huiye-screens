// 大肥鱼角色主着色器（URP 17.7 Forward+ / Linear）。P09 PaintedCel 的移植。
// URP 自己画：COLOR（UniversalForward）、ShadowCaster、DepthOnly、DepthNormals。
// FishCharPasses 注入（经测试台 FishPasses 排队；同一次相机渲染里、读写相机自己的深度/模板）：WhaleLockID、WhaleProtect、WhaleInk、WhaleLockSep、WhaleFringe、WhaleGlaze。
// 模板位：16 鲸尾画过的地方（只有鲸尾写，别的件不清），32 脸皮，64 头发。各材质用 SetShaderPassEnabled 关掉用不着的注入 Pass。
Shader "DaFeiYu/FishCel" {
    Properties {
        [NoScaleOffset] _MainTex("D     Painted base", 2D) = "white" {}
        [NoScaleOffset] _SurfaceN("N     Direction and gloss",2D)="gray"{}
        [NoScaleOffset] _RegionsM("M     Shading regions",2D)="white"{}
        [NoScaleOffset] _AccentsA("A     Glints and rim",2D)="white"{}
        [NoScaleOffset] _Ramp("Toon ramp",2D)="white"{}
        [NoScaleOffset] _LUT("Palette LUT 32",2D)="white"{}
        [NoScaleOffset] _EyeControl("Eye coverage",2D)="white"{}
        [NoScaleOffset] _FaceLight("Face lighting",2D)="white"{}
        [NoScaleOffset] _HairInk("Painted hair guides",2D)="black"{}
        [NoScaleOffset] _TemplePigment("Temple brushwork",2D)="white"{}
        [NoScaleOffset] _TideHair("Back locks / Tide",2D)="white"{}
        [NoScaleOffset] _ShellLace("Auricle / scallop",2D)="white"{}
        [NoScaleOffset] _FlukePigment("Flukes / leaf paint",2D)="white"{}
        [NoScaleOffset] _FinT("Fin transmission",2D)="gray"{}
        [Enum(Costume,0,Hair,1,Face,2,Fins,3)] _Layer("Layer",Float)=0
        [HideInInspector] _InkTest("Test",Float)=8
        [HideInInspector] _InkMask("Self stencil",Float)=96
        [HideInInspector] _Class("Stencil",Float)=0
        [HideInInspector] _ClassMask("Stencil write bits: 112 tail, 96 others",Float)=96
        [Enum(UnityEngine.Rendering.CullMode)] _Culling("Surface culling",Float)=2
        _DistanceComp("Distance compensation",Range(0,1))=.68
        [HideInInspector] _IrisValue("Iris brightness",Float)=1
        _DarkInk("Navy seam",Color)=(.128,.12,.231,1)
        _BlueInk("Indigo ink",Color)=(.145,.15,.292,1)
        _SkinInk("Cheek ink",Color)=(.48,.27,.285,1)
        _LaceInk("Lace ink",Color)=(.514,.348,.35,1)
        _Tint("Tint", Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }

        Pass {
            Name "COLOR" Tags { "LightMode"="UniversalForward" }
            Cull [_Culling] ZTest LEqual ZWrite On
            Stencil { Ref [_Class] WriteMask [_ClassMask] Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex surfaceVertex
            #pragma fragment painted
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _LIGHT_FALLOFF_QUADRATIC
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "FishCelColor.hlsl"
            ENDHLSL
        }

        Pass {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Culling]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex castVertex
            #pragma fragment castPixel
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "FishCelCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct castIn { float4 vertex:POSITION; float3 normal:NORMAL; float4 tangent:TANGENT; };
            float4 castVertex(castIn v):SV_POSITION {
                float3 p=TransformObjectToWorld(v.vertex.xyz);
                float3 n=TransformObjectToWorldNormal(clothNormal(v.normal,v.tangent));
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-p);
            #else
                float3 l=_LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,l)));
            }
            half4 castPixel():SV_Target { return 0; }
            ENDHLSL
        }

        Pass {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Culling]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex depthVertex
            #pragma fragment depthPixel
            #include "FishCelCore.hlsl"
            float4 depthVertex(appdata_whale v):SV_POSITION { return clipOf(v.vertex.xyz); }
            half depthPixel(float4 pos:SV_POSITION):SV_Target { return pos.z; }
            ENDHLSL
        }

        Pass {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Culling]
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex normalVertex
            #pragma fragment normalPixel
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "FishCelCore.hlsl"
            struct nOut { float4 pos:SV_POSITION; float3 n:TEXCOORD0; };
            nOut normalVertex(appdata_whale v){ nOut o; o.pos=clipOf(v.vertex.xyz); o.n=TransformObjectToWorldNormal(clothNormal(v.normal,v.tangent)); return o; }
            half4 normalPixel(nOut i,bool front:SV_IsFrontFace):SV_Target {
                float3 n=normalize(i.n)*(front?1:-1);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct=PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
            #else
                return half4(n,0);
            #endif
            }
            ENDHLSL
        }

        Pass {
            Name "WHALE_LOCKID" Tags { "LightMode"="WhaleLockID" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex lockMaskVertex
            #pragma fragment lockMaskPixel
            #include "FishCelInk.hlsl"
            ENDHLSL
        }

        Pass {
            Name "WHALE_PROTECT" Tags { "LightMode"="WhaleProtect" }
            Cull Back ColorMask 0 ZTest Equal ZWrite Off
            Stencil { Ref 32 ReadMask 96 WriteMask 32 Comp Equal Pass Zero }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex cheekVertex
            #pragma fragment protectRim
            #include "FishCelInk.hlsl"
            ENDHLSL
        }

        Pass {
            Name "WHALE_SILHOUETTE" Tags { "LightMode"="WhaleInk" }
            ColorMask RGB Cull Front ZTest LEqual ZWrite On
            Stencil { Ref 0 ReadMask [_InkMask] WriteMask 0 Comp [_InkTest] Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex edgeVertex
            #pragma fragment edge
            #include "FishCelInk.hlsl"
            ENDHLSL
        }

        Pass {
            Name "WHALE_LOCK_SEP" Tags { "LightMode"="WhaleLockSep" }
            ColorMask RGB Cull Front ZTest LEqual ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 96 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex lockVertex
            #pragma fragment lockPixel
            #include "FishCelInk.hlsl"
            ENDHLSL
        }

        Pass {
            Name "WHALE_FRINGE" Tags { "LightMode"="WhaleFringe" }
            ColorMask RGB Cull Off ZTest LEqual ZWrite Off
            Stencil { Ref 32 ReadMask 96 WriteMask 96 Comp Equal Pass Zero }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex contactVertex
            #pragma fragment contactPixel
            #include "FishCelInk.hlsl"
            ENDHLSL
        }

        Pass {
            Name "WHALE_GLAZE" Tags { "LightMode"="WhaleGlaze" }
            ColorMask RGB Cull Back ZWrite Off ZTest Equal Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 64 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex surfaceVertex
            #pragma fragment veil
            #include "FishCelInk.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
