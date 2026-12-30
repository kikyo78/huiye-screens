// 房间的光，环境、纱帘、玻璃和她共用。全部是全局量，FishLight.Push 在每次 Render 前写（两台相机各写各的）。
// 坐标都先换到房间局部（Unity 轴，BU）：书桌窗墙 z = 0、拱门墙 x = 0；厨房墙在 −z。
#ifndef FISH_ROOM
#define FISH_ROOM
TEXTURE2D(_FishLM);      // 合成好的光照贴图（辐照度 / π，已乘权重），不含台灯
TEXTURE2D(_FishLampLM);  // 台灯那一层单独留着：要乘会动的东西投下的影子
TEXTURE2D(_FishRF);      // 合成好的反射：八面体展开，五级粗糙度从上往下排
TEXTURE2D(_FishLeaf);    // 叶影：R 近处那层枝叶、G 远处那层（1 = 透光），B、A 是糊一档的
float4x4 _FishToRoom;
float4 _FishLampW;       // rgb 台灯层权重；a 1 = 开着
float4 _FishSH[42];      // 六个点位的 SH（每点 7 个向量，排法同 unity_SHA* / SHB* / SHC）
float4 _FishBalls[8];    // 她身上的遮蔽球（房间局部，w 半径），在桌面上压出贴地的暗
float4 _FishBoxLo, _FishBoxHi, _FishReflAt;   // 反射的盒投影；_FishReflAt.w 反射总强度
float4 _FishLeafU, _FishLeafV, _FishLeafT;    // 沿太阳方向投到窗平面：u、v、走过的距离，都是位置的线性函数
float4 _FishLeafK;       // 近层、远层一张图铺多宽的倒数；叶影深浅；屋里每走 1 BU 往糊的那档混多少
float4 _FishLeafM;       // 两层各自挪到哪：太阳方向 × 那层离窗多远（所以叶影一天里在窗格里滑），加上风
float4 _FishPane;        // 太阳进得来的那一块窗洞（窗墙内表面上）：左、下、右、上；墙厚斜着挡掉的那一边已经扣了
float4 _FishPanes[5];    // 玻璃的净格子（布局的 glass_u、glass_v，已经按太阳方向斜着扣掉窗扇的厚度）：四段 u 的起、止，四段 v 的起、止；第五段 u 起止、v 起止（书桌没有）
float4 _FishBars;        // 纱帘挡到 u 多少、帘后还剩多少光、每走 1 BU 影子糊开多少
float4 _FishGlow[8];     // 发光件的强度：1 台灯 3 提灯 4 灯带 5 液晶屏 6 窗外 7 笔记本；a = 夜里那张图的比例
float4 _FishBack;        // 窗外四张图的权重：日、夕阳、夜、阴
float4 _FishSunAt;       // 指向太阳（房间局部）；a 1 = 这间屋不画阴影图，她的影子用遮蔽球投（厨房）
float4 _FishMat;         // 叠好的毯子压在桌上那一块：x、z、半宽、半长（盖在身上时挪到老远）
float4 _FishPosts[4];    // 立在台面上不动的东西（只用前三个，第四个空着，换成了 _FishMat）：x、z、底半径、多深
float4 _FishTop;         // 灯带直照没进光照贴图的东西：rgb 颜色 × 强度，a 灯带发光面的高度（厨房）；书桌是 0
float4 _FishTopCut;      // 灯带在哪：x 前后位置 z，y 半长（沿 x）；zw 不用
float4 _FishWash;        // 灯带正下方墙上那一片（绿萝的叶子也吃）：rgb 颜色 × 强度，a 往下多远暗到 1/e（BU）；书桌是 0，灯带关着时 rgb 是 0
float4 _FishKey;         // 最亮的那一处在哪边（房间局部单位向量）：白天是窗，夜里是台灯 / 灯带；a 比四周亮几倍
float4 _FishKeyCol;      // 它的颜色（亮度约为 1）；a 瓷砖墙的环境光乘多少（夜里把墙压下去，米才跳出来）

