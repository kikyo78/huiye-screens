using System;

/// <summary>台_戏.json（10_副屏/烘/打包.py 出的）：每一段编排里发动机怎么转、挡把在哪，每 2 帧记一个。rpm 十转、shake 十分之一、kick 十分之一像素、way 离停车的地方多少分米、speed 分米每秒。</summary>
[Serializable] public class DaikokuEngine
{
    [Serializable] public class Play { public string name; public int[] rpm, gear, lever, shake, kick, way, speed; }
    public Play[] plays;
    public Play Of(string name) { foreach (var p in plays) if (p.name == name) return p; return null; }
}
/// <summary>台_点.json：音响屏的点阵字，写法同 字模.json。</summary>
[Serializable] public class DaikokuDots
{
    public const int W = 160, H = 42; public string chars; public int[] x22, x11; public string[] rows;   // 上面 24 行是大字，下面 13 行是小字
    /// <summary>dots：160×42，亮 255，第一个是屏的左上角。x：左边从哪一列起，负的 = 居中。</summary>
    public void Put(byte[] dots, string s, bool big, int x, int y)
    {
        var at = big ? x22 : x11; int row = big ? 0 : 24, high = big ? 24 : 13; if (x < 0) { int w = 0; foreach (char c in s) { int i = chars.IndexOf(c); w += at[i + 1] - at[i]; } x = (W - w) / 2; }
        foreach (char c in s) { int i = chars.IndexOf(c); for (int j = 0; j < high; j++) for (int k = at[i]; k < at[i + 1]; k++) if (rows[row + j][k] == '#' && x + k - at[i] is >= 0 and < W && y + j is >= 0 and < H) dots[(y + j) * W + x + k - at[i]] = 255; x += at[i + 1] - at[i]; }
    }
}

/// <summary>副屏的中控台现在是什么样：跟着水冷屏那台车走。路口有车就点火、怠速、烧胎、换挡，没车就熄火，仪表灯暗下来；闭锁的时候音响屏打出「大黒PA 閉鎖」，警灯从右边一圈一圈扫过来。
/// 除了指针和灯自己慢慢跟上去的那一点惯性，全看 DaikokuState，所以两块屏对得上，也可以离线跑。</summary>
public sealed class DaikokuDash
{
    public const int Lamps = 13;                      // 天、光0–光8（第 1–9 个）、表、屏、键
    public readonly float[] lamp = new float[Lamps * 4], bars = new float[16], needle = new float[4], digits = new float[12];
    public float x, y, light = .62f; public int lever; public bool sign; public int minute = -1, cpuLoad, gpuLoad, ramLoad;   // 晃多少像素；仪表灯；挡把在第几个位置；下面几个是音响屏上写什么
    float rpm, drive, pass, cpu = 20, gpu = 20, red, spin; int gear; long beat = -1; bool warm;
    const float From = -118, To = 118;                // 指针从哪转到哪，度，0 = 正上
    const float Pole = 36, Slow = .4f, Sweep = .23f;   // 开起来以后路灯多少米一盏，从左到右扫过台面；再快也是 2.5 秒一盏，免得像在闪；扫过来的那盏多亮

    static readonly float[][] Night = Set((0, .062f, .092f, .120f), (8, .07f, .13f, .18f), (10, .5f, .38f, .22f), (11, .55f, .22f, .04f), (12, 1, 1, 1)),
        Dusk = Set((0, .16f, .15f, .20f), (8, 1.45f, .66f, .27f), (7, .35f, .16f, .07f), (10, .4f, .3f, .18f), (11, .5f, .2f, .04f), (12, .7f, .7f, .7f)),
        Day = Set((0, .50f, .57f, .64f), (6, .95f, .86f, .72f), (7, .45f, .40f, .34f), (11, .3f, .12f, .02f), (12, .06f, .06f, .06f));
    static float[][] Set(params (int k, float r, float g, float b)[] l) { var o = new float[Lamps][]; for (int i = 0; i < Lamps; i++) o[i] = new float[3]; foreach (var (k, r, g, b) in l) o[k] = new[] { r, g, b }; return o; }
    static float[][] Of(string light) => light == "白天" ? Day : light == "黄昏" ? Dusk : Night;
    static float Share(in DaikokuState s, string light) => (s.lightA == light ? 1 - s.mix : 0) + (s.lightB == light ? s.mix : 0);

