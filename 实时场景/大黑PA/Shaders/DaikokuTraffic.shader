// 大黑PA 的车流：高架和右边下坡道上的普通车。低面数、没有贴图，颜色按材质号查表，光用沿车道烘好的球谐。先画贴在路面上的影和车灯照亮的地面，再画车；整张画进一张透明图，合成时垫在主车下面。
// 顶点就是车轴（x 前 y 左 z 上，米），不转 Unity 轴。
Shader "DaikokuPA/Traffic"
{
    SubShader
    {
        Cull Off
        HLSLINCLUDE
        #pragma target 4.5
        #include "Assets/DaikokuPA/Shaders/Daikoku.hlsl"
        float4x4 _DaikokuRide;                                    // 车轴 → (a,b,h)，带缩放
        float4 _DaikokuRideAt, _DaikokuPaint[4];                  // 半长、车灯开着没有、车轮转了多少、是不是正穿过玻璃；车漆、车漆2、柜漆、牌底（w 依次是：出租车顶灯亮不亮、车厢里亮多少、出租车用第几种涂装（从 1 起，0 = 不是出租车）、顶上是哪种灯箱）
        float4 _DaikokuRideLight[20], _DaikokuSun[2];             // 车头十个、车尾十个：九个球谐系数、直射太阳；两套光的太阳朝哪（w = 0 没有）
        TEXTURE2D_ARRAY(_DaikokuSky); float4 _DaikokuSkyAt;       // 桥面上看出去的一圈（经纬图，三套光）：A 第几层、B 第几层、B 占多少
        TEXTURE2D(_DaikokuDepth); TEXTURE2D(_DaikokuTaxi);   // 出租车的涂装，一种一格 256×512 横着排（05_车/涂装/出租车.py）
        #define KINDS 23
        // 车漆 车漆2 黑件 亮黑 玻璃 | 镀铬 灰件 缝 轮胎 轮圈 | 轮毂暗 大灯 灯罩 尾灯 刹车灯 | 转向灯 倒车灯 示宽灯橙 示宽灯绿 顶灯 | 牌底 牌字 柜漆
        static const float4 BASE[KINDS] = {    // 颜色、金属
            float4(1,1,1,0), float4(1,1,1,0), float4(.022,.022,.024,0), float4(.008,.008,.009,0), float4(.010,.013,.015,0),
            float4(.72,.72,.74,1), float4(.33,.34,.35,.4), float4(.006,.006,.006,0), float4(.014,.014,.014,0), float4(.42,.43,.45,.7),
            float4(.012,.012,.012,0), float4(.62,.66,.70,0), float4(.36,.40,.43,0), float4(.30,.010,.008,0), float4(.34,.012,.010,0),
            float4(.52,.16,.015,0), float4(.55,.56,.57,0), float4(.60,.20,.02,0), float4(.05,.34,.12,0), float4(.62,.60,.52,0),
            float4(1,1,1,0), float4(.02,.05,.035,0), float4(1,1,1,0) };
        static const float2 SKIN[KINDS] = {    // 粗糙、清漆
            float2(.45,1), float2(.45,1), float2(.65,0), float2(.12,1), float2(.05,1), float2(.12,0), float2(.38,0), float2(.8,0), float2(.8,0), float2(.28,0),
            float2(.8,0), float2(.15,1), float2(.1,1), float2(.2,1), float2(.2,1), float2(.2,1), float2(.2,1), float2(.3,1), float2(.3,1), float2(.35,0), float2(.5,0), float2(.5,0), float2(.5,.4) };
        static const float3 GLOW[KINDS] = {    // 开着车灯时自己发多少光
            float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(5.2,5.4,5.6), float3(.10,.10,.10), float3(1.5,.018,.006), float3(.45,.006,.002),
            float3(0,0,0), float3(0,0,0), float3(1.5,.46,.03), float3(.05,.75,.22), float3(0,0,0), float3(.10,.10,.09), float3(0,0,0), float3(0,0,0) };

        /// 照度：nose 在车头那一组，tail 在车尾那一组，t 从尾到头
        float3 Shine(float3 n, float t, float ao)
        {
            float b[9] = { .282095, .488603 * n.y, .488603 * n.z, .488603 * n.x, 1.092548 * n.x * n.y, 1.092548 * n.y * n.z, .315392 * (3 * n.z * n.z - 1), 1.092548 * n.x * n.z, .546274 * (n.x * n.x - n.y * n.y) };
            float3 E = 0; [unroll] for (int i = 0; i < 9; i++) E += b[i] * lerp(_DaikokuRideLight[10 + i].rgb, _DaikokuRideLight[i].rgb, t); return max(E, 0) * ao;
        }
        float3 Sky(float3 d, float rough)
        {
            float2 uv = float2(atan2(d.x, d.y) * INV_TWO_PI + .5, asin(clamp(d.z, -1, 1)) * INV_PI + .5); float lod = rough * 6;
            float3 c = SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSky, sampler_linear_repeatU_clampV, uv, _DaikokuSkyAt.x, lod).rgb; [branch] if (_DaikokuSkyAt.z > 0) c = lerp(c, SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSky, sampler_linear_repeatU_clampV, uv, _DaikokuSkyAt.y, lod).rgb, _DaikokuSkyAt.z); return c;
        }
        ENDHLSL

        Pass   // 0 贴地：车底的黑、太阳的影子、车头前照亮的一片。一台车一个四边形，按这一格的位置图算
        {
            ZTest Always ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #define RIDES 40
            float4 _DaikokuRoadA[RIDES], _DaikokuRoadB[RIDES], _DaikokuRoadC[RIDES], _DaikokuRoadD[RIDES];   // a、b、h、缩放；车头方向（a,b,h，单位向量）、车头灯照出去多亮；半长、半宽、高、腰线高；太阳照度占全部的多少、（空）
            TEXTURE2D(_DaikokuNormal); float4 _DaikokuRoadSun;                               // 太阳方向（场景坐标 a,b,h），h 一定大于 0；w = 有没有
            struct V { float4 h : SV_POSITION; nointerpolation uint n : TEXCOORD0; };
            void Frame(uint n, out float3 x, out float3 y, out float3 z) { x = _DaikokuRoadB[n].xyz; y = normalize(float3(x.y, -x.x, 0)); z = cross(x, y) * -1; z *= z.z < 0 ? -1 : 1; }
            float3 Local(uint n, float3 v) { float3 x, y, z; Frame(n, x, y, z); return float3(dot(v, x), dot(v, y), dot(v, z)); }
            V vert(uint id : SV_VertexID)
            {
                V o; uint n = id / 6, k = id % 6; float3 x, y, z; Frame(n, x, y, z); float4 c = _DaikokuRoadC[n]; float2 lo = -c.xy - 1.2, hi = c.xy + 1.2; if (_DaikokuRoadB[n].w > 0) { hi.x += 14; lo.y -= 2; hi.y += 2; }
                if (_DaikokuRoadSun.w > 0) { float3 s = Local(n, _DaikokuRoadSun.xyz); float2 d = -s.xy / max(s.z, .1) * c.z; lo += min(d, 0); hi += max(d, 0); }
                float2 q = lerp(lo, hi, float2(k == 1 || k == 2 || k == 4, k == 2 || k == 4 || k == 5)); o.h = Clip(Unwrap(World(_DaikokuRoadA[n].xyz + (x * q.x + y * q.y) * _DaikokuRoadA[n].w)), 0, float4(0, 0, CELLS)); o.n = n; return o;
            }
            /// 从 p 往太阳看，被这个盒子挡住多少（边上软一点）
            float Block(float3 p, float3 s, float3 lo, float3 hi) { float3 a = (lo - p) / s, b = (hi - p) / s, i = min(a, b), e = max(a, b); float near = max(max(i.x, i.y), max(i.z, 0)), far = min(min(e.x, e.y), e.z); return smoothstep(-.05, .30, far - near); }
            float4 frag(V i) : SV_Target
            {
                int3 m = int3(i.h.xy, 0); float4 at = _DaikokuPos.Load(m); clip(at.w - .5); clip(_DaikokuNormal.Load(m).b - .84); float4 A = _DaikokuRoadA[i.n], B = _DaikokuRoadB[i.n], C = _DaikokuRoadC[i.n]; float3 p = Local(i.n, at.xyz - A.xyz) / A.w; clip(.45 - abs(p.z)); p.z = max(p.z, 0);
                float2 q = abs(p.xy) - C.xy * float2(.97, .9); float keep = 1 - .82 * exp(-length(max(q, 0)) / .32) * (all(q < 0) ? 1 : .8);
                if (_DaikokuRoadSun.w > 0) { float3 s = Local(i.n, _DaikokuRoadSun.xyz); s = abs(s) < 1e-3 ? 1e-3 : s; float d = max(Block(p, s, float3(-C.xy, .2), float3(C.xy, C.w)), Block(p, s, float3(-C.x * .8, -C.y * .82, C.w), float3(C.x * .55, C.y * .82, C.z))); keep *= 1 - d * _DaikokuRoadD[i.n].x * Cloudy(); }
                keep = max(keep, .04);   // 留一点，剪影人那边靠这个分车身和影子
                float3 add = 0; if (B.w > 0 && p.x > C.x) { float x = p.x - C.x, w = .75 + .16 * x, e = (exp(-pow((p.y - .55) / w, 2)) + exp(-pow((p.y + .55) / w, 2))) * smoothstep(.2, 2.6, x) * exp(-x * x / 55); add = _DaikokuAlbedo.Load(m).rgb * float3(1, .93, .80) * (B.w * e * INV_PI * _DaikokuPlateA.Load(m).a); }
                return float4(add + Fog(0, World(at.xyz).y) * (1 - keep), 1 - keep);   // 只压路面，路面前头的雾还在
            }
            ENDHLSL
        }
        Pass   // 1 车
        {
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float3 p : POSITION; float4 n : NORMAL; float4 m : COLOR; float2 w : TEXCOORD0; };   // m：材质号、遮蔽、是不是车轮、涂装（0 没有，1 车身，2 起是第几种灯箱）；w：轮心 x、z，有涂装的是在那一格里的 uv
            struct V { float4 h : SV_POSITION; float3 P : TEXCOORD0; float3 n : TEXCOORD1; float3 E : TEXCOORD2; float2 sun : TEXCOORD3; nointerpolation uint kind : TEXCOORD4; float ao : TEXCOORD5; float2 uv : TEXCOORD6; nointerpolation uint coat : TEXCOORD7; };
            V vert(A i)
            {
                V o = (V)0; uint coat = (uint)(i.m.w * 255 + .5); if (coat > 1 && coat - 2 != (uint)(_DaikokuPaint[3].w + .5)) return o;   // 五种灯箱都在网格里，不是这台车的那几种收成一个点
                o.uv = i.w; o.coat = coat; float3 p = i.p, n = i.n.xyz; [branch] if (i.m.z > .5) { float c, s; sincos(_DaikokuRideAt.z, s, c); float2 d = p.xz - i.w; p.xz = i.w + float2(d.x * c + d.y * s, d.y * c - d.x * s); n.xz = float2(n.x * c + n.z * s, n.z * c - n.x * s); }
                o.P = World(mul(_DaikokuRide, float4(p, 1)).xyz);
                o.n = normalize(WorldNormal(mul((float3x3)_DaikokuRide, n))); o.kind = (uint)(i.m.x * 255 + .5); o.ao = i.m.y;
                float far = Far(o.P); o.h = Clip(Unwrap(o.P), min(far * 2.4 - 20, far * .4 + 60), float4(0, 0, CELLS)); float t = saturate(p.x / (2 * _DaikokuRideAt.x) + .5); o.E = Shine(o.n, t, i.m.y); float hide = smoothstep(.15, .6, i.m.y);   // 深度大半给 0–40 米，16 位够细；剩下的给 40–100 米，视角低 4° 时从桥底下看得到那么远
                o.sun = float2(_DaikokuSun[0].w * saturate(dot(o.n, _DaikokuSun[0].xyz)), _DaikokuSun[1].w * saturate(dot(o.n, _DaikokuSun[1].xyz))) * hide; o.E += max(lerp(_DaikokuRideLight[19].rgb, _DaikokuRideLight[9].rgb, t), 0) * (o.sun.x + o.sun.y); return o;
            }
            float4 frag(V i, out uint cover : SV_Coverage) : SV_Target
            {
                float2 big; _DaikokuTaxi.GetDimensions(big.x, big.y); float2 at = i.uv * float2(big.y * .5, big.y), atX = ddx(at), atY = ddy(at);
                [branch] if (_DaikokuRideAt.w > 0) clip(i.P.y - Glass(i.P.x)); float d = Far(i.P); int2 m = (int2)i.h.xy * 2; cover = 0; [unroll] for (uint k = 0; k < 4; k++) if (_DaikokuDepth.Load(int3(m + int2(k & 1, k >> 1), 0)).r >= d - .05) cover |= 1u << k;   // 「深」一格 2×2，4 倍采样正好一个象限一个点
                if (cover == 0) discard;
                uint K = i.kind; float3 col = K == 0 ? _DaikokuPaint[0].rgb : K == 1 ? _DaikokuPaint[1].rgb : K == 22 ? _DaikokuPaint[2].rgb : K == 20 ? _DaikokuPaint[3].rgb : BASE[K].rgb;
                float glued = 0; [branch] if (i.coat > 0 && _DaikokuPaint[2].w > 0 && (K == 0 || K == 4 || K == 19)) { float4 t = SAMPLE_TEXTURE2D_LOD(_DaikokuTaxi, sampler_trilinear_clamp, float2((i.uv.x + _DaikokuPaint[2].w - 1) * big.y * .5 / big.x, i.uv.y), clamp(.5 * log2(max(dot(atX, atX), dot(atY, atY))), 0, 2)); glued = K == 4 ? t.a : 0; col = K == 4 ? lerp(col, t.rgb, t.a) : t.rgb; }   // 车窗上只有贴了东西的地方（透明度 1）才换颜色
                float metal = BASE[K].a * (1 - glued), rough = lerp(SKIN[K].x, .5, glued), coat = SKIN[K].y * (1 - .7 * glued) * (K == 0 && i.coat > 0 ? lerp(.4, 1, smoothstep(.45, .8, i.n.z)) : 1);      // 出租车是黑的、深蓝的，侧面映着天边会变灰；朝天的面照旧，不然车顶和风挡分不开
                float3 N = normalize(i.n), V = _DaikokuV.xyz; if (dot(N, V) < 0) N = normalize(N - 1.02 * dot(N, V) * V); float nv = saturate(dot(N, V)); float3 R = reflect(-V, N), F0 = lerp(.04, col, metal), up = i.E / max(Shine(float3(0, 0, 1), .5, 1), .05); float dim = min(Max3(up.r, up.g, up.b), 1);   // 桥洞底下没有天可映：按这一点比朝天的面暗多少来减
                float open = lerp(1, dim, .6) * saturate(i.ao * 1.6), Fc = coat * (.04 + .96 * pow(1 - nv, 5)); float3 E = i.E; if (_DaikokuRideAt.y > 0) E.b = min(E.b, max(E.r, E.g) * 1.05); float3 c = E * col * (1 - metal) * INV_PI * (1 - Fc);   // 夜里天光偏蓝，白漆会落到色表里那几格标志牌的蓝上
                c += Sky(R, max(rough, .1)) * F0 * (1 - Fc) * open + Sky(R, .08) * Fc * open;
                [branch] if (i.sun.x + i.sun.y > 0) { float3 S = max(_DaikokuRideLight[9].rgb, 0); [unroll] for (int j = 0; j < 2; j++) if (_DaikokuSun[j].w > 0) c += S * _DaikokuSun[j].w * (Gloss(N, V, _DaikokuSun[j].xyz, .16, .25, 4, .04) * coat + Gloss(N, V, _DaikokuSun[j].xyz, rough, .25, 4, 1) * F0 * metal); }
                float on = _DaikokuRideAt.y; c += GLOW[K] * on; if (K == 19) c += col * .9 * _DaikokuPaint[0].w; if (K == 4) c += float3(1, .72, .42) * _DaikokuPaint[1].w * on * (1 - glued);
                return float4(Fog(c, i.P.y), 1);
            }
            ENDHLSL
        }
        Pass   // 2 剖面：正穿过玻璃的车（普通车、改装车、警车都用它），切面上看得见里面
        {
            ZTest Always ZWrite On Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex SliceVert
            #pragma fragment SliceFrag
            #include "Assets/DaikokuPA/Shaders/DaikokuSlice.hlsl"
            ENDHLSL
        }
    }
}