float3 roomPos(float3 w) { return mul(_FishToRoom, float4(w, 1)).xyz; }
float3 roomDir(float3 d) { return normalize(mul((float3x3)_FishToRoom, d)); }
float3 roomSH(int k, float3 n)
{
    k *= 7; float4 q = float4(n, 1), b = n.xyzz * n.yzzx;
    return max(0, float3(dot(_FishSH[k], q), dot(_FishSH[k + 1], q), dot(_FishSH[k + 2], q)) + float3(dot(_FishSH[k + 3], b), dot(_FishSH[k + 4], b), dot(_FishSH[k + 5], b)) + _FishSH[k + 6].rgb * (n.x * n.x - n.y * n.y));
}
float lum(float3 c) { return dot(c, float3(.2126, .7152, .0722)); }
// 灯带（米盒托底下一条朝下发光的线光源，12-25 挪的）直照没进光照贴图的东西：电饭煲、碗、绿萝（瓷砖墙上那一片另算，见 ledWash）。按到灯带最近那一点的距离衰减；
// 只照灯带以下、面朝着它的地方（发光面朝下：越在正下方越亮，和灯带一样高就没有了）。灯带以上（米、米盒、盒托、上面的墙）一点都不给，
// 那里只有烘进 SH、光照贴图的弹光和环境光。不算遮挡
float3 topLight(float3 p, float3 n) { float3 d = float3(clamp(p.x, -_FishTopCut.y, _FishTopCut.y), _FishTop.a, _FishTopCut.x) - p; float r = length(d) + 1e-4; d /= r; return _FishTop.rgb * (saturate(d.y) * saturate(dot(n, d)) / (r + .8)); }
// 灯带正下方的瓷砖墙（12-25，照效果图 13b）：紧贴灯带最亮、往下渐暗，灯带发光面以上一点没有。灯带离墙 1.1 BU、发光面朝下，烘出来的墙最亮处在灯带下面 0.6 BU，
// 正面看像灯带底下一截是暗的；这一片只给瓷砖墙，补上「贴墙洗下来」的样子。不算遮挡
float3 ledWash(float3 p) { float h = _FishTop.a - p.y; return _FishWash.rgb * (smoothstep(0, .025, h) * exp(-max(h, 0) / max(_FishWash.a, .01))); }
// 金属、釉面、缎子反射到的「棚子」：上亮下暗的墙、一条软边的亮窗（夜里是灯）、对面一条弱的。亮度和颜色跟着这里的环境光走，昼夜自动变。
// 烘好的反射图里，观众那一侧是空的，正对观众的金属只照得到桌面，看着像木头、像脏铜
float3 studio(int probe, float3 p, float3 r, float rough)
{
    float3 a = roomSH(probe, r) * .5 + roomSH(probe, float3(0, 1, 0)) * .5 + topLight(p, r); float L = lum(a); a = lerp(a, L * float3(.97, 1, 1.05), .88); r = normalize(r + (p - _FishReflAt.xyz) * .16);   // 灯带只给反射方向朝着它的地方（12-25 复看：以前按「朝上」算，开盖后立着、正对镜头的内盖也吃满灯带，夜里亮得像白天）
    float up = smoothstep(-.7, .7, r.y), w = lerp(.10, .42, rough); float2 h = normalize(r.xz + 1e-4), k = normalize(_FishKey.xz + 1e-4);
    float lie = smoothstep(0, .5, length(r.xz));   // 反射朝正上、正下时没有水平方位：碗底正中左右一翻就是一个尖
    float key = smoothstep(1 - w, 1 - w * .25, dot(h, k)) * lie, back = smoothstep(1 - w * .8, 1, dot(h, float2(-k.x, k.y))) * .35 * lie;
    a *= 1 - .5 * (1 - rough) * exp(-36 * (r.y + .10) * (r.y + .10));   // 桌沿那条暗线：金属有了它才不像瓷
    float3 vw = roomDir(UNITY_MATRIX_V[2].xyz); float face = lerp(.5, smoothstep(.15, .95, dot(h, normalize(vw.xz + 1e-4))), lie);   // 正对观众的那一面照见屋子这一侧（墙、天花板的回光）：没有它，碗正中间是一块倒三角的黑
    a *= 1 + .62 * face * (1 - smoothstep(.1, .7, abs(r.y)));
    return a * lerp(lerp(.26, .72, face), 1.12, up) + L * _FishKeyCol.rgb * (_FishKey.w * (key + back) * lerp(.18, 1, smoothstep(-.45, .35, r.y)));
}