    /// <summary>dt：离上一帧几秒。load：CPU、显卡、内存占用，NaN = 没有读数。</summary>
    public void Step(in DaikokuState s, DaikokuEngine e, double seconds, float dt, float cpuTemp, float gpuTemp, float cpuUse, float gpuUse, float ramUse)
    {
        if (!warm) dt = 9; dt = Math.Min(Math.Max(dt, 0), 9); float Go(float from, float to, float speed) => from + (to - from) * (1 - MathF.Exp(-speed * dt));
        // ── 发动机：正在动的那台车；没有就是停在路口等的那台 ──
        DaikokuEngine.Play p = null; float f = 0; bool here = false; for (int i = 0; i < 4; i++) { ref var c = ref s.cars[i]; if (!c.visible) continue; here = true; if (c.frame >= 0 && (p = e.Of(c.play)) != null) { f = c.frame / 2; break; } }
        int n = p?.rpm.Length ?? 0, a = Math.Min((int)f, Math.Max(n - 1, 0)); bool gone = p != null && f >= n + 8; float k = f - a; float At(int[] v) => p == null ? 0 : v[a] + (v[Math.Min(a + 1, n - 1)] - v[a]) * Math.Min(k, 1);   // 过路的车开出画面以后编排还往前放一秒多，那时候就算走了
        if (gone) { p = null; here = false; }
        rpm += Math.Min(Math.Max((p != null ? Go(rpm, At(p.rpm) * 10, 30) : Go(rpm, here ? 900 : 0, here ? 4 : 2.2f)) - rpm, -18000 * dt), 18000 * dt); if (p != null) { gear = p.gear[a]; lever = p.lever[a]; } else gear = lever = 0;   // 针再快也是一秒 18000 转，换车的时候不瞬移
        drive = Go(drive, p == null ? 0 : Smooth((At(p.speed) * .1f - 2) / 14), 2.5f); float noise = (Rnd((long)(seconds * 15), 1) - .5f) * (rpm < 300 ? 0 : rpm < 1300 ? 60 : rpm > 3500 ? 180 : 90);
        float shake = At(p?.shake) * .1f, t = (float)(seconds % 600) * 30; x = (MathF.Sin(t * 2.9f) * .5f + MathF.Sin(t * 4.7f) * .4f) * shake; y = -(MathF.Sin(t * 3.7f) * .9f + MathF.Sin(t * 5.3f) * .6f) * shake - At(p?.kick) * .1f;
        // ── 表 ──
        float night = Share(s, "夜"), day = Share(s, "白天"), dusk = Share(s, "黄昏"); light = Go(light, (here ? 1 : .62f) * (1 - .88f * day), 1.6f);
        cpu = Go(cpu, float.IsNaN(cpuTemp) ? 18 : cpuTemp, 3); gpu = Go(gpu, float.IsNaN(gpuTemp) ? 18 : gpuTemp, 3); needle[0] = Turn((cpu - 20) / 80); needle[1] = Turn((gpu - 20) / 80); needle[2] = Turn((rpm + noise) / 8000); needle[3] = Math.Max(light, .55f + .35f * day);
        Digits(0, cpuTemp); Digits(4, gpuTemp); digits[8] = gear == 0 ? 11 : gear; digits[11] = 1;
        // ── 灯 ──
        var A = Of(s.lightA); var B = Of(s.lightB); float dry = 1 - .6f * s.rain, glow = light / Math.Max(1 - .88f * day, .1f);
        for (int i = 0; i < Lamps; i++) for (int j = 0; j < 3; j++) lamp[i * 4 + j] = (A[i][j] + (B[i][j] - A[i][j]) * s.mix) * (i is >= 6 and <= 8 ? 1 - (1 - dry) * (1 - night) : i is 10 or 12 ? glow : i == 11 ? needle[3] : 1);
        // 头顶的路灯：左边那盏一直亮着（1 号位），开起来另外有一盏一盏从左扫到右，慢慢亮起来再慢慢暗下去。最亮不超过停着时的 1.35 倍
        pass += dt * Math.Min(At(p?.speed) * .1f / Pole, Slow); pass = drive < .01f ? 0 : pass - MathF.Floor(pass); float up = MathF.Sin(MathF.PI * pass); Street(.125f, night); Street(pass, drive * night * Sweep * up * up);
        // 警灯：右边来的红光，一秒一圈，从 8 号位扫到 5 号位
        red = Go(red, s.siren && s.shut > 1 ? 1 : 0, 1.2f); if (s.siren) spin = s.turn; if (red > .002f) for (int i = 5; i < 9; i++) { int to = (i + 1) * 4; float beam = MathF.Exp(4 * (MathF.Cos(2 * MathF.PI * (spin - .1f - (8 - i) * .06f)) - 1)), w = red * (.16f + .84f * beam) * (i == 8 ? 2.6f : i == 7 ? 1.5f : i == 6 ? .6f : .25f) * (1 - .75f * day); lamp[to] += w; lamp[to + 1] += w * .035f; lamp[to + 2] += w * .006f; }
        // ── 音响屏：时间、占用，频谱跟着转速走，一秒换 15 次 ──
        sign = s.closed && seconds % 6 < 4; minute = (int)(seconds % 86400 / 60); (cpuLoad, gpuLoad, ramLoad) = (Whole(cpuUse), Whole(gpuUse), Whole(ramUse)); long now = (long)(seconds * 15); if (now != beat)
        {
            beat = now; float force = Math.Min(1.1f, Math.Max(.06f, rpm / 6500));
            for (int i = 0; i < 16; i++) { float d = (i - 3 - 6 * force) / 4.5f; bars[i] = Math.Max((.25f + .75f * MathF.Exp(-d * d)) * (.3f + .7f * force) * (.55f + .45f * Rnd(now, i + 2)) * 12, bars[i] - 1.6f); if (sign) bars[i] = 0; else if (bars[i] < 1) bars[i] = 1; }
        }
        warm = true;
    }
    void Street(float at, float w) { if (w <= .001f) return; at *= 8; for (int i = 0; i < 9; i++) { float v = w * (Math.Max(0, 1 - Math.Abs(at - i)) + .26f * Math.Max(0, 1 - Math.Abs(at + 1 - i))); if (v <= 0) continue; int k = (i + 1) * 4; lamp[k] += v * .78f; lamp[k + 1] += v * .47f; lamp[k + 2] += v * .23f; } }
    void Digits(int at, float v)
    {
        if (float.IsNaN(v)) { digits[at] = digits[at + 1] = 10; digits[at + 3] = 2; return; }
        int n = Math.Min(Math.Max((int)MathF.Round(v), 0), 999), k = n > 99 ? 3 : n > 9 ? 2 : 1; digits[at + 3] = k; for (int i = k - 1; i >= 0; i--, n /= 10) digits[at + i] = n % 10;
    }
    static int Whole(float v) => float.IsNaN(v) ? -1 : (int)MathF.Round(v);
    static float Turn(float v) => (From + (To - From) * Math.Min(1.02f, Math.Max(-.02f, v))) * MathF.PI / 180;
    static float Smooth(float v) { v = Math.Min(1, Math.Max(0, v)); return v * v * (3 - 2 * v); }
    static float Rnd(long n, int k) { ulong x = (ulong)n * 0x9E3779B97F4A7C15UL ^ (ulong)(k + 1) * 0xC2B2AE3D27D4EB4FUL; x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 32; return (x & 0xFFFFFF) / 16777216f; }
    /// <summary>音响屏上的字，160×42 点。</summary>
    public void Write(DaikokuDots font, byte[] dots)
    {
        Array.Clear(dots, 0, dots.Length); if (sign) font.Put(dots, "大黒PA 閉鎖", true, -1, 2); else font.Put(dots, $"{minute / 60:00}:{minute % 60:00}", true, 5, 2);
        static string P(int v) => v < 0 ? "--" : v + "%"; font.Put(dots, $"CPU {P(cpuLoad)}  GPU {P(gpuLoad)}  MEM {P(ramLoad)}", false, -1, 28);
    }
}
