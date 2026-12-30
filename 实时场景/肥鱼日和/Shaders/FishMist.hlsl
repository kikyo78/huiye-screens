// FishMist.shader 后四遍共用的量和函数。不和 FishRoom.hlsl 一起包含：日光只从「日光小图」里取，小图才是 roomSun 打出来的。
#ifndef FISH_AIR
#define FISH_AIR
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
float4x4 _AirToWorld;
#ifndef FISH_ROOM
float4x4 _FishToRoom; float4 _FishLeafU, _FishLeafV, _FishLeafT;   // FishLight 写的：位置 → 窗上的 u、v、走了多远
#endif
TEXTURE2D(_AirGobo); TEXTURE2D(_AirFog0); TEXTURE2D(_AirFog); TEXTURE2D(_AirNear);
float4 _AirSize;       // 低分辨率图：宽、高、1/宽、1/高
float4 _AirLo, _AirHi; // 房间的范围；_AirLo.w 到她头那里的距离；_AirHi.w 有没有太阳阴影图
float4 _AirBeam;       // rgb 光柱颜色 × 浓度；a 每走 1 BU 淡多少
float4 _AirHaze;       // rgb 薄雾的颜色；a 最多盖住多少
float4 _AirThick;      // 每 1 BU 积多少雾：整间屋、她身后再加；z 光柱条纹的反差；w 慢慢翻的相位
float4 _AirSheet;      // 最浓的那一片：多厚（窗洞半宽的倍数）、别处还有几成、反差以多亮为中点、她身前剩几成
float4 _AirWin;        // 窗口那团天光：rgb，a 半径；位置在 _AirWinAt
float4 _AirWinAt, _AirLampAt, _AirLampDir, _AirLamp, _AirStairAt, _AirStair;   // At.w 半径；_AirLampDir.w 外锥的 cos
float4 _AirSignA, _AirSignB;   // 两块指示牌（房间局部）；A.w 那里的雾薄掉几成，B.w = 1 / 范围²
float4 _AirHead;       // 她的头（世界），w 半径：尘埃飘到她脸前面就藏起来
float4 _AirDust;       // 尘埃：x 半径（BU）、y 对焦面离眼睛多远、z 离开对焦面 1 BU 糊开多少、w 一个像素在 1 BU 外多大
float4 _AirCount;      // 各组到第几颗为止：屋里、灯下、楼梯口、近处的圆斑
float4 _AirDustSun, _AirDustLamp, _AirDustStair, _AirDustTop, _AirLampBox; float _AirTime, _AirOnly; float4 _AirMoteLo, _AirMoteHi;
struct F { float4 h : SV_POSITION; float2 uv : TEXCOORD0; };
F full(uint id : SV_VertexID) { F o; o.h = GetFullScreenTriangleVertexPosition(id); o.uv = GetFullScreenTriangleTexCoord(id); return o; }
// 这个像素后面的东西有多远（原始深度）。_AIR_DIRECT：直接读相机的 4 个采样，合并的办法和 URP 拷深度图时一样（CopyDepthPass.hlsl：取最远的）
#ifdef _AIR_DIRECT
Texture2DMS<float, 4> _AirDeep;
float rawDepth(float2 uv)
{
    int2 p = min(int2(uv * _ScreenSize.xy), int2(_ScreenSize.xy) - 1); float4 z = float4(_AirDeep.Load(p, 0), _AirDeep.Load(p, 1), _AirDeep.Load(p, 2), _AirDeep.Load(p, 3));
#if UNITY_REVERSED_Z
    return min(min(z.x, z.y), min(z.z, z.w));
#else
    return max(max(z.x, z.y), max(z.z, z.w));
#endif
}
#else
float rawDepth(float2 uv) { return SampleSceneDepth(uv); }
#endif
float3 toRoom(float3 w) { return mul(_FishToRoom, float4(w, 1)).xyz; }
// 这一点有多少太阳（不含她和家具的影子）。lod：一步跨过多大一片，就取多糊的一级
float beam(float3 q, float lod)
{
    float4 g = SAMPLE_TEXTURE2D_LOD(_AirGobo, sampler_LinearClamp, (q.xy - _AirRect.xy) / _AirRect.zw, lod); float t = q.z;
    return t < _AirFar.y ? lerp(g.x, g.y, saturate((t - _AirFar.x) / (_AirFar.y - _AirFar.x))) : t < _AirFar.z ? lerp(g.y, g.z, (t - _AirFar.y) / (_AirFar.z - _AirFar.y)) : lerp(g.z, g.w, saturate((t - _AirFar.z) / (_AirFar.w - _AirFar.z)));
}
float shade(float3 w) { float4 c = mul(_MainLightWorldToShadow[0], float4(w, 1)); return any(c.xyz != saturate(c.xyz)) ? 1 : SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, c.xyz); }
#endif