// ---------------- 太阳穿过那一扇窗和外面的叶子 ----------------
// 屋里晒到太阳的唯一依据：从 p 沿太阳方向退到窗墙上，落在窗洞里才有光。房间、道具、走廊、纱帘、玻璃、她都只走这一个函数，月光也是。
// 返回 x：窗格（洞 × 棂子 × 纱帘）；y：再乘叶影。都是 0…1，不含实时阴影。窗洞外面的像素在采样之前就返回了
// blur：另外再糊开多少（纱帘用）
float inPanes(float x, float4 lo, float4 hi, float2 last, float k) { float4 a = saturate((x - lo) * k + .5), b = saturate((x - hi) * k + .5); float2 c = saturate((x - last) * k + .5); a *= a * (3 - 2 * a); b *= b * (3 - 2 * b); c *= c * (3 - 2 * c); return dot(a - b, 1) + c.x - c.y; }
float2 sunPane(float3 p, float blur)
{
    float4 q = float4(p, 1); float t = max(dot(q, _FishLeafT), 0), e = .008 + t * _FishBars.z + blur; float2 uv = float2(dot(q, _FishLeafU), dot(q, _FishLeafV));   // t 走了多远，e 影子的软边：离窗越远越糊
    float4 d = float4(uv - _FishPane.xy, _FishPane.zw - uv); float2 o = 0; UNITY_BRANCH if (min(min(d.x, d.y), min(d.z, d.w)) > 0)   // 软边整个收在洞里面：洞外一点都没有，也不采样
    {
        d = smoothstep(0, e * 2, d); float hole = d.x * d.y * d.z * d.w, k = .5 / e, pane = inPanes(uv.x, _FishPanes[0], _FishPanes[1], _FishPanes[4].xy, k) * inPanes(uv.y, _FishPanes[2], _FishPanes[3], _FishPanes[4].zw, k);
        float far = saturate(t * _FishLeafK.w), lod = log2(e * 1024) - 1.9;
        float4 a = SAMPLE_TEXTURE2D_LOD(_FishLeaf, sampler_TrilinearRepeat, uv * _FishLeafK.x + _FishLeafM.xy, clamp(lod + log2(_FishLeafK.x), 0, 4)), b = SAMPLE_TEXTURE2D_LOD(_FishLeaf, sampler_TrilinearRepeat, uv * _FishLeafK.y + _FishLeafM.zw, clamp(lod + log2(_FishLeafK.y), 0, 4));
        float leaf = lerp(1, .09 + .91 * smoothstep(.12, .88, lerp(a.r, a.b, far)) * smoothstep(.12, .88, lerp(b.g, b.a, far)), _FishLeafK.z); leaf = max(leaf, 0);   // 浓淡拉过 100% 时别减成负的光
        o = hole * pane * float2(1, leaf); float2 veil = hole * _FishBars.y * float2(1, .62);   // 纱帘后面：光弱一半，棂子和叶子都化开了
        o = lerp(o, veil, smoothstep(.05, -.05, uv.x - _FishBars.x) * saturate(t * 5 - 1));   // 纱帘自己、窗墙上的东西（t 很小）不算在帘子后面
    }
    return o;
}
float2 sunPane(float3 p) { return sunPane(p, 0); }
float roomSun(float3 p) { return sunPane(p).y; }

