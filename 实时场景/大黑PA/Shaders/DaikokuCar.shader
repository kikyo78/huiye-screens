// 大黑PA 的车。顶点是 Unity 轴（−y,z,x），先还原成车轴（x 前 y 左 z 上），乘 _DaikokuPart 到场景坐标 (a,b,h)，再到世界、到格子。每一步的矩阵都由 DaikokuView 算好传来，不用 Transform。
Shader "DaikokuPA/Car"
{
    SubShader
    {
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Assets/DaikokuPA/Shaders/Daikoku.hlsl"
        float4x4 _DaikokuPart; float4 _DaikokuRect; float _DaikokuUnder;              // 车轴 → (a,b,h)；正在画的小图盖住哪块格子；这个部件被头顶的东西挡掉多少光（警灯的支臂在托板底下）
        TEXTURE2D(_DaikokuColor); SAMPLER(sampler_DaikokuColor); TEXTURE2D(_DaikokuBump); TEXTURE2D(_DaikokuMatter); TEXTURE2D(_DaikokuGlow); TEXTURE2D(_DaikokuBeacon);
        float4 _DaikokuGlowHead, _DaikokuGlowTail, _DaikokuGlowStop, _DaikokuGlowLeft, _DaikokuGlowRight;   // 大灯、尾灯、刹车灯、警灯左右：线性颜色 × 亮度
        float4 _DaikokuNeonCar;                                   // 这台车的车底氛围灯，同 DaikokuMix 的 _DaikokuNeon
        TEXTURE2D_ARRAY(_DaikokuProbeA); TEXTURE2D_ARRAY(_DaikokuProbeB); float4 _DaikokuProbeAt, _DaikokuRough0, _DaikokuRough1;   // 近的两个位置从第几层起、第二个占多少、B 那套光占多少；粗糙级 0–3、1–4 各是多粗

        struct A { float3 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; float4 c : COLOR; };
        struct V { float4 h : SV_POSITION; float3 P : TEXCOORD0; float2 uv : TEXCOORD1; float3 n : TEXCOORD2; float3 t : TEXCOORD3; float3 b : TEXCOORD4; float4 c : TEXCOORD5; };
        float3 Axis(float3 v) { return float3(v.z, -v.x, v.y); }
        float3 Scene(float3 p) { return mul(_DaikokuPart, float4(Axis(p), 1)).xyz; }
        float3 Turn(float3 v) { return mul((float3x3)_DaikokuPart, Axis(v)); }
        void Cut(float3 P) { if (_DaikokuGlass.y > 0) clip(P.y - Glass(P.x)); }   // 玻璃外面的那段不画，切口由 DaikokuTraffic 的第 2 个 Pass 补上里面的样子。_DaikokuGlass.y：这台车是不是正穿过玻璃
        V Fill(A i, float3 P)
        {
            V o; o.P = P; o.h = Clip(Unwrap(P), Far(P), _DaikokuRect); o.uv = i.uv; o.c = i.c;
            o.n = WorldNormal(Turn(i.n)); o.t = WorldDir(Turn(i.t.xyz)); o.b = WorldDir(Turn(cross(i.n, i.t.xyz) * i.t.w)); return o;   // 副切线在 Unity 的左手系里算，再一起转过来
        }
        V Vert(A i) { return Fill(i, World(Scene(i.p))); }

        float3 Probe1(TEXTURE2D_ARRAY(t), float2 uv, float level)
        {
            float a = floor(level), f = level - a; float3 x = lerp(SAMPLE_TEXTURE2D_ARRAY_LOD(t, sampler_linear_repeatU_clampV, uv, _DaikokuProbeAt.x + a, 0).rgb, SAMPLE_TEXTURE2D_ARRAY_LOD(t, sampler_linear_repeatU_clampV, uv, _DaikokuProbeAt.y + a, 0).rgb, _DaikokuProbeAt.z);
            [branch] if (f > .01) x = lerp(x, lerp(SAMPLE_TEXTURE2D_ARRAY_LOD(t, sampler_linear_repeatU_clampV, uv, _DaikokuProbeAt.x + a + 1, 0).rgb, SAMPLE_TEXTURE2D_ARRAY_LOD(t, sampler_linear_repeatU_clampV, uv, _DaikokuProbeAt.y + a + 1, 0).rgb, _DaikokuProbeAt.z), f); return x;
        }
        float3 Probe(float3 d, float level)      // 经纬图：正中朝世界 +y，往右是 +x，上边是天
        {
            float2 uv = float2(atan2(d.x, d.y) * INV_TWO_PI + .5, asin(clamp(d.z, -1, 1)) * INV_PI + .5); float3 c = 0;
            [branch] if (_DaikokuProbeAt.w < 1) c = Probe1(_DaikokuProbeA, uv, level) * (1 - _DaikokuProbeAt.w); [branch] if (_DaikokuProbeAt.w > 0) c += Probe1(_DaikokuProbeB, uv, level) * _DaikokuProbeAt.w; return c;
        }
        float Level(float rough) { return dot(saturate((rough - _DaikokuRough0) / (_DaikokuRough1 - _DaikokuRough0)), 1); }
        float2 Env(float rough, float nv) { float4 r = rough * float4(-1, -.0275, -.572, .022) + float4(1, .0425, 1.04, -.04); float a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y; return float2(-1.04, 1.04) * a + r.zw; }   // 环境镜面积分的近似（Karis）
        /// 一点的颜色：探针（只有间接光和发光的面）＋ 场景的灯和车带来的灯。coat：清漆层，0 = 没有
        float3 Light(float3 P, float3 N, float3 albedo, float metal, float ao, float rough, float coat, bool glossy)
        {
            float nv = saturate(dot(N, _DaikokuV.xyz)), Fc = coat * (.04 + .96 * pow(1 - nv, 5)), hide = ao * ao; float2 env = Env(rough, nv); float3 F0 = lerp(.04, albedo, metal), Fb = F0 * env.x + env.y, E = Probe(N, 5) * ao, S = 0;   // hide：车里、轮拱里灯照不进去
            int second = (int)_DaikokuLamps.w, scene = (int)_DaikokuLamps.x; float2 seen = 1; [branch] if (second > 0) seen.x = Seen(_DaikokuPlateA, 1 - _DaikokuProbeAt.w, 0, second, P); [branch] if (second < scene) seen.y = Seen(_DaikokuPlateB, _DaikokuProbeAt.w, second, scene, P);
            [loop] for (int i = 0; i < (int)_DaikokuLamps.y; i++)
            {
                float3 L; float far; float3 e = Lamp(_DaikokuLampP[i], _DaikokuLampD[i], _DaikokuLampC[i], P, L, far) * (i == second && i < scene ? seen.y : i == 0 ? seen.x : 1) * hide; if (i >= scene) e *= 1 - smoothstep(.6, .85, L.z); float nl = saturate(dot(N, L)); E += e * nl * INV_PI;   // 警灯底下有托板，光往四周平着扫，照不到自己的车顶
                if (glossy) { S += e * Gloss(N, _DaikokuV.xyz, L, rough, .25, far, 1) * F0 * (1 - Fc); S += e * coat * Gloss(N, _DaikokuV.xyz, L, .05, .25, far, .04); }
            }
            float3 c = E * albedo * (1 - metal) * (1 - Fc) * (1 - Fb);
            if (glossy) { float3 R = reflect(-_DaikokuV.xyz, N); c += Probe(R, Level(rough)) * Fb * (1 - Fc) * hide + Probe(R, Level(.05)) * Fc * hide + S; }
            return c;
        }
        float3 Lit(V i, bool glossy, float bias, out float3 glow)      // glow：自己发亮的灯，单独交出去
        {
            float3 col = SAMPLE_TEXTURE2D_BIAS(_DaikokuColor, sampler_DaikokuColor, i.uv, bias).rgb; float4 m = SAMPLE_TEXTURE2D_BIAS(_DaikokuMatter, sampler_DaikokuColor, i.uv, bias), g = SAMPLE_TEXTURE2D_BIAS(_DaikokuGlow, sampler_DaikokuColor, i.uv, bias); float2 s = SAMPLE_TEXTURE2D_BIAS(_DaikokuBeacon, sampler_DaikokuColor, i.uv, bias).rg;
            float2 q = SAMPLE_TEXTURE2D_BIAS(_DaikokuBump, sampler_DaikokuColor, i.uv, bias).rg * 2 - 1; float3 N = normalize(normalize(i.t) * q.x + normalize(i.b) * q.y + normalize(i.n) * sqrt(saturate(1 - dot(q, q))));
            float t = _DaikokuUa.w; float3 eye = _DaikokuV.xyz; if (!glossy) eye -= 2 * (eye.y * t + eye.z) / (1 + t * t) * float3(0, t, 1);   // 倒影是从路面底下往上看的，眼睛也要翻过去，不然车底会当成车顶照亮
            float3 face = cross(ddx(i.P), ddy(i.P)); face *= dot(face, eye) < 0 ? -1 : 1; if (dot(i.n, face) < 0) N = -N;   // 从背面看到的皮（两面都画）
            float3 neon = 0; [branch] if (_DaikokuNeonCar.a > 0) { float k = saturate(1 - Height(i.P) / .25); neon = _DaikokuNeonCar.rgb * (col + .1) * (.25 * k * k * saturate(.5 - .5 * N.z)); }   // 氛围灯从地上反上来：离地 25 厘米以内，朝下的面最亮，朝外的一半，朝上的没有；加 .1 是清漆，不然黑的轮胎、保险杠上一点都没有
            glow = _DaikokuGlowHead.rgb * g.r + _DaikokuGlowTail.rgb * g.g + _DaikokuGlowStop.rgb * g.b + _DaikokuGlowLeft.rgb * s.r + _DaikokuGlowRight.rgb * s.g; return neon + Light(i.P, N, col, m.r, m.g * (1 - _DaikokuUnder), 1 - m.a, m.b, glossy);
        }
        float4 _DaikokuGone;                                      // 夜里开远了的车：车身从 y 的 x 到 y 之间没进黑里，尾灯从 z 到 w 才看不见。白天两段都放到画面外面
        TEXTURE2D(_DaikokuDepth);
        void Hide(V i) { if (_DaikokuDepth.Load(int3((int2)(i.h.xy + _DaikokuRect.xy * 2), 0)).r < Far(i.P) - .05) discard; }   // 车图一格 2×2，和「深」同一个网
        ENDHLSL

        Pass   // 0 车身、车轮、跳灯
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                Cut(i.P); Hide(i);
                float3 glow, body = Lit(i, true, 0, glow); float keep = 1 - smoothstep(_DaikokuGone.x, _DaikokuGone.y, i.P.y), lamp = 1 - smoothstep(_DaikokuGone.z, _DaikokuGone.w, i.P.y);
                return float4(Fog(body + glow, i.P.y) * keep + glow * (lamp * (1 - keep)), keep);   // 灯不跟着车身没掉：最后剩两点尾灯越走越远
            }
            ENDHLSL
        }
        Pass   // 1 玻璃：顶点色是反射的底色（FBX 里存成 sRGB）和不透明度。透过去的颜色 Blender 里另有一层，FBX 没带，按不透明度折算
        {
            ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(V i) : SV_Target
            {
                Cut(i.P); Hide(i); float3 N = normalize(i.n); if (dot(N, _DaikokuV.xyz) < 0) N = -N;
                return float4(Fog(Light(i.P, N, SRGBToLinear(i.c.rgb), .28, 1, .08, .24, true), i.P.y) * i.c.a, 1 - (1 - i.c.a) * (1 - 1.4 * i.c.a)) * (1 - smoothstep(_DaikokuGone.x, _DaikokuGone.y, i.P.y));
            }
            ENDHLSL
        }
        Pass   // 2 影：顺着灯压平在路面上。_DaikokuCast：第几盏灯，_DaikokuCastTo：写哪个通道
        {
            ZTest Always ZWrite Off Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float _DaikokuCast; float4 _DaikokuCastTo;
            struct S { float4 h : SV_POSITION; float3 P : TEXCOORD0; };
            S vert(A i) { S o; o.P = World(Scene(i.p)); o.h = Clip(Unwrap(Fall(_DaikokuLampP[(int)_DaikokuCast], o.P)), 0, _DaikokuRect); return o; }
            float4 frag(S i) : SV_Target { Cut(i.P); return _DaikokuCastTo; }      // 玻璃外面的那段不投影，不然白天车还没露头，路面先黑一块
            ENDHLSL
        }
        Pass   // 3 倒：关于路面翻过来的车，只要漫反射和灯。斜切以后路面的法线是 (0, tan9°, 1)，按它翻才和光线追踪的一样
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            V vert(A i)
            {
                float3 q = Scene(i.p), P = World(q); V o = Fill(i, P); float t = _DaikokuUa.w; float3 M = P - 2 * q.z / (1 + t * t) * float3(0, t, 1);
                o.h = Clip(Unwrap(M), Far(M), _DaikokuRect); return o;
            }
            float4 frag(V i) : SV_Target { clip(Height(i.P)); Cut(i.P); float3 glow, body = Lit(i, false, 2, glow); float keep = 1 - smoothstep(_DaikokuGone.x, _DaikokuGone.y, i.P.y); return float4(body * keep + glow * (1 - smoothstep(_DaikokuGone.z, _DaikokuGone.w, i.P.y)), keep); }
            ENDHLSL
        }
    }
}
