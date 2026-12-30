// 色调曲线的着色器半边。系数只在 Scripts/FishTone.cs 里写一次，由 FishTone.Push 传进来；合成（书桌、厨房）和她的反补偿都用这两个函数。
#ifndef FISH_TONE
#define FISH_TONE
float4 _FishToneA;   // a, b, c·b, d·e
float4 _FishToneB;   // d·f, e/f, 白点缩放, 1/白点缩放
float4 _FishToneC;   // 反补偿的肩：起点、上限；开关
float3 fishToneN(float3 x) { return (x * (_FishToneA.x * x + _FishToneA.z) + _FishToneA.w) / (x * (_FishToneA.x * x + _FishToneA.y) + _FishToneB.x) - _FishToneB.y; }
// 场景值（线性）→ 显示值（线性，还没编码成 sRGB）
float3 fishTone(float3 x) { return fishToneN(min(max(x, 0), 400) * _FishToneB.z) * _FishToneB.z; }
float3 fishToneInverse(float3 y)
{
    float3 k = y * _FishToneB.w + _FishToneB.y, a = _FishToneA.x * (1 - k), b = _FishToneA.z - _FishToneA.y * k, c = _FishToneA.w - _FishToneB.x * k;
    return (-b + sqrt(max(b * b - 4 * a * c, 0))) / (2 * a) * _FishToneB.w;
}
// 她算好的显示值 → 场景值：过完同一条曲线正好变回来
float3 fishUndo(float3 y)
{
    if (_FishToneC.z < .5) return y;
    float s = _FishToneC.y - _FishToneC.x; float3 over = max(y - _FishToneC.x, 0);
    return fishToneInverse(min(y, _FishToneC.x) + s * (1 - exp(-over / s)));
}
#endif