// ---------------- 反射 ----------------
float3 reflTile(float2 o, float k) { return SAMPLE_TEXTURE2D_LOD(_FishRF, sampler_LinearClamp, float2((o.x * 94 + 1) / 96, 1 - (k * 96 + o.y * 94 + 1) / 480), 0).rgb; }
float3 roomRefl(float3 p, float3 r, float rough)
{
    float3 a = (_FishBoxHi.xyz - p) / r, b = (_FishBoxLo.xyz - p) / r, m = max(a, b); float t = max(min(m.x, min(m.y, m.z)), 0); r = normalize(p + r * t - _FishReflAt.xyz);   // 盒投影：反射跟着位置走
    float3 d = r / (abs(r.x) + abs(r.y) + abs(r.z)); float2 o = d.xz; if (d.y < 0) o = (1 - abs(o.yx)) * (o >= 0 ? 1 : -1); o = o * .5 + .5;
    // 五级：.06 .22 .42 .68 1
    float k = rough < .22 ? (rough - .06) / .16 : rough < .42 ? 1 + (rough - .22) / .20 : rough < .68 ? 2 + (rough - .42) / .26 : 3 + (rough - .68) / .32; k = clamp(k, 0, 4); float f = floor(min(k, 3));
    return lerp(reflTile(o, f), reflTile(o, f + 1), k - f) * _FishReflAt.w;
}
float3 envBRDF(float3 f0, float rough, float nv)   // Karis 的近似
{
    float4 r = rough * float4(-1, -.0275, -.572, .022) + float4(1, .0425, 1.04, -.04); float a = min(r.x * r.x, exp2(-9.28 * nv)) * r.x + r.y; float2 s = float2(-1.04, 1.04) * a + r.zw; return f0 * s.x + s.y;
}
float ggx(float3 N, float3 V, float3 L, float rough)
{
    float3 H = normalize(L + V); float a = max(rough * rough, .015), nh = saturate(dot(N, H)), lh = saturate(dot(L, H)), q = nh * nh * (a * a - 1) + 1; return a * a / (4 * q * q * max(.1, lh * lh) * (a + .5));   // URP 的 DirectBRDFSpecular（没乘 F0）
}
// 她投在墙、锅、地板上的软影：遮蔽球沿太阳方向投过来，离得越远边越软。厨房用它代替阴影图（省一整遍），她进门出门时别的东西也不会突然多出影子
float ballSun(float3 p)
{
    if (_FishSunAt.a < .5) return 1; float o = 1;
    UNITY_UNROLL for (int i = 0; i < 8; i++) { float3 d = _FishBalls[i].xyz - p; float t = dot(d, _FishSunAt.xyz), q = sqrt(max(dot(d, d) - t * t, 0)), r = _FishBalls[i].w * 1.12, s = .02 + max(t, 0) * .10; o *= 1 - saturate((r + s - q) / (2 * s)) * saturate(t / r); }
    return o;
}
// 搁板、碗、藤、米盒投在瓷砖墙上的影子：FishLight.Cast 沿太阳把它们压平画好的一张小图，太阳走一小步才重画，平时只是取四个点
TEXTURE2D(_FishCast); float4 _FishCastAt;   // 图盖住墙上哪一块：左、下、1 / 宽、1 / 高
float tileShade(float3 p)
{
    float2 u = (p.xy - _FishCastAt.xy) * _FishCastAt.zw, d = _FishCastAt.zw * .008; float s = 0;
    UNITY_UNROLL for (int k = 0; k < 4; k++) s += SAMPLE_TEXTURE2D_LOD(_FishCast, sampler_LinearClamp, u + d * float2(k & 1 ? 1 : -1, k & 2 ? .6 : -.6) * (k == 0 || k == 3 ? 1 : .6), 0).r; return 1 - s * .25;
}
// 她贴着桌面、地板的那一圈暗
float ballShade(float3 p, float3 n)
{
    float o = 1; UNITY_UNROLL for (int i = 0; i < 8; i++) { float3 d = _FishBalls[i].xyz - p; float r2 = _FishBalls[i].w * _FishBalls[i].w, d2 = max(dot(d, d), r2); o *= 1 - saturate(dot(n, d) * rsqrt(d2) + .15) * r2 / d2 * .75; }
    UNITY_UNROLL for (int j = 0; j < 3; j++) { float d = length(p.xz - _FishPosts[j].xy) - _FishPosts[j].z; o *= 1 - _FishPosts[j].w * exp(-max(d, 0) * 16) * saturate(1 - p.y * 12); }   // 笔筒、台灯、树桩脚下那一圈：64 采样的烘焙里只比四周暗一成，看着会飘
    return o * (1 - .72 * exp(-length(max(abs(p.xz - _FishMat.xy) - _FishMat.zw, 0)) * 9) * saturate(1 - p.y * 12));
}
#endif
