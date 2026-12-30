// 大黑PA 的合成：底图、影、胎印、车灯重打光、湿地倒影、情报板、车、烟、碎屑 → 光晕 → 抖动查色表 → 放大上屏。参考实现是 07_发车/合片.py。除了最后一步，一个像素就是一格。
Shader "DaikokuPA/Mix"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #pragma target 4.5
        #include "Assets/DaikokuPA/Shaders/Daikoku.hlsl"
        TEXTURE2D_ARRAY(_DaikokuSmokeA); TEXTURE2D_ARRAY(_DaikokuSmokeB); TEXTURE2D_ARRAY(_DaikokuSmokeLamp);
        float4 _DaikokuSmokeBox, _DaikokuSmokeAt, _DaikokuSmokeGain;   // 烟图盖住哪块格子（左、下、1/宽、1/高）；前后两层是第几层、后一层占多少、有没有烟；两套光各乘多少
        /// 烟：RGB 环境光照亮的（预乘），A 不透明度。cell 从左下角数
        float4 Smoke(float2 cell)
        {
            float2 uv = (cell - _DaikokuSmokeBox.xy) * _DaikokuSmokeBox.zw; if (_DaikokuSmokeAt.w <= 0 || any(uv < 0) || any(uv > 1)) return 0;
            float4 c = lerp(SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSmokeA, sampler_linear_clamp, uv, _DaikokuSmokeAt.x, 0), SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSmokeA, sampler_linear_clamp, uv, _DaikokuSmokeAt.y, 0), _DaikokuSmokeAt.z); c.rgb *= _DaikokuSmokeGain.x;
            [branch] if (_DaikokuMix.x > 0) c = lerp(c, float4(_DaikokuSmokeGain.yyy, 1) * lerp(SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSmokeB, sampler_linear_clamp, uv, _DaikokuSmokeAt.x, 0), SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSmokeB, sampler_linear_clamp, uv, _DaikokuSmokeAt.y, 0), _DaikokuSmokeAt.z), _DaikokuMix.x);
            float x = Min3(c.r, c.g, c.b) * _DaikokuMix.y; c.rgb += (x < .08 ? x - 6.25 * x * x : .04) / _DaikokuMix.y;   // Display 会把最暗的那一截压掉（PBR Neutral 的前半段），白烟会发灰：先垫上，和 合片.py 一样白
            return c;
        }
        TEXTURE2D(_DaikokuPeople); float4 _DaikokuPeopleAt[16], _DaikokuPeopleDraw[16], _DaikokuPeopleGrid;   // 剪影人：a、b、h、露多少；第几张画、左右翻、（空）、手里亮的是什么（0 手机屏，1 红色指挥棒，2 手电）；画一排几张、几排、几个人、1/曝光
        /// 从 P 往灯 l 看（w = 1 是位置，0 是方向），被剪影人挡住多少。人当成一张正对着这盏灯站的纸（真按画面方向立着，灯从侧面来就只剩一条线）；离人越远边越虚。steep：光最平、最陡各算到多少，太高的灯影子只有一小截，看不出来
        float Shaded(float4 l, float3 P, float2 steep)
        {
            float3 v = l.xyz - P * l.w; float most = max(length(v.xy), .01), low = Height(P), slope = (l.w > 0 ? Height(l.xyz) - low : v.z + _DaikokuUa.w * v.y) / most, clear = 1; slope = clamp(slope, steep.x, steep.y); float2 to = v.xy / most, side = float2(-to.y, to.x); side *= dot(side, _DaikokuRx.xy) < 0 ? -1 : 1;
            [loop] for (int n = 0; n < (int)_DaikokuPeopleGrid.z; n++)
            {
                float4 p = _DaikokuPeopleAt[n]; float2 d = P.xy - World(p.xyz).xy; float s = -dot(d, to), h = low + slope * s - p.z, u = dot(d, side); [branch] if (s < 0 || s > (l.w > 0 ? most : 9) || h < -.1 || h > 2.5 || abs(u) > 1.25 || low < p.z - .5) continue;   // 最后一条：脚底往下半米以外的是切开的土层，影子不落上去
                float4 w = _DaikokuPeopleDraw[n]; float2 q = float2(32 + (w.y > .5 ? -u : u) * 25, 4 + h * 23.7), at = float2((uint)w.x % (uint)_DaikokuPeopleGrid.x, _DaikokuPeopleGrid.y - 1 - (uint)w.x / (uint)_DaikokuPeopleGrid.x) * 64; float blur = clamp(l.w > 0 ? 7.5 * s / most : .45 * s, .4, 5) * .6, dark = 0;
                [unroll] for (int j = 0; j < 9; j++) { float4 t = SAMPLE_TEXTURE2D_LOD(_DaikokuPeople, sampler_linear_clamp, (at + clamp(q + (float2(j % 3, j / 3) - 1) * blur, .5, 63.5)) / (_DaikokuPeopleGrid.xy * 64), 0); dark += max(t.r, t.b); }
                clear *= 1 - dark / 9 * p.w * (l.w > 0 ? 1 : saturate(1.5 - s / 6));
            }
            return 1 - clear;
        }
        /// 剪影人用的主光方向：l 是这套光投影的那盏
        float4 Slant(float4 l) { return l.w > 0 ? float4(-.2, .98, .325, 0) : l.y > 0 ? float4(l.x * .5, l.yzw) : l; }
        TEXTURE2D(_DaikokuRainMap); float4 _DaikokuRainBox;                     // 从天上竖直往下看，雨先碰到多高的地方（世界 z）；左下角 x、y，1/总宽、1/总长
        TEXTURE2D(_DaikokuGrid); TEXTURE2D(_DaikokuHalf);
        /// 亮的地方才晕开：门槛 .62，软膝 .3，越鲜艳越亮
        float3 Bright(int2 p) { float3 c = Display(_DaikokuGrid.Load(int3(clamp(p, 0, int2(671, 323)), 0)).rgb * _DaikokuMix.y); float m = Max3(c.r, c.g, c.b); return saturate(c * saturate((m - .62) / .3) * (1 + m - Min3(c.r, c.g, c.b))); }
        /// 原版在 1416 宽的原图上晕，折屏两边是斜着看的，展开以后横向要拉宽这么多
        float Wide(float x) { float t = (x / 672 - .5) * 3 * PI; return 1 / cos(clamp(t, -PI / 4, PI / 4) - .08723); }
        ENDHLSL

        Pass   // 0 烟影：烟挡掉一点路灯（84×41，1 点 8 格）
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 frag(Full i) : SV_Target { float2 c = i.h.xy * 8; float s = 0, n = 0; [unroll] for (int y = -5; y <= 5; y++) [unroll] for (int x = -5; x <= 5; x++) { float w = exp(-(x * x + y * y) * (16 / (2 * 9.2 * 9.2))); s += w * Smoke(c + float2(x, y) * 4).a; n += w; } return s / n; }
            ENDHLSL
        }
        Pass   // 1 合成（线性，没乘曝光）
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            TEXTURE2D(_DaikokuNormal); TEXTURE2D(_DaikokuMarks); TEXTURE2D(_DaikokuBoardUV); TEXTURE2D(_DaikokuDots);
            TEXTURE2D(_DaikokuCarTex); TEXTURE2D(_DaikokuShade); TEXTURE2D(_DaikokuMirror); TEXTURE2D(_DaikokuSmokeShade); TEXTURE2D(_DaikokuTraffic); float _DaikokuTrafficOn;
            float4 _DaikokuDim;                                                                               // 车影扣多少：两套光各乘几倍。太阳底下车身还挡掉一片天光，只扣太阳会偏淡（对着 Blender 量的）
            float4 _DaikokuCarRect, _DaikokuMark, _DaikokuBoardGlow, _DaikokuSmokeTail, _DaikokuSmokeHead;   // 车图盖住哪块格子（宽 0 = 没有车）；胎印印到哪、有多浓；板上亮点的颜色；两种灯照在烟上的颜色
            float4 _DaikokuFlameAt, _DaikokuPuff[3]; float _DaikokuFlame;                                     // 火舌从哪格到哪格、多大；停着时的尾气：格、半径、浓
            float4 _DaikokuFoot[2], _DaikokuFootAt[2];                                                        // 车底：中心 a、b，朝向的余弦、正弦；半长、半宽、有没有
            float4 _DaikokuNeon[2];                                                                           // 车底氛围灯：颜色 × 亮度，a > 0 才开（DaikokuView.Neon），平时都是 0
            /// 离第 k 台车的脚印边多远（车头车尾、左右），负的在车底下
            float2 Edge(int k, float2 p) { float2 d = p - _DaikokuFoot[k].xy; return abs(float2(dot(d, _DaikokuFoot[k].zw), d.x * _DaikokuFoot[k].w - d.y * _DaikokuFoot[k].z)) - _DaikokuFootAt[k].xy; }
            float3 LampOn(int k, float3 P, float3 N, float3 col) { float3 L; float far; float3 e = Lamp(_DaikokuLampP[k], _DaikokuLampD[k], _DaikokuLampC[k], P, L, far); return e * saturate(dot(N, L)) * col * INV_PI; }
            /// 情报板：一格大约一个点，按这一格盖住的那一小片板面取 4×4 个样
            float Board(int2 p, float3 c)
            {
                float3 r = _DaikokuBoardUV.Load(int3(p + int2(1, 0), 0)).rgb, l = _DaikokuBoardUV.Load(int3(p - int2(1, 0), 0)).rgb, u = _DaikokuBoardUV.Load(int3(p + int2(0, 1), 0)).rgb, d = _DaikokuBoardUV.Load(int3(p - int2(0, 1), 0)).rgb;
                float2 dx = r.b > .5 ? r.rg - c.rg : c.rg - l.rg, dy = u.b > .5 ? u.rg - c.rg : c.rg - d.rg; float s = 0;
                [unroll] for (int i = 0; i < 16; i++) { float2 q = (c.rg + dx * ((i % 4 + .5) / 4 - .5) + dy * ((i / 4 + .5) / 4 - .5)) * float2(140, 38); s += all(abs(frac(q) - .5) < .43) ? _DaikokuDots.Load(int3((int2)q, 0)).r : 0; } return s / 16;
            }
            /// 阴天没有太阳：照这一格本来有多亮，看出它晒没晒着，把太阳那份拿掉
            float3 Overcast(float3 c, TEXTURE2D(plate), float share, int k, int3 m, float3 P, float3 N, float3 col) { if (share <= 0 || _DaikokuLampP[k].w > 0) return 0; float3 e = LampOn(k, P, N, col), p = plate.Load(m).rgb * share; return e * smoothstep(.45, .9, Max3(p.r, p.g, p.b) / max(Max3(e.r, e.g, e.b), 1e-5)); }
            float4 frag(Full i) : SV_Target
            {
                int3 m = int3(i.h.xy, 0); float2 cell = i.h.xy; float mixB = _DaikokuMix.x, rain = _DaikokuMix.z;
                float4 plate = _DaikokuPlateA.Load(m); [branch] if (mixB > 0) plate = lerp(plate, _DaikokuPlateB.Load(m), mixB); float3 c = plate.rgb; float air = plate.a; float4 at = _DaikokuPos.Load(m);
                [branch] if (at.w > 0)
                {
                    float4 col = _DaikokuAlbedo.Load(m), n = _DaikokuNormal.Load(m); float3 P = World(at.xyz), a = n.rgb * 2 - 1, N = normalize(float3(a.x * _DaikokuUa.xy + a.y * _DaikokuUb.xy, a.z)); float open = 1, sun = 0; [branch] if (rain > 0) open = smoothstep(-.6, -.2, P.z - _DaikokuRainMap.SampleLevel(sampler_linear_clamp, (P.xy - _DaikokuRainBox.xy) * _DaikokuRainBox.zw, 0).r); float wet = saturate(col.a + .35 * rain * open * (at.z < .12)), rough = lerp(n.a, min(n.a, .12), rain * open * wet); bool road = abs(at.z) < .12;
                    [branch] if (rain > 0) { float3 gone = Overcast(c, _DaikokuPlateA, 1 - mixB, 0, m, P, N, col.rgb) + Overcast(c, _DaikokuPlateB, mixB, (int)_DaikokuLamps.w, m, P, N, col.rgb); sun = saturate(rain * 1.6); c = max(c - gone * air * .8 * sun, c * .3); }
                    // 影：路面上只扣掉被车挡住的那盏灯，不是整个压暗
                    [branch] if (road && _DaikokuCarRect.z > 0)
                    {
                        float2 s = _DaikokuShade.Load(m).rg; int second = (int)_DaikokuLamps.w; float3 lost = 0; [branch] if (s.r > 0) lost = s.r * _DaikokuDim.x * (_DaikokuLampP[0].w > 0 ? 1 : 1 - .8 * sun) * Seen(_DaikokuPlateA, 1 - mixB, 0, second, P) * LampOn(0, P, N, col.rgb); [branch] if (s.g > 0) lost += s.g * _DaikokuDim.y * (_DaikokuLampP[second].w > 0 ? 1 : 1 - .8 * sun) * Seen(_DaikokuPlateB, mixB, second, (int)_DaikokuLamps.x, P) * LampOn(second, P, N, col.rgb);
                        c = max(c - lost * air, c * .25); [branch] if (s.r + s.g > 0) c.b = min(c.b, max(c.r, c.g) * 1.05);   // 夕阳扣掉以后只剩蓝的天光，不压一下会落到色表里标志牌的蓝上，像洒了一滩蓝漆
                        [unroll] for (int k = 0; k < 2; k++) c *= 1 - .65 * _DaikokuFootAt[k].z * exp(-length(max(Edge(k, at.xy), 0)) / .22);   // 车底：贴着地越近越黑
                    }
                    // 剪影人的影：落在路面、草地、路缘、护栏上都行。不逐盏算：路灯快到头顶了，影子只有一小截，还藏在人身后。统一用一束主光，夜里从身后稍偏左来，影子朝镜头躺下来（斜着躺的话，这个机位里会压成一条细带子，和胎印分不清）；黄昏跟着太阳，但少斜一点；白天就是太阳
                    [branch] if (_DaikokuPeopleGrid.z > 0)
                    {
                        float4 A = Slant(_DaikokuLampP[0]), B = Slant(_DaikokuLampP[(int)_DaikokuLamps.w]); float s = 0; [branch] if (mixB < 1) s += (1 - mixB) * Shaded(A, P, float2(.48, .8)) * (_DaikokuLampP[0].w > 0 ? 1 : Cloudy()); [branch] if (mixB > 0) s += mixB * Shaded(B, P, float2(.48, .8)) * (_DaikokuLampP[(int)_DaikokuLamps.w].w > 0 ? 1 : Cloudy()); c *= 1 - .92 * s;
                        [loop] for (int k = 0; k < (int)_DaikokuPeopleGrid.z; k++) { float4 p = _DaikokuPeopleAt[k]; float2 d = P.xy - World(p.xyz).xy; c *= 1 - .85 * p.w * step(abs(at.z - p.z), .2) * exp(-(d.x * d.x / .07 + d.y * d.y / .045)); }   // 脚底贴着地的那一点黑
                    }
                    float2 mark = _DaikokuMarks.Load(m).rg; if (mark.r > 0) { float k = _DaikokuMark.y * step(mark.r, _DaikokuMark.x); c *= lerp(1, mark.g, k); col.rgb *= lerp(1, mark.g, k); }
                    c *= 1 - rain * (.08 + .22 * open);
                    // 车带来的灯：漫反射，再加湿地上的高光
                    float3 add = 0; [loop] for (int k = (int)_DaikokuLamps.x; k < (int)_DaikokuLamps.z; k++)
                    {
                        float3 L; float far; float3 e = Lamp(_DaikokuLampP[k], _DaikokuLampD[k], _DaikokuLampC[k], P, L, far) * step(-.3, at.z); if (k >= (int)_DaikokuLamps.y) e *= saturate(1.6 - at.z * .8) * step(-.2, at.z) * smoothstep(.2, .8, N.z); else if (_DaikokuLampD[k].w > .5) e *= far * far / (far * far + 22);   // 车头前的光斑是从上往下补的：高处的草叶少吃一点，墙和切面不吃；大灯贴着墙和立柱时别白成一片
                        [branch] if (k < (int)_DaikokuLamps.y && Max3(e.r, e.g, e.b) > 1e-4) e *= 1 - Shaded(_DaikokuLampP[k], P, float2(-9, 9));   // 大灯、尾灯、警灯照过来，人也挡光
                        add += e * saturate(dot(N, L)) * col.rgb * INV_PI;
                        [branch] if (k < (int)_DaikokuLamps.y && _DaikokuLampD[k].w < .5) add += e * Gloss(N, _DaikokuV.xyz, L, rough, _DaikokuLampC[k].w > 0 ? .3 : .7, far, .04);   // 湿不湿都在粗糙度里：干沥青贴着看也会映出一片散开的红。大灯背着镜头照，不算高光，不然草叶上全是亮点
                    }
                    // 雨水铺在路上：映出一层天光，路灯在湿地上拉出亮痕。水不匀，一片一片的
                    [branch] if (rain > 0 && open > 0 && N.z > .7 && road)
                    {
                        float pool = saturate(.35 + 1.3 * col.a + .5 * sin(at.x * 1.7 + 2 * sin(at.y * .9)) * sin(at.y * 1.3 + 1.5 * sin(at.x * .6))), film = rain * open * pool; float3 sky = (_DaikokuFogA.rgb + _DaikokuFogB.rgb) / max(_DaikokuFogA.a + _DaikokuFogB.a, .01); add += sky * film * .30;
                        [loop] for (int l = 0; l < (int)_DaikokuLamps.x; l++) { float3 L; float far; float3 e = Lamp(_DaikokuLampP[l], _DaikokuLampD[l], _DaikokuLampC[l], P, L, far); if (_DaikokuLampP[l].w > 0) add += e * Gloss(normalize(lerp(float3(0, _DaikokuUa.w, 1), N, .35)), _DaikokuV.xyz, L, .22, .5, far, .04) * film * (_DaikokuLampD[l].w == 0 ? .8 : 1.3); }
                    }
                    // 车底氛围灯：四条灯带装在车底边往里 7 厘米，照在地上一圈，往外不到一米就没了，车底下暗得慢一半（对面那条也照过来）。加在 add 里，不吃上面那圈车底的黑；湿的地方另映出贴着车边的一条亮线，越光滑越细越亮。竖着的面不吃：车从玻璃上开进来时灯正贴着路面的断口，不扣掉，断口上面三排格子会跟着亮
                    [branch] if (road && _DaikokuNeon[0].a + _DaikokuNeon[1].a > 0) { [unroll] for (int k = 0; k < 2; k++) { float2 q = Edge(k, at.xy) + .07; float s = length(max(q, 0)) - .5 * min(max(q.x, q.y), 0); add += _DaikokuNeon[k].rgb * smoothstep(.2, .8, N.z) * (1.8 * exp(-s / .2) * col.rgb * INV_PI + .03 * wet * exp(-s / (.05 + .5 * rough))); } }
                    // 倒影：越糙竖着糊得越长
                    [branch] if (road && wet > 0 && _DaikokuCarRect.z > 0)
                    {
                        float4 r = 0; float w = 0, step_ = .6 + 9 * rough; [unroll] for (int k = -3; k <= 3; k++) { float g = exp(-k * k * .25); r += g * SAMPLE_TEXTURE2D_LOD(_DaikokuMirror, sampler_linear_clamp, (cell + float2(0, k * step_)) / CELLS, 0); w += g; }
                        float F = .04 + .96 * pow(1 - saturate(dot(N, _DaikokuV.xyz)), 5); add += r.rgb / w * F * wet; c *= 1 - r.a / w * F * wet;
                    }
                    float3 b = _DaikokuBoardUV.Load(m).rgb; c += add * air * (1 - .65 * step(.5, b.b));   // 情报板是哑光黑的，警灯扫过来字还要看得清
                    [branch] if (b.b > .5) { float k = Board(m.xy, b); c = c * (1 - k * air) + _DaikokuBoardGlow.rgb * k * air; }
                }
                [branch] if (_DaikokuTrafficOn > 0) { float4 k = _DaikokuTraffic.Load(m); c = c * (1 - k.a) + k.rgb; }   // 高架和下坡道上的普通车，连同它们的影子和车灯照亮的地面
                [branch] if (_DaikokuCarRect.z > 0) { float2 uv = (cell - _DaikokuCarRect.xy) / _DaikokuCarRect.zw; [branch] if (all(uv > 0) && all(uv < 1)) { float4 k = SAMPLE_TEXTURE2D_LOD(_DaikokuCarTex, sampler_linear_clamp, uv, 0); c = c * (1 - k.a) + k.rgb; } }   // 正好落在 2×2 个点中间，双线性就是平均
                [branch] if (rain > 0 && at.w > 0) { float3 mist = (_DaikokuFogA.rgb + _DaikokuFogB.rgb) / max(_DaikokuFogA.a + _DaikokuFogB.a, .01); c = lerp(c, mist, rain * .42 * smoothstep(4, 46, World(at.xyz).y)); }      // 雨幕：越远越白
                [branch] if (_DaikokuFlame > 0) { float2 d = _DaikokuFlameAt.zw - _DaikokuFlameAt.xy, p = cell - _DaikokuFlameAt.xy; float t = saturate(dot(p, d) / dot(d, d)), k = saturate(1.6 * (1 - t * .7) - length(p - d * t)); c = lerp(c, t < .45 ? float3(7.2, 9.9, 16) : float3(9, 3.2, .54), k); }   // 火舌：里面一小截蓝白，外面橙
                [unroll] for (int j = 0; j < 3; j++) { float2 d = (cell - _DaikokuPuff[j].xy) / max(_DaikokuPuff[j].z, .01); float k = _DaikokuPuff[j].w * exp(-dot(d, d) * 2); [branch] if (k > .004) { float3 E = 0, P = World(float3(_DaikokuFoot[0].xy, .4)), L; float far; [loop] for (int l = 0; l < (int)_DaikokuLamps.y; l++) E += Lamp(_DaikokuLampP[l], _DaikokuLampD[l], _DaikokuLampC[l], P, L, far); c = lerp(c, E * .9 / (4 * PI), k); } }   // 停着时的尾气：各盏灯照到的光往四面八方散
                float4 s = Smoke(cell);
                [branch] if (_DaikokuSmokeAt.w > 0)
                {
                    c *= 1 - .22 * SAMPLE_TEXTURE2D_LOD(_DaikokuSmokeShade, sampler_linear_clamp, cell / (8 * float2(84, 41)), 0).r;
                    [branch] if (s.a > 0) { float2 uv = (cell - _DaikokuSmokeBox.xy) * _DaikokuSmokeBox.zw, l = lerp(SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSmokeLamp, sampler_linear_clamp, uv, _DaikokuSmokeAt.x, 0).rg, SAMPLE_TEXTURE2D_ARRAY_LOD(_DaikokuSmokeLamp, sampler_linear_clamp, uv, _DaikokuSmokeAt.y, 0).rg, _DaikokuSmokeAt.z); c = c * (1 - s.a) + s.rgb + l.r * _DaikokuSmokeTail.rgb + l.g * _DaikokuSmokeHead.rgb; }
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
        Pass   // 2 碎屑：橡胶屑和沙粒，抛出去、弹一下、躺住（合片.py 画屑）。原图上 1–2 个像素，合到一格里只占 1/8 到 1/2
        {
            Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Bit { float4 a, b; };   // 飞起来的时刻、a、b、随机数（大于 1 是落叶）；往 a、b、上的速度、浓淡
            StructuredBuffer<Bit> _DaikokuBits; float4 _DaikokuBitsAt;   // 现在第几秒、1/曝光
            struct V { float4 h : SV_POSITION; nointerpolation float4 c : TEXCOORD0; };
            V vert(uint id : SV_VertexID)
            {
                V o; Bit q = _DaikokuBits[id / 6]; uint k = id % 6; float t = _DaikokuBitsAt.x - q.a.x; o.c = 0; o.h = 0; if (t < 0 || t > 2.2) return o;
                float land = (q.b.z + sqrt(q.b.z * q.b.z + .981)) / 9.81, up = min(t, land), h = max(.05 + q.b.z * up - 4.9 * up * up, .01), run = t < land ? t : land + clamp(t - land, 0, .35) * .35;
                bool leaf = q.a.w > 1; float sway = 0; if (leaf) { float x = t / .28; h = q.b.z * x * exp(1 - x) + .02; run = (1 - exp(-1.8 * t)) / 1.8; sway = .13 * sin(7 * t + q.a.w * 40) * min(x, 1); }   // 落叶：被车尾的气流卷起来，飘两下再落
                float2 cell = floor(Unwrap(World(float3(q.a.yz + q.b.xy * run + float2(0, sway), h))) * CELLS); if (any(cell < 0) || any(cell >= CELLS)) return o;
                float2 corner = float2(k == 1 || k == 2 || k == 4, k == 2 || k == 4 || k == 5); o.h = Clip((cell + corner) / CELLS, 0, float4(0, 0, CELLS));
                float alpha = Smoke(cell + .5).a, w = .85 * saturate((2.2 - t) / .8) * q.b.w * (1 - alpha * .8) * (1 - alpha) * (leaf ? .8 : q.a.w > .8 || q.a.w < .25 ? .5 : .125); o.c = float4((leaf ? float3(.34, .20, .06) : q.a.w > .62 ? float3(.30, .20, .13) : .004) * _DaikokuBitsAt.y, w); return o;
            }
            float4 frag(V i) : SV_Target { return i.c; }
            ENDHLSL
        }
        Pass   // 3 亮部（336×162，1 点 2 格）
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 frag(Full i) : SV_Target { int2 p = (int2)i.h.xy * 2; return float4((Bright(p) + Bright(p + int2(1, 0)) + Bright(p + int2(0, 1)) + Bright(p + int2(1, 1))) / 4, 1); }
            ENDHLSL
        }
        Pass   // 4 小晕：.0035 画宽 = 1.75 格，扣掉缩小和放大本身糊掉的
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 frag(Full i) : SV_Target
            {
                int2 p = (int2)i.h.xy; float wx = Wide(i.h.x * 2), kx = 1 / (2 * (1.75 * 1.75 * wx * wx - .917) / 4), ky = 1 / (2 * (1.75 * 1.75 - .917) / 4); float3 c = 0; float n = 0;
                [unroll] for (int y = -2; y <= 2; y++) [unroll] for (int x = -3; x <= 3; x++) { float w = exp(-x * x * kx - y * y * ky); c += w * _DaikokuHalf.Load(int3(clamp(p + int2(x, y), 0, int2(335, 161)), 0)).rgb; n += w; } return float4(c / n, 1);
            }
            ENDHLSL
        }
        Pass   // 5 缩到 84×41，1 点 8 格
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 frag(Full i) : SV_Target { int2 p = (int2)i.h.xy * 4; float3 c = 0; [unroll] for (int k = 0; k < 16; k++) c += _DaikokuHalf.Load(int3(min(p + int2(k % 4, k / 4), int2(335, 161)), 0)).rgb; return float4(c / 16, 1); }
            ENDHLSL
        }
        Pass   // 6 中晕加大晕：.012、.04 画宽 = 6、20 格，一次卷完，已经乘过权 .45、.40
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 frag(Full i) : SV_Target
            {
                int2 p = (int2)i.h.xy; float wx = Wide(i.h.x * 8); wx *= wx; float4 k = 1 / (2 * (float4(36 * wx, 36, 400 * wx, 400) - 15.9) / 64); float3 a = 0, b = 0; float na = 0, nb = 0;
                [loop] for (int y = -6; y <= 6; y++) [loop] for (int x = -9; x <= 9; x++) { float3 c = _DaikokuHalf.Load(int3(clamp(p + int2(x, y), 0, int2(83, 40)), 0)).rgb; float wa = exp(-x * x * k.x - y * y * k.y), wb = exp(-x * x * k.z - y * y * k.w); a += wa * c; na += wa; b += wb * c; nb += wb; } return float4(a / na * .45 + b / nb * .40, 1);
            }
            ENDHLSL
        }
        Pass   // 7 出格：曝光、色调映射、光晕、抖动、查色表
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            TEXTURE2D(_DaikokuGlow1); TEXTURE2D(_DaikokuGlow2); TEXTURE3D(_DaikokuLutA); TEXTURE3D(_DaikokuLutB);
            float4 frag(Full i) : SV_Target
            {
                int3 m = int3(i.h.xy, 0); uint2 p = uint2(m.x, 323 - m.y); float3 c = Display(_DaikokuGrid.Load(m).rgb * _DaikokuMix.y);
                float3 g = SAMPLE_TEXTURE2D_LOD(_DaikokuGlow1, sampler_linear_clamp, i.h.xy / CELLS, 0).rgb * .55 + SAMPLE_TEXTURE2D_LOD(_DaikokuGlow2, sampler_linear_clamp, i.h.xy / (8 * float2(84, 41)), 0).rgb; c = 1 - (1 - c) * (1 - saturate(g * _DaikokuMix.w));
                c = floor(clamp(floor(c * 255) + Bayer(p) * 13, 0, 255)) / 255; float3 q = floor(c * 63 + .5); q = float3(q.r, 63 - q.g, q.b) / 64 + .5 / 64;
                return Bayer(p + uint2(3, 5)) + .5 < _DaikokuMix.x ? SAMPLE_TEXTURE3D_LOD(_DaikokuLutB, sampler_point_clamp, q, 0) : SAMPLE_TEXTURE3D_LOD(_DaikokuLutA, sampler_point_clamp, q, 0);   // 换光时两张色表按抖动掺着用，不会整屏跳一下
            }
            ENDHLSL
        }
        Pass   // 8 上屏：整数算格子边界（10 个像素 3 格），再整屏平移防烧屏
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            TEXTURE2D(_DaikokuFinal); float4 _DaikokuShift;   // 往右、往下挪几个像素
            float4 frag(Full i) : SV_Target { uint2 p = clamp(int2(i.h.x, 1080 - i.h.y) - (int2)_DaikokuShift.xy, 0, int2(2239, 1079)), c = (p * 3 + 1) / 10; return float4(_DaikokuFinal.Load(int3(c.x, 323 - c.y, 0)).rgb, 1); }
            ENDHLSL
        }
        Pass   // 9 剪影人：一人一个方块（64×64 格），C# 已经从远到近排好。画在合成好的格子图上，颜色预乘
        {
            Blend One OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_DaikokuCarTex); float4 _DaikokuCarRect, _DaikokuFoot[2], _DaikokuFootAt[2];
            TEXTURE2D(_DaikokuTraffic); float _DaikokuTrafficOn; float4 _DaikokuGuest, _DaikokuGuestAt;   // 从出口开出去的那台普通车，写法同 Foot、FootAt。坡道和高架上的车都在人后面，不用比
            struct V { float4 h : SV_POSITION; nointerpolation float road : TEXCOORD3; nointerpolation float4 at : TEXCOORD0; nointerpolation float4 rim : TEXCOORD1; nointerpolation float3 corner : TEXCOORD2; };   // corner：左下角、横向拉宽多少；at：第几个人、手里亮的是什么、露多少、第几张画（翻的话 +4096）；rim.w：站在主车后面 = 1；road：站在从出口开出去的普通车后面 = 1
            /// 人在 p，车在 c、at（同 Foot、FootAt）：人是不是在车后面。人在车头车尾的方向上就比前后，在车的侧面就比左右。away：往 a、往 b 走一米，离镜头远多少
            float Behind(float2 p, float4 c, float4 at, float2 away) { float2 r = p - c.xy, along = float2(dot(r, c.zw), r.x * c.w - r.y * c.z); return (abs(along.x) > at.x ? along.x * dot(c.zw, away) : along.y * dot(float2(c.w, -c.z), away)) > 0; }
            V vert(uint id : SV_VertexID)
            {
                V o; uint n = id / 6, k = id % 6; float4 p = _DaikokuPeopleAt[n], d = _DaikokuPeopleDraw[n]; o.at = float4(n, d.w, p.w, d.x + d.y * 4096);
                float2 foot = floor(Unwrap(World(p.xyz)) * CELLS + .5); float wide = Wide(foot.x); float2 lo = foot - float2(round(32 * wide), 4), size = float2(ceil(64 * wide), 64); o.corner = float3(lo, wide);
                float2 corner = float2(k == 1 || k == 2 || k == 4, k == 2 || k == 4 || k == 5); o.h = Clip((lo + corner * size) / CELLS, 0, float4(0, 0, CELLS));
                float3 E = .02, P = World(p.xyz + float3(0, 0, 1.3)), L; float far; [loop] for (int l = 0; l < (int)_DaikokuLamps.y; l++) E += Lamp(_DaikokuLampP[l], _DaikokuLampD[l], _DaikokuLampC[l], P, L, far) / (4 * PI);
                float top = max(Max3(E.r, E.g, E.b), 1e-4); E *= clamp(top * 1.6, .14, .36) / top; float behind = 0, near = 1e3; float2 away = float2(Far(World(float3(1, 0, 0))), Far(World(float3(0, 1, 0)))) - Far(World(0));
                [unroll] for (int j = 0; j < 2; j++)      // 屏幕上离得最近的那台车说了算
                {
                    float4 c = _DaikokuFoot[j]; float x = abs(Unwrap(World(float3(c.xy, 0))).x * CELLS.x - foot.x); [flatten] if (_DaikokuFootAt[j].z < .5 || x >= near) continue;
                    near = x; behind = Behind(p.xy, c, _DaikokuFootAt[j], away);
                }
                o.road = _DaikokuTrafficOn * _DaikokuGuestAt.z * Behind(p.xy, _DaikokuGuest, _DaikokuGuestAt, away);
                o.rim = float4(E * _DaikokuPeopleGrid.w * .6, behind); return o;   // 边光：颜色跟着身边的灯，亮度夹在一个范围里——暗处也看得出人形，灯底下也不会比车抢眼
            }
            float4 frag(V i) : SV_Target
            {
                uint n = (uint)i.at.x; float4 p = _DaikokuPeopleAt[n]; float2 q = (i.h.xy - i.corner.xy) / float2(i.corner.z, 1); float4 smoke = Smoke(i.h.xy); float hidden = 1 - i.at.z, clear = 1 - hidden * hidden * hidden, one = _DaikokuPeopleGrid.w;   // 渐显要偏快：身后的车灯比人亮几十倍，差一成没遮住也会照穿
               
                [branch] if (i.rim.w > .5 && _DaikokuCarRect.z > 0) { float2 uv = (i.h.xy - _DaikokuCarRect.xy) / _DaikokuCarRect.zw; if (all(uv > 0) && all(uv < 1)) clear *= 1 - SAMPLE_TEXTURE2D_LOD(_DaikokuCarTex, sampler_linear_clamp, uv, 0).a; }
                [branch] if (i.road > .5) clear *= saturate((1 - _DaikokuTraffic.Load(int3(i.h.xy, 0)).a) * 25);   // 车身是实的（1），车底的影子最多 .96
                int draw = (int)i.at.w; bool flip = draw >= 4096; draw &= 4095; float x = clamp((flip ? 64 - q.x : q.x) - .5, 0, 63); int y = (int)q.y; int2 c = int2((int)x, min((int)x + 1, 63));   // 横向拉宽了，在左右两格之间取
                float d = Far(World(p.xyz + float3(0, 0, (q.y - 4) / 23.7))); float4 at = _DaikokuPos.Load(int3(i.h.xy, 0)); if (at.w > 0 && Far(World(at.xyz)) < d - (at.z > p.z + .14 ? .03 : .25)) discard;   // 绿篱、护栏、灯杆在人前面就挡住；脚下的地面放宽，不然脚底一排会闪
                uint columns = (uint)_DaikokuPeopleGrid.x, rows = (uint)_DaikokuPeopleGrid.y, which = (uint)draw; int2 cell0 = int2(which % columns, rows - 1 - which / columns) * 64; float4 t = lerp(_DaikokuPeople.Load(int3(cell0 + int2(c.x, y), 0)), _DaikokuPeople.Load(int3(cell0 + int2(c.y, y), 0)), frac(x));
                float body = t.r, rim = t.g * .6, lit = t.b * .7; float3 add = (float3(.0021, .0025, .0033) * body * one) * (1 - rim) + i.rim.rgb * (rim + t.a * .12 * (1 - body)); add = add * (1 - lit) + (i.at.y < .5 ? float3(.30, .42, .56) : i.at.y < 1.5 ? float3(1.9, .075, .035) : float3(1.5, 1.3, .95)) * one * lit; float a = 1 - (1 - body) * (1 - rim) * (1 - lit);
                return float4(add * (1 - smoke.a) + smoke.rgb * a, a) * clear;   // 烟已经在画面上了：人只压暗烟后面的东西，烟自己的颜色补回来
            }
            ENDHLSL
        }
        Pass   // 10 移轴：中间一条清楚，往上往下越来越虚，像拍沙盘。情报板和它的架子一直清楚（要看时间和温度）
        {
            HLSLPROGRAM
            #pragma vertex FullVert
            #pragma fragment frag
            float4 _DaikokuTilt;   // 从第几格往下开始虚、从第几格往上开始虚（都从画面底下数）、最底下虚几格、最顶上虚几格
            /// 这一格虚多大（半径，格）。down：画面这一列按「框斜」往下挪了几格，清晰的那一段跟着挪
            float Soft(int2 p, float down)
            {
                float y = p.y + .5 + down, r = y < _DaikokuTilt.x ? _DaikokuTilt.z * (_DaikokuTilt.x - y) / _DaikokuTilt.x : _DaikokuTilt.w * pow(saturate((y - _DaikokuTilt.y) / (324 - _DaikokuTilt.y)), .75);
                float4 at = _DaikokuPos.Load(int3(p, 0)); return at.w > 0 && abs(at.x - 6.5) < .9 && abs(at.y - 5.35) < 4.5 && at.z > .35 ? 0 : r;
            }
            float4 frag(Full i) : SV_Target
            {
                int2 p = (int2)i.h.xy; float3 G = OnGlass(float2(i.h.x / 672, .5)); float down = (G.z + _DaikokuUa.w * G.y + _DaikokuLevel.x) / _DaikokuV.w * 324, r = Soft(p, down); float3 c = _DaikokuGrid.Load(int3(p, 0)).rgb; [branch] if (r < .35) return float4(c, 1);
                float wide = Wide(i.h.x), n = 1, top = 24 / _DaikokuMix.y; c = min(c, top);   // 太亮的灯先压一压，不然一盏灯就是一大片白
                [loop] for (int k = 1; k <= 28; k++)      // 向日葵式的点，圆的光斑
                {
                    float d = sqrt(k / 28.) * r, a = k * 2.39996; float2 q = i.h.xy + float2(cos(a) * wide, sin(a)) * d; int2 u = clamp((int2)q, 0, int2(671, 323)); float w = smoothstep(d - .8, d + .2, Soft(u, down));   // 清楚的东西不许晕到虚的地方去
                    c += min(SAMPLE_TEXTURE2D_LOD(_DaikokuGrid, sampler_linear_clamp, q / CELLS, 0).rgb, top) * w; n += w;
                }
                return float4(c / n, 1);
            }
            ENDHLSL
        }
        Pass   // 11 下雨（DaikokuRain.hlsl），只在下雨时画
        {
            Blend One OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma vertex RainVert
            #pragma fragment RainFrag
            TEXTURE2D(_DaikokuNormal);
            #include "Assets/DaikokuPA/Shaders/DaikokuRain.hlsl"
            ENDHLSL
        }
    }
}
