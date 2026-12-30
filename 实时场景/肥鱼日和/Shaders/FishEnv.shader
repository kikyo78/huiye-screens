// 环境和道具：合成好的光照贴图（_FISH_LM，第二套 UV 就是图集坐标）或点位 SH + 实时太阳（软阴影 × 窗格 × 两层叶影）+ 盒投影反射 + 台灯。
// 台灯：墙和桌子的光已经烘在 _FishLampLM 里，实时那盏灯只拿它的影子（只有她和会动的道具投影）和高光；没进贴图的道具直接吃实时灯。
Shader "DaFeiYu/Env"
{
    Properties
    {
        [MainTexture] _BaseMap ("底色", 2D) = "white" {} [MainColor] _BaseColor ("乘色", Color) = (1, 1, 1, 1)
        [NoScaleOffset][Normal] _BumpMap ("法线", 2D) = "bump" {} _BumpScale ("法线强度", Range(0, 3)) = 1
        [NoScaleOffset] _MaskMap ("R 金属 G AO A 光滑", 2D) = "white" {} _Metal ("金属倍数", Range(0, 1)) = 1 _Occlusion ("AO 强度", Range(0, 1)) = 1
        _SmoothLo ("光滑：贴图 0", Range(0, 1)) = 0 _SmoothHi ("光滑：贴图 1", Range(0, 1)) = 1 _Spec ("反射强度", Range(0, 2)) = 1 _Warm ("间接光的偏色：正 = 往蜜色带（木头的暗部），负 = 白天往浅灰蓝带（灰泥墙）", Range(-1, 1)) = 0
        _Night ("夜里补光：书、搁板、树桩、绿萝用，免得成黑剪影", Color) = (0, 0, 0, 1) _Studio ("棚子反射：金属换成它，釉面和漆面加一层", Range(0, 6)) = 0 _Pillow ("一张贴图里几块砖（砖面微微鼓，反光落在靠窗那一侧；0 = 不是砖）", Float) = 0
        _Wrap ("布：明暗过渡放软（光绕过去多少）", Range(0, 1)) = 0 _Bleach ("太阳照到的地方往白里收多少（上过漆的木头）", Range(0, 1)) = 0 _Silver ("往灰里收多少：银色的金属别照成木头色", Range(0, 1)) = 0
        _Through ("逆光透过来的颜色（叶子）", Color) = (0, 0, 0, 1) _Cutoff ("镂空", Range(0, 1)) = 0
        [HDR] _Emit ("自发光", Color) = (0, 0, 0, 1) _EmitGroup ("自发光跟哪组灯（_FishGlow 的下标，0 = 一直亮）", Float) = 0
        _Soak ("茶、冰、柠檬：台灯从里面透出来多少（占台灯那一层的几成），a = 从多高往上才算", Vector) = (0, 0, 0, 0)
        _Brew ("茶、冰、柠檬夜里：离台灯远的一侧透光留几成、近的一侧几倍、表面反射留几成、远的一侧颜色往深里走多少（全 0 = 不管）", Vector) = (0, 0, 0, 0)
        _Probe ("没进贴图时用哪个点位的 SH", Float) = 0 _Top ("灯带直照乘多少（厨房，没进贴图的道具）", Range(0, 2)) = 1
        [Toggle(_FISH_LM)] _UseLM ("有光照贴图", Float) = 0 [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); TEXTURE2D(_MaskMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor, _Through, _Emit, _Soak, _Brew; float _BumpScale, _Metal, _Occlusion, _SmoothLo, _SmoothHi, _Spec, _Cutoff, _EmitGroup, _Probe, _UseLM, _Cull, _Warm, _Studio, _Pillow, _Wrap, _Bleach, _Silver, _Top; float4 _Night;
        CBUFFER_END
        struct A { float4 v : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float2 lm : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
        // 没有材质用镂空，三个 Pass 都不 clip：编进了 clip 的着色器，显卡不敢提前写深度（_Cutoff 留着没接，要用镂空时另开关键字）
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode" = "UniversalForward" }
            Stencil { Ref 0 Comp Always Pass Zero }   // 挡在她前面的东西把她的模板清掉：不然眉毛会透过饭勺、门框画出来（FishEye 的透眉只认模板）
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _FISH_LM
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "FishRoom.hlsl"
            #define LAMP_BIT 16u   // FishView.LampBit：台灯那盏灯的渲染层多带这一位，这里靠它认出来
            struct V { float4 h : SV_POSITION; float4 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float4 t : TEXCOORD3; float k : TEXCOORD4; };   // k：1 / 这个面不带法线贴图时的 SH 亮度，逐顶点算就够
            V vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a); V o; o.w = TransformObjectToWorld(a.v.xyz); o.h = TransformWorldToHClip(o.w); o.uv = float4(TRANSFORM_TEX(a.uv, _BaseMap), a.lm);
                o.n = TransformObjectToWorldNormal(a.n); o.t = float4(TransformObjectToWorldDir(a.t.xyz), a.t.w * GetOddNegativeScale()); o.k = 1 / max(lum(roomSH((int)_Probe, roomDir(o.n))), 1e-4); return o;
            }
            float4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb * _BaseColor.rgb; float4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, i.uv.xy);
                float3 N0 = normalize(i.n) * (front ? 1 : -1), T = i.t.xyz, B = cross(N0, T) * i.t.w, b = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv.xy), _BumpScale), N = normalize(b.x * T + b.y * B + b.z * N0);
                float3 V = unity_OrthoParams.w > .5 ? UNITY_MATRIX_V[2].xyz : GetWorldSpaceNormalizeViewDir(i.w), p = roomPos(i.w), n = roomDir(N), n0 = roomDir(N0); int probe = (int)_Probe;
                float ao = lerp(1, m.g, _Occlusion), rough = 1 - lerp(_SmoothLo, _SmoothHi, m.a), metal = m.r * _Metal; uint layers = GetMeshRenderingLayer();
                // 间接光。有贴图的地方，法线起伏按 SH 在两个朝向上的比例补回来（灰泥、木纹在烘焙光里也看得出来）
                float3 gi, lamp = 0, spec = 0, glint = 0, f0 = lerp(.04, base, metal); float lampShadow = 1;
                #if defined(_FISH_LM)
                float ball = 1; UNITY_BRANCH if (p.y < .3) ball = ballShade(p, n0);   // 只有贴地的地方用得上
                gi = SAMPLE_TEXTURE2D_LOD(_FishLM, sampler_LinearClamp, i.uv.zw, 0).rgb * clamp(lum(roomSH(probe, n)) * i.k, .55, 1.6) * ball;
                #else
                gi = roomSH(probe, n) + topLight(p, n) * _Top;
                // 叶子（绿萝）：墙上那片灯带光（ledWash）同样照到它，正面朝灯带的吃满，背面按透光色透过来一点（12-25 复看：夜里叶子比身后的墙还暗，像亮墙上贴的剪影）。书桌和灯带关着时 _FishWash 是 0
                UNITY_BRANCH if (_Through.g > 0 && _FishWash.a > 0) { float3 d = normalize(float3(clamp(p.x, -_FishTopCut.y, _FishTopCut.y), _FishTop.a, _FishTopCut.x) - p); float f = dot(n, d); gi += ledWash(p) * _Top * (saturate(f) + _Through.rgb * saturate(-f)); }
                #endif
                gi = _Warm >= 0 ? lerp(gi, lum(gi) * float3(1.17, .955, .78), _Warm) : lerp(gi, lum(gi) * float3(.955, .995, 1.10), -_Warm * (1 - _FishBack.z) * (1 - .85 * _FishBack.y)); gi += _Night.rgb * (_FishBack.z * (.75 + .25 * n.y)); if (_Pillow > 0) gi = gi * _FishKeyCol.a + ledWash(p);   // 灯带下的瓷砖上亮下暗：灯带离墙 1.1 BU，烘出来的墙最亮处在灯带下面 0.6 BU，正下方反而暗；墙上的直照只给 ledWash 那一片（12-25 起不再加 topLight，它在最下面几排砖上是一层暖光）。墙和米分开管：夜里把墙单独压下去
                // 台灯和别的小灯
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.h); uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, i.w, half4(1, 1, 1, 1), true);
                    if (IsMatchingLightLayer(l, layers))
                    {
                        float3 e = l.color * (l.distanceAttenuation * l.shadowAttenuation); float nl = saturate((dot(N, l.direction) + _Wrap) / (1 + _Wrap));
                        #if defined(_FISH_LM)
                        if (l.layerMask & LAMP_BIT) { lampShadow = min(lampShadow, l.shadowAttenuation); glint += e * nl * ggx(N, V, l.direction, rough); continue; } lamp += e * nl;
                        #else
                        lamp += e * (nl + _Through.rgb * saturate(-dot(N, l.direction)));
                        #endif
                        spec += e * nl * ggx(N, V, l.direction, rough);
                    }
                LIGHT_LOOP_END
                #endif
                #if defined(_FISH_LM)
                float brew = _Brew.y > 0 ? _FishBack.z * saturate(2 * lum(_FishLampW.rgb)) * saturate((p.y - _Soak.a) * 40) : 0; float3 baked = 0;   // 夜里且台灯亮着才有：14 点、18 点是 0。冰、柠檬和杯垫并成一件，靠高度把杯垫排除
                if (_FishLampW.a > .5) { baked = SAMPLE_TEXTURE2D_LOD(_FishLampLM, sampler_LinearClamp, i.uv.zw, 0).rgb; lamp += baked * _FishLampW.rgb * lerp(.22, 1, max(lampShadow, brew)) * ball; }   // 茶的影子已经烘在这一层里，不再被自己的实时影子压一遍
                spec += glint * min(1, .45 * lum(base * lamp) / max(lum(glint * f0) * _Spec, 1e-5));   // 台灯在桌面上的反光不许比它脚下的光斑还抢：最多给这里加四成半
                #endif
                // 太阳
                float3 sun = 0; Light s = GetMainLight(0, i.w, half4(1, 1, 1, 1), false, false); if (!IsMatchingLightLayer(s, layers)) s.color = 0;   // 自己的太阳关着时，URP 会拿场景里别的平行光当主光（D9）
                if (s.color.r + s.color.b > 1e-4)
                {
                    float nl = (dot(N, s.direction) + _Wrap) / (1 + _Wrap), back = saturate(-nl);
                    if (nl > 0 || _Through.r + _Through.g > 0) { float3 e = s.color; float rs = roomSun(p); UNITY_BRANCH if (rs > 0) s.shadowAttenuation = MainLightShadow(TransformWorldToShadowCoord(i.w, false), i.w, half4(1, 1, 1, 1), _MainLightOcclusionProbes, true, false); e *= s.shadowAttenuation * rs * ballSun(p);   // 窗洞照不到的地方乘出来是 0，不用取阴影
                        if (_Pillow > 0) e *= tileShade(p); if (_Through.g > 0) e *= .72; sun = e * (saturate(nl) + _Through.rgb * back * 1.4); float g = ggx(N, V, s.direction, rough); if (_Studio > .5 && metal > .5) g = min(g, .9 / max(lum(e * f0) * _Spec, 1e-4));   // 叶子的底色提过两倍，太阳直晒时收到七成，别比同一束光下的白墙亮太多；内盖、碗、勺子上的太阳高光封顶，不然内盖中间一团白毛球（台灯的 _Studio 是 .16，不封）
                        
                        #if defined(_FISH_LM)
                        if (_Bleach > 0 && metal < .5 && _FishSunAt.a < .5) g = min(g, .15 * lum(base) / max(.04 * _Spec, 1e-4));   // 书桌这间上过漆的木头：太阳（月光）的高光也不许比它脚下那块光斑还抢，最多一成半（四成半时笔筒右边那几条还是发白的细线）：护墙板横档那几条 45° 小倒角正好把太阳镜面反射到眼睛里，会亮成一条细白线，夜里是紫蓝的
                        #endif
                        spec += e * saturate(nl) * g; }
                }
                // 反射：暗处的反射也要暗，按这里的照度和房间平均照度的比例压
                float3 d = gi * ao + lamp * lerp(1, ao, .5) + sun, R = reflect(-roomDir(V), n), brdf = envBRDF(f0, rough, saturate(dot(N, V))), refl = roomRefl(p, R, rough) * brdf;
                #if defined(_FISH_LM)
                refl *= saturate(lum(gi + lamp) * i.k * .9 + .1); float3 thru = _Soak.rgb * _FishLampW.rgb * saturate((p.y - _Soak.a) * 40);   // 台灯不亮 _FishLampW 是 0，白天一点不变
                UNITY_BRANCH if (brew > 0) { float g = saturate(25 * lum(baked)), hi = max(max(base.r, base.g), max(base.b, 1e-3)); thru *= lerp(1, lerp(_Brew.x, _Brew.y, g * g), brew); refl *= lerp(1, _Brew.z, brew); base *= pow(max(base, 1e-3) / hi, _Brew.w * brew * (1 - g)); }   // 茶的通透：哪边挨着台灯看烘好的台灯层，挨着的透得多，远的一侧光走得长、颜色更深
                d += thru;
                #endif
                UNITY_BRANCH if (_Studio > 0)
                {
                    // 砖面：砖面是平的，只有砖边一圈倒角发亮；不用法线贴图（近乎平的面压缩以后一级一级的，反光里会出台阶）
                    if (_Pillow > 0) { float2 q = frac(i.uv.xy * _Pillow) * 2 - 1; q = sign(q) * pow(abs(q), 18) * .9; R = reflect(-roomDir(V), roomDir(normalize(N0 + (q.x * T + q.y * B) * .34 + (N - N0) * .2))); }
                    float3 st = studio(probe, p, R, max(rough, .55 * (1 - metal))) * brdf; refl = lerp(refl, st, saturate(_Studio) * metal) + st * (_Studio * (1 - metal) * (_Pillow > 0 ? 1 - .5 * _FishBack.z : 1));
                }
                float3 paint = base * d + (lum(base) * float3(1.16, .98, .84) - base) * (_Bleach * sun);   // 上过漆的木头，太阳照到的地方漆面把光直接弹回来：亮斑是暖白，不是更浓的橙
                float3 c = paint * (1 - metal) + (refl * ao + spec * f0) * _Spec; if (_Silver > 0) c = lerp(c, lum(c) * float3(1.0, 1.0, 1.02), _Silver * lerp(1.15, 1, _FishBack.z)); c += _Emit.rgb * (_EmitGroup > .5 ? _FishGlow[(int)_EmitGroup].rgb : 1);
                return float4(c, 1);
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
            float3 _LightDirection, _LightPosition; struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A a)
            {
                UNITY_SETUP_INSTANCE_ID(a); V o; float3 p = TransformObjectToWorld(a.v.xyz), n = TransformObjectToWorldNormal(a.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
                #else
                float3 l = _LightDirection;
                #endif
                o.h = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l))); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); return o;
            }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A a) { UNITY_SETUP_INSTANCE_ID(a); V o; o.h = TransformObjectToHClip(a.v.xyz); o.uv = TRANSFORM_TEX(a.uv, _BaseMap); return o; }
            half frag(V i) : SV_Target { return i.h.z; }
            ENDHLSL
        }
    }
}
