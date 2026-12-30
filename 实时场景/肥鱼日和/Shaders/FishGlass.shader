// 透明件：窗玻璃（淡淡的反射，下雨时有水痕）、米盒（透明塑料：正面几乎看不见，边上发亮）、提灯的磨砂罩（自己发光，中间亮、边上暗）。
Shader "DaFeiYu/Glass"
{
    Properties
    {
        [MainTexture] _BaseMap ("底色", 2D) = "white" {} [MainColor] _BaseColor ("乘色", Color) = (1, 1, 1, 1) [NoScaleOffset][Normal] _BumpMap ("法线", 2D) = "bump" {}
        _Alpha ("正面挡多少", Range(0, 1)) = .06 _Edge ("侧边挡多少", Range(0, 1)) = .55 _Rough ("粗糙", Range(0, 1)) = .08 _Refl ("反射", Range(0, 3)) = 1
        [HDR] _Emit ("自发光", Color) = (0, 0, 0, 1) _EmitGroup ("跟哪组灯", Float) = 0 _Frost ("提灯的磨砂罩：底色贴图当灯芯的明暗（中间白热、边上橙），占多少", Range(0, 1)) = 0
        _Cup ("杯子：杯沿挡多少、吸管挡多少、杯沿在贴图 v 多少以下、吸管在 v 多少以上", Vector) = (0, 0, 0, 2) _FresMax ("掠射时的反射最多到多少", Range(0, 1)) = 1 _Soak ("杯沿兜住台灯多少光", Range(0, 1)) = 0 _Haze ("杯子：夜里杯壁上那层灰雾留几成（杯沿、吸管不动）", Range(0, 1)) = 1
        _Rain ("雨痕", Range(0, 1)) = 0 _Probe ("点位", Float) = 0 [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" } Cull [_Cull] ZWrite Off Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FishRoom.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST, _BaseColor, _Emit, _Cup; float _FresMax, _Soak, _Haze, _Alpha, _Edge, _Rough, _Refl, _EmitGroup, _Frost, _Rain, _Probe, _Cull; CBUFFER_END
            float4 _FishWind;   // w 雨量
            struct A { float4 v : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; };
            V vert(A a) { UNITY_SETUP_INSTANCE_ID(a); V o; o.w = TransformObjectToWorld(a.v.xyz); o.h = TransformWorldToHClip(o.w); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); o.n = TransformObjectToWorldNormal(a.n); o.t = float4(TransformObjectToWorldDir(a.t.xyz), a.t.w * GetOddNegativeScale()); return o; }
            // 改自 Hash without Sine，Copyright (c) 2014 David Hoskins，MIT License，https://www.shadertoy.com/view/4djSRW
            float hash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float streak(float2 q)   // 一列列往下淌的水痕，x 横、y 高（房间局部）
            {
                float c = floor(q.x * 26), h = hash(float2(c, 7)), k = hash(float2(c, 31)), g = hash(float2(c, 57)); q *= float2(26, lerp(2.2, 6.5, k)); float y = q.y + _FishWind.x * (round((.35 + h) * 628.3185) / 628.3185) + h * 9; float f = frac(y), x = abs(frac(q.x) - .5 + (g - .5) * .6 + .03 * sin(q.y * 1.3 + h * 6)), w = lerp(.045, .11, g * k + .3 * h); return step(h, _FishWind.w * .8) * lerp(.45, 1, k) * smoothstep(w, w * .1, x) * smoothstep(0, .08, f) * smoothstep(1, .2, f);
            }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N0 = normalize(i.n) * (front ? 1 : -1), T = i.t.xyz, B = cross(N0, T) * i.t.w, b = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv)), N = normalize(b.x * T + b.y * B + b.z * N0);
                float3 V = unity_OrthoParams.w > .5 ? UNITY_MATRIX_V[2].xyz : GetWorldSpaceNormalizeViewDir(i.w), p = roomPos(i.w), n = roomDir(N); float nv = saturate(dot(N, V)), f = min(.04 + .96 * pow(1 - nv, 5), _FresMax), side = pow(1 - nv, 2.2);
                float4 bm = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv), tx = lerp(bm, 1, _Frost) * _BaseColor; float lip = _Cup.x * smoothstep(.5, .8, N0.y) * step(i.uv.y, _Cup.z), straw = _Cup.y * step(_Cup.w, i.uv.y) * lerp(.14, 1, 1 - nv);   // 杯沿朝上的那一圈、吸管：玻璃厚的地方看得见。别的玻璃 _Cup 是 0
                float a = max(lerp(_Alpha, _Edge, side), max(lip, straw)); float3 d = roomSH((int)_Probe, n) + _FishLampW.rgb * (_Soak * (lip + .8 * straw)), s = 0; Light sun = GetMainLight(); if (!IsMatchingLightLayer(sun, GetMeshRenderingLayer())) sun.color = 0; sun.color *= smoothstep(.004, .02, max(sun.color.r, sun.color.b));   // 强度低于 1/256 的灯会被引擎整盏剔掉：在那之前先淡到零，不然玻璃上的反光会突然断一下
                float lit = sun.color.r > 1e-4 ? roomSun(p) : 0; d += sun.color * lit * (.35 + .65 * saturate(dot(N, sun.direction))); s += sun.color * lit * ggx(N, V, sun.direction, max(_Rough, .12)) * .04;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.h); uint layers = GetMeshRenderingLayer(), pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount) Light l = GetAdditionalLight(lightIndex, i.w); if (IsMatchingLightLayer(l, layers)) { float3 e = l.color * l.distanceAttenuation; d += e * (.3 + .7 * saturate(dot(N, l.direction))); s += e * ggx(N, V, l.direction, max(_Rough, .12)) * .04; } LIGHT_LOOP_END
                #endif
                if (_Cup.x > 0) s = min(s, _FresMax);   // 杯沿的圆角比一个像素还细，灯的高光落在上面也是一串小点，和掠射反射一样封顶
                if (_Rain > 0) { float w = streak(p.xy) * _Rain * lerp(1, .16, _FishBack.z); a += w * .25; s += w * lerp(d, lum(d) * float3(.7, .9, 1.3), max(_FishBack.z, .7)) * .22; }   // 夜里水痕只映一点冷光，不然把台灯光整个吃进去，像流星
                float3 e = _Emit.rgb * (_EmitGroup > .5 ? _FishGlow[(int)_EmitGroup].rgb : 1) ; if (_Frost > 0) { float k = saturate((bm.r - .05) * 1.06); k *= k; e *= lerp(1, lerp(float3(.30, .095, .012), float3(1.25, 1.12, .90), k), _Frost); }   // 灯罩是平板，按视角算明暗整面一样亮；改用环境组画好的四格发光图
                float dim = _Rain > 0 ? lerp(1, .25, _FishBack.z) : 1;   // 窗玻璃夜里少映一点屋里的暖光，不然窗外的深蓝被染成紫的
                if (_Cup.x > 0) d *= lerp(1, max(_Haze, saturate((lip + straw) * 10)), _FishBack.z * saturate(2 * lum(_FishLampW.rgb)));   // 夜里台灯和天光在杯壁上铺一层灰，茶看着闷：只减这一层，反射和水珠不动
                float3 rr = roomRefl(p, reflect(-roomDir(V), n), _Rough); if (_Rain > 0) rr = min(rr, lerp(100, .6, _FishBack.z));   // 反射图一格太粗，提灯映在窗上糊成一大团粉光：夜里封顶
                return float4((tx.rgb * d * a + (rr * f + s) * _Refl) * dim + e, saturate(a + f * .5));
            }
            ENDHLSL
        }
    }
}
