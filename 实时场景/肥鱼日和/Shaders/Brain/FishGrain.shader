// 米流：一张装着 240 粒米的网格，下落全在顶点里算。_Flow：出口高、落点高、开闸时刻、关闸时刻（和 _Clock 同一把钟）。先落的先到，关闸后最后几粒落完为止。
Shader "DaFeiYu/Grain"
{
    Properties { _Flow ("出口高、落点高、开、关", Vector) = (4.321,1.247,0,0) _Clock ("时刻", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+5" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../FishRoom.hlsl"
            float4 _Flow; float _Clock; struct A { float4 p : POSITION; float3 n : NORMAL; float2 id : TEXCOORD1; }; struct V { float4 h : SV_POSITION; float3 c : TEXCOORD0; };
            float H(float n) { return frac(sin(n * 127.1 + 3.7) * 43758.5453); }
            static const float3 Thru = float3(.77, .66, .55);   // 米里透出来的颜色，和箱里那份材质的 _Scatter 一样
            float3 wrap(float3 n, float3 l) { float d = dot(n, l), w = saturate((d + .8) / 1.8); return w + Thru * (1 - w) * saturate(d * .5 + .5); }
            V vert(A a)
            {
                V o; float s = a.id.x, T = .62, x = _Clock / T + frac(s * .618034), u = frac(x), born = _Clock - u * T, turn = floor(x); bool on = born >= _Flow.z && born <= _Flow.w;   // 按黄金分割错开：哪一段都不缺米；随机错开会一团一团地断
                float y = lerp(_Flow.x, _Flow.y, .32 * u + .68 * u * u), ang = H(s + turn) * 6.28, rad = (.006 + .016 * H(s + turn * 1.7)) * (1 + .8 * u);
                float tip = sin(ang * 3 + u * (5 + 4 * H(s + 5))) * lerp(.9, .25, u), cs = cos(tip), sn = sin(tip); float3 p = a.p.xyz * float3(1 - .25 * u, 1, 1 - .25 * u), n = a.n; p.xy = float2(cs * p.x - sn * p.y, sn * p.x + cs * p.y); n.xy = float2(cs * n.x - sn * n.y, sn * n.x + cs * n.y);   // 只左右歪，越落越直：翻跟头时竖不起来，连不成一股
                p.y += clamp(p.y * 70, -1, 1) * .025 * u;   // 越落越快，顺着下落拉长一点，当运动模糊用；上半粒往上挪、下半粒往下挪，两头还是圆的
                float3 w = p + float3(cos(ang) * rad, y, sin(ang) * rad + .02); o.h = on ? TransformObjectToHClip(w) : float4(0, 0, -1, 1);
                // 和箱里的米吃同一份光（FishSoft、3 号点位）：原来吃的是她那份补过光的环境色，傍晚和夜里比箱里的米亮一截
                float3 rp = roomPos(TransformObjectToWorld(w)), sky = roomSH(3, n); float key = lum(sky) * _FishKey.w * .21 * (1 - _FishBack.z * smoothstep(-.05, .05, rp.y - _FishTop.a));
                float3 lit = sky + Thru * roomSH(3, -n) * .5 + _FishKeyCol.rgb * key * wrap(n, _FishKey.xyz) + _MainLightColor.rgb * .8 * roomSun(rp) * ballSun(rp) * wrap(n, _FishSunAt.xyz);   // 太阳打八折：箱里的米有凹缝，晒到时也没有整粒那么亮
                o.c = lerp(float3(.72, .58, .44), float3(1.02, .87, .69), H(s + 2)) * (.5 + .5 * saturate(n.z)) * lit; return o;   // 侧边暗一半：没有描边、没有影子，靠它一粒一粒分得开
            }
            float4 frag(V i) : SV_Target { return float4(i.c, 1); }
            ENDHLSL
        }
    }
}
