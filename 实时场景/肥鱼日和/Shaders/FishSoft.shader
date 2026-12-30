// 有一点透的东西和缎面：米、米饭（暗部透出暖色，别像泡沫粒）、丝带（宽而软的横向高光，别像漆皮）。厨房用，受同一套灯：主光、附加灯、环境探针。
Shader "DaFeiYu/Soft"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base", 2D) = "white" {} [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {} _BumpScale ("Normal scale", Float) = 1
        _MetallicGlossMap ("Smoothness (A)", 2D) = "white" {} _Smooth ("光滑度倍数", Range(0, 1)) = .5
        _OcclusionMap ("AO", 2D) = "white" {} _Occlusion ("AO 强度", Range(0, 1)) = 1
        _Wrap ("明暗交界的宽度", Range(0, 1)) = .3 _Scatter ("暗部透出来的颜色", Color) = (0, 0, 0, 1) _Through ("逆光透过", Range(0, 2)) = 0
        _Thread ("缎面高光", Range(0, 2)) = 0 _ThreadPow ("缎面高光宽窄", Range(2, 64)) = 12 _Sheen ("掠射边的绒光", Color) = (0, 0, 0, 1)
        _Dim ("压暗（倒米时米流身后那一条用）", Range(0, 1)) = 0 _Env ("窗或灯当成一盏软灯，照出明暗和缎面高光", Range(0, 2)) = 0 _Probe ("点位（_FishSH）", Float) = 0 _Oil ("软灯高光多放大几倍（米的油光）", Range(0, 16)) = 0 _Thin ("透光：薄的地方从背面透过来", Range(0, 4)) = 0 _NightUp ("熟饭夜里：漫反射补回多少（灯色收淡、油光压低也跟着它）", Range(0, 2)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); TEXTURE2D(_MetallicGlossMap); TEXTURE2D(_OcclusionMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor, _Scatter, _Sheen; float _BumpScale, _Smooth, _Occlusion, _Wrap, _Through, _Thread, _ThreadPow, _Dim, _Probe, _Env, _Oil, _Thin, _NightUp;
        CBUFFER_END
        struct A { float4 v : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 0 Comp Always Pass Zero }   // 同 FishEnv：挡住她的地方，眉毛不透出来
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FishRoom.hlsl"
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float4 n : TEXCOORD2; float4 t : TEXCOORD3; };   // n.w：压暗多少
            V vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a); V o; o.w = TransformObjectToWorld(a.v.xyz); o.h = TransformWorldToHClip(o.w); o.uv = TRANSFORM_TEX(a.uv, _BaseMap);
                float x = roomPos(o.w).x; o.n = float4(TransformObjectToWorldNormal(a.n), _Dim * exp2(-70 * x * x));   /* 米流在 x = 0 落下：只暗它身后一条，离开 19 毫米减半 */ o.t = float4(TransformObjectToWorldDir(a.t.xyz), a.t.w * GetOddNegativeScale()); return o;
            }
            float3 base, spec; float gloss;
            void Add(Light l, float3 N, float3 T, float3 V, inout float3 d, inout float3 s)
            {
                float3 c = l.color * l.distanceAttenuation, L = l.direction, H = normalize(L + V); float nl = dot(N, L), w = saturate((nl + _Wrap) / (1 + _Wrap)) * l.shadowAttenuation;
                d += c * (w + _Scatter.rgb * (1 - w) * saturate(nl * .5 + .5) + _Scatter.rgb * _Through * pow(saturate(dot(V, -normalize(L + N * .35))), 4));   // 照不到的地方：光从里面透过来，带 _Scatter 的颜色
                float a = max((1 - gloss) * (1 - gloss), .02), nh = saturate(dot(N, H)), q = nh * nh * (a * a - 1) + 1; s += c * w * (.04 * a * a / (4 * q * q * max(.1, saturate(dot(L, H))) * max(.1, a)));
                float th = dot(T, H); s += c * l.shadowAttenuation * saturate(nl * 1.2 + .25) * _Thread * pow(sqrt(saturate(1 - th * th)), _ThreadPow) * (base * .8 + .06);   // 缎面：经线方向拉长的一条软高光，颜色跟着布走
            }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N0 = normalize(i.n.xyz) * (front ? 1 : -1), T = normalize(i.t.xyz), B = cross(N0, T) * i.t.w; float3 m = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv), _BumpScale);
                float3 N = normalize(m.x * T + m.y * B + m.z * N0), V = GetWorldSpaceNormalizeViewDir(i.w); if (unity_OrthoParams.w > .5) V = UNITY_MATRIX_V[2].xyz;
                base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * (1 - i.n.w); gloss = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, i.uv).a * _Smooth;
                float ao = lerp(1, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, i.uv).r, _Occlusion); uint layers = GetMeshRenderingLayer(); float3 d = 0, s = 0; float up = _NightUp * _FishBack.z;   // 熟饭夜里：点位跟着锅一起压暗了，只剩暖橙的灯带，饭会又褐又亮
                Light l = GetMainLight(TransformWorldToShadowCoord(i.w), i.w, half4(1, 1, 1, 1), true, false); if (l.color.r > 1e-4) { l.color *= roomSun(roomPos(i.w)); l.shadowAttenuation *= ballSun(roomPos(i.w)); } /* 窗格乘在颜色上：透光、缎面那几项也不许在窗格外面带太阳 */ if (IsMatchingLightLayer(l, layers)) Add(l, N, T, V, d, s);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.h); uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light e = GetAdditionalLight(lightIndex, i.w, half4(1, 1, 1, 1), true); if (IsMatchingLightLayer(e, layers)) Add(e, N, T, V, d, s);
                LIGHT_LOOP_END
                #endif
                float3 p = roomPos(i.w), rn = roomDir(N), sky = roomSH((int)_Probe, rn); d += sky + _Scatter.rgb * roomSH((int)_Probe, -rn) * .5;
                // 窗（夜里是灯带、台灯）的软光：烘好的 SH 太匀，米粒和丝带没有起伏。亮度跟着这里的环境光走
                // 厨房夜里这盏软灯是灯带（米盒托底下、朝下照）：灯带发光面以上的东西（生米）照不到它，按夜的比例关掉（12-25 复看：米堆顶夜里有一片没来由的亮）。书桌 _FishTop.a 是 0，白天 _FishBack.z 是 0，都不变
                if (_Env > 0) { Light k = (Light)0; k.direction = normalize(mul(_FishKey.xyz, (float3x3)_FishToRoom)); k.color = _FishKeyCol.rgb * (lum(sky) * _FishKey.w * _Env * .25) * (1 - (_FishTop.a > 0 ? _FishBack.z * smoothstep(-.05, .05, p.y - _FishTop.a) : 0)); k.distanceAttenuation = k.shadowAttenuation = 1; float3 s0 = s; Add(k, N, T, V, d, s); s = s0 + (s - s0) * (1 + lerp(_Oil, min(_Oil, 3), saturate(up * 2)));   // _Oil 只放大高光，漫反射不动
                    if (_Thin > 0) { float thk = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, i.uv).g, bk = saturate(.5 - .5 * dot(N, k.direction)); d += k.color * _Scatter.rgb * (_Thin * bk * bk * (1 - .7 * thk)) / _Env; } }
                float3 top = topLight(p, rn); top = lerp(top, lum(top), lerp(.30, .70, saturate(up * 2)) * (1 - saturate(_Thread))); d += top + _Scatter.rgb * topLight(p, float3(0, 1, 0)); s += top * _Thread * .5 * base; /* 灯带从上面照下来，米粒里头也透一点 */
                float rim = pow(1 - saturate(dot(N, V)), 3);
                d *= 1 + up; return float4(base * d * ao + s * ao + _Sheen.rgb * rim * (sky + .25 * d) * ao, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(A a) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a); float3 p = TransformObjectToWorld(a.v.xyz), n = TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
                #else
                float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A a) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(a); return TransformObjectToHClip(a.v.xyz); }
            half frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
