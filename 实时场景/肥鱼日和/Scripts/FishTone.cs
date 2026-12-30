using UnityEngine;

/// <summary>色调曲线，全工程只在这里定义一次：书桌、厨房的合成和她的反补偿都用它（着色器那半在 Shaders/FishTone.hlsl，系数由 Push 传过去）。
/// 曲线是 URP 的 Neutral（Color.hlsl 的 NeutralTonemap）。它会把 1.0 压到 0.63（线性），所以环境用曲线，她的颜色先乘反函数，
/// 中性白光、0 EV 下显示出来就是原画的颜色。要换曲线：改这里的 N、Inverse 和 hlsl 里同名的两个函数。</summary>
public static class FishTone
{
    const float A = .2f, B = .29f, C = .24f, D = .272f, E = .02f, F = .3f, White = 5.3f;
    /// <summary>反补偿的肩：显示值到 Knee 为止原样还原，再往上软着陆到 Top。不封顶的话 1.0 要反成 4.0，边缘抗锯齿会被白色吃掉。</summary>
    public const float Knee = .90f, Top = .95f;
    static float N(float x) => (x * (A * x + C * B) + D * E) / (x * (A * x + B) + D * F) - E / F;
    static readonly float Scale = 1 / N(White);
    /// <summary>场景值（线性）→ 显示值（线性，还没编码成 sRGB）。</summary>
    public static float Curve(float x) => N(Mathf.Max(x, 0) * Scale) * Scale;
    /// <summary>显示值 → 场景值，Curve 的反函数。</summary>
    public static float Inverse(float y)
    {
        float k = y / Scale + E / F, a = A * (1 - k), b = B * (C - k), c = D * (E - k * F);
        return (-b + Mathf.Sqrt(Mathf.Max(b * b - 4 * a * c, 0))) / (2 * a) / Scale;
    }
    /// <summary>她要显示成 y 时，着色器实际输出多少（带肩）。</summary>
    public static float Undo(float y) => Inverse(y > Knee ? Knee + (Top - Knee) * (1 - Mathf.Exp(-(y - Knee) / (Top - Knee))) : y);
    static readonly int IdA = Shader.PropertyToID("_FishToneA"), IdB = Shader.PropertyToID("_FishToneB"), IdC = Shader.PropertyToID("_FishToneC");
    /// <summary>测试用：她不做反补偿（量「原画颜色」的参照图）。</summary>
    public static bool NoUndo;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => NoUndo = false;   // 辉叶关了域重载（S5）
    /// <summary>每次 Render、每次合成之前调。没调过时系数全是 0，她的着色器就不补偿（材质预览、别的工程里照旧）。</summary>
    public static void Push()
    {
        Shader.SetGlobalVector(IdA, new Vector4(A, B, C * B, D * E)); Shader.SetGlobalVector(IdB, new Vector4(D * F, E / F, Scale, 1 / Scale)); Shader.SetGlobalVector(IdC, new Vector4(Knee, Top, NoUndo ? 0 : 1, 0));
    }
}
