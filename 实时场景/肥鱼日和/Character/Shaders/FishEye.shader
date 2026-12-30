// 大肥鱼眼睛、睫毛、眉、嘴（Expressions 件）与透眉。P09 EyeComposite 的移植。
// 两个 Pass 都由 FishCharPasses 在不透明之后注入（排在她的线条后面）；URP 自己不画（没有 UniversalForward / ShadowCaster）。
Shader "DaFeiYu/FishEye" {
    Properties {
        [NoScaleOffset] _MainTex("D     Painted base", 2D) = "white" {}
        [NoScaleOffset] _LUT("Palette LUT 32",2D)="white"{}
        [NoScaleOffset] _EyeControl("Eye coverage",2D)="white"{}
        [NoScaleOffset] _FaceLight("Face lighting",2D)="white"{}
        [HideInInspector] _Layer("Layer",Float)=0
        [HideInInspector] _InkTest("Test",Float)=8
        [HideInInspector] _InkMask("Self stencil",Float)=96
        [HideInInspector] _Class("Stencil",Float)=0
        [HideInInspector] _ClassMask("Stencil write bits",Float)=96
        [HideInInspector] _Culling("Surface culling",Float)=2
        [HideInInspector] _DistanceComp("Distance compensation",Float)=.68
        _IrisValue("Iris brightness",Range(.80,1.25))=1
        [HideInInspector] _DarkInk("Navy seam",Color)=(.128,.12,.231,1)
        [HideInInspector] _BlueInk("Indigo ink",Color)=(.145,.15,.292,1)
        [HideInInspector] _SkinInk("Cheek ink",Color)=(.48,.27,.285,1)
        [HideInInspector] _LaceInk("Lace ink",Color)=(.514,.348,.35,1)
        _Tint("Tint", Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Name "EYES" Tags { "LightMode"="WhaleEyes" }
            ColorMask RGB Cull Back ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            Stencil { Ref 32 ReadMask 32 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex eyeVertex
            #pragma fragment eyes
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _LIGHT_FALLOFF_QUADRATIC
            #define FISH_EYE_LAMP
            #include "FishCelInk.hlsl"
            ENDHLSL
        }
        Pass {
            Name "PROFILE_BROW" Tags { "LightMode"="WhaleBrow" }
            ColorMask RGB Cull Back ZWrite Off ZTest Greater Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 64 ReadMask 64 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex surfaceVertex
            #pragma fragment brow
            #include "FishCelInk.hlsl"
            ENDHLSL
        }
    }
    Fallback Off
}
