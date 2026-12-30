using System;

/// <summary>车流.json（08_实时/车流/打包车流.py 出的）：有哪些车、哪几条道、什么车配什么颜色。网格和光在 车流网.bytes 里，起止都写在这里。</summary>
[Serializable] public class DaikokuRoads
{
    [Serializable] public class Car { public string 名, 剖; public float 长, 宽, 高, 腰, 前轴, 后轴, 轮R, 钩, 灯远; public int 挂 = -1, 合 = -1, 边起, 边数, 点起, 点数; public int[] 箱; public float 车厢亮; public float[] 漆, 漆2, 柜, 牌; }   // 前轴、后轴：摆在路上靠这两个点（挂车的前轴是牵引销）；钩：牵引座的 x；挂：后面拖着第几台；漆：一组四个数，线性颜色和份额；剖：剖面用哪台车的，不写就是名；合：跳灯合着的那一份是第几台；箱：只有出租车有，漆 的每一行（一种涂装）顶上是第几种灯箱
    [Serializable] public class Lane { public string 名; public float 比, 速, 隔, 步, 长; public float 忙, 闲, 重; public int 光起, 光数; public float 光步; public bool 矮; public float[] 点; }   // 比：车缩到多大；隔：两台车的格子有多长（米）；忙、闲：白天、深夜一个格子里有车的机会；重：货车大巴最多占几成；矮：上面有桥，高的车不走；点：a、b、h 一组，步米一个
    [Serializable] public class Pick { public int 车; public float 白天, 深夜; public bool 重, 高; }
    public Car[] 车; public Lane[] 道; public Pick[] 选; public int[] 改; public int 点数, 边数, 光数, 天宽, 天高;   // 改：四台改装车是第几台，次序同 DaikokuShow.Names；没有就没有改装车
}
/// <summary>路上的一台车这一刻的样子。x、y：车头方向、左手方向（场景坐标，单位长）；o：车轴原点。</summary>
public struct DaikokuRide { public int car, lane; public float s, scale, roll; public float ox, oy, oz, fx, fy, fz; public int paint; public bool lamps; }

/// <summary>高架和右边下坡道上的普通车，还有下坡道上混着的改装车。和 DaikokuShow 一样是纯函数：一条道分成一格一格往前走，每一格来不来车、来什么车、什么颜色，都由格子的号码算出来，所以不用记上一帧，也不会忽然冒出来或者没掉。</summary>
public static class DaikokuTraffic
{
    public const int Most = 40;
    /// <summary>hour、seconds、live 同 DaikokuShow.At，s 是它这一刻算出来的。返回有几台，写在 o 里（挂车算单独一台，紧跟在车头后面）。</summary>
    public static int Fill(DaikokuRoads r, float hour, double seconds, bool live, in DaikokuState show, DaikokuRide[] o)
    {
        bool held = show.held; int n = 0; if (show.guest >= 0) Guest(r, held || !live ? hour : (float)(seconds % 86400 / 3600), show.guest, show.guestSeed, ref n, o); double t = live ? seconds : hour * 3600.0;
        for (int l = 0; l < r.道.Length; l++)
        {
            var d = r.道[l]; if (d.忙 <= 0) continue; double go = t * d.速 / d.隔, first = Math.Floor(go - (d.长 + 12) / d.隔);      // 第 k 格的头在 (go − k) × 隔 米处
            for (double k = Math.Floor(go) + 1; k >= first && n < o.Length - 1; k--)
            {
                float at = held || !live ? hour : (float)(k * d.隔 / d.速 % 86400 / 3600), busy = Busy(at); if (!Comes(l, d, k, busy)) continue;      // 来不来按它上路的钟点定，走到半路不会变
                double pick = k * .6180339887498949 + .15 * R(l, k, 1); int c = Choose(r, d, busy, (float)(pick - Math.Floor(pick))), mine = d.名 == "坡" ? Tuned(r, l, k, hour, seconds, live, show) : -1; float lit = at + (R(l, k, 5) - .5f) * .5f; bool on = lit < 5.75f || lit >= 16.75f; if (mine >= 0) { c = r.改[mine]; if (!on && r.车[c].合 >= 0) c = r.车[c].合; }   // 每格往前跳 0.618，紧挨着的几台就不会是同一款
                var car = r.车[c]; float all = car.长 * d.比; if (car.挂 >= 0) all = (car.长 / 2 - car.钩 + r.车[car.挂].前轴 + r.车[car.挂].长 / 2) * d.比;
                float room = Math.Max(0, d.隔 - all - 1.1f * (.6f + d.比)), sway = (float)Math.Sin(t * (.09 + .05 * R(l, k, 2)) + R(l, k, 3) * 6.28) * .18f, head = (float)((go - k) * d.隔) - room * Math.Min(1, Math.Max(0, .5f + (R(l, k, 4) - .5f) * .64f + sway));   // 格子里前后错开，还会慢慢地近一点、远一点
                float s = head - car.长 / 2 * d.比; if (!Put(r, l, c, s, ref o[n])) continue; o[n].lamps = on; o[n].paint = mine >= 0 ? (int)((DaikokuShow.Coat((long)k, 3) + .5f) / 3 * 65536) : (int)(R(l, k, 6) * 65536);   // 改装车的三张颜色表都是一样的三行，一行占一份
                int me = n++;
                if (car.挂 >= 0 && n < o.Length) { var q = r.车[car.挂]; if (Put(r, l, car.挂, s + (car.钩 - q.前轴) * d.比, ref o[n])) { o[n].lamps = on; o[n].paint = o[me].paint * 40503 & 65535; n++; } }
            }
        }
        return n;
    }
    static readonly DaikokuOptions quiet = new(); static readonly DaikokuCar[] junction = new DaikokuCar[DaikokuShow.Names.Length]; static readonly double[] known = new double[32]; static readonly int[] answer = new int[32]; static (float hour, double day, bool live, bool held, bool always, double slot) asked;
    /// <summary>坡道上第 k 格是不是改装车：是第几台（DaikokuShow.Names 的次序），−1 是普通车。来不来按它上路那一刻的作息定；它在画面里的十几秒里路口会露面的那几款不挑，前面四格用过的也尽量不挑，免得两台一样的同框。
    /// 这些全由格子的号码和钟点推出来，所以走到半路不会变样。一格要问二十次 DaikokuShow.At，问过的记下来：记的只是算过的结果，不影响结果。</summary>
    static int Tuned(DaikokuRoads r, int l, double k, float hour, double seconds, bool live, in DaikokuState show)
    {
        if (r.改 == null || r.改.Length < 4) return -1; var d = r.道[l]; bool steady = show.held || show.always; double day = live ? 0 : Math.Floor(seconds / 86400), from = k * d.隔 / d.速 + day * 86400;
        var ask = (live && !show.held ? 0 : hour, day, live, show.held, show.always, steady && live ? show.slot : 0); if (!ask.Equals(asked)) { asked = ask; Array.Fill(known, double.NaN); } int at = (int)((long)k & 31); if (known[at] == k) return answer[at];
        int mine = -1; if (Comes(l, d, k, Busy(show.held || !live ? hour : (float)(from % 86400 / 3600))) && R(l, k, 7) < DaikokuShow.Ramp(from, steady))
        {
            int near = 0, seen = 0; for (int i = 1; i <= 4 && ((long)k - i & 15) < 15; i++) { int p = Tuned(r, l, k - i, hour, seconds, live, show); if (p >= 0) near |= 1 << p; }      // 十六格一组，往前最多找到组头，所以一定找得完
            quiet.pace = show.always ? 1 : 0; if (steady && live) quiet.every = (float)(show.slot / 60); double span = live ? (d.长 + d.隔 + 6) / d.速 : 0;
            for (double u = 0; u <= span; u++) { var s = DaikokuShow.At(hour, live ? from + u : seconds, live, 0, quiet, junction, show.held); for (int i = 0; i < 4; i++) if (s.cars[i].visible) seen |= 1 << i; }
            int may = 15 & ~(seen | near); if (may == 0) may = 15 & ~seen; int free = (may & 1) + (may >> 1 & 1) + (may >> 2 & 1) + (may >> 3); if (free > 0) for (int i = 0, nth = (int)(R(l, k, 8) * free); i < 4; i++) if ((may >> i & 1) > 0 && nth-- == 0) mine = i;
        }
        known[at] = k; return answer[at] = mine;
    }
    static bool Comes(int l, DaikokuRoads.Lane d, double k, float busy) => R(l, k, 0) < d.闲 + (d.忙 - d.闲) * busy;
    /// <summary>从右边穿过出口的那一台：过玻璃时慢，看得清车里，整台进来了再加速出去。走最后一条道。</summary>
    static void Guest(DaikokuRoads r, float hour, float t, int seed, ref int n, DaikokuRide[] o)
    {
        int l = r.道.Length - 1; var d = r.道[l]; int c = Choose(r, d, Busy(hour), (seed & 255) / 256f); if (!Put(r, l, c, 6.8f - r.车[c].长 / 2 + 2.9f * t + 1.3f * Math.Max(0, t - 1.9f) * Math.Max(0, t - 1.9f), ref o[n])) return;
        o[n].lamps = hour < 5.75f || hour >= 16.75f; o[n].paint = seed * 40503 & 65535; n++;
    }
    /// <summary>一天里有多忙：0 深夜，1 早晚高峰。</summary>
    static float Busy(float h) { float M(float a, float b) { float x = Math.Min(1, Math.Max(0, (h - a) / (b - a))); return x * x * (3 - 2 * x); } return h < 12 ? M(4.5f, 7.5f) * (1 - .2f * M(9.5f, 11)) : (.8f + .2f * M(15, 17)) * (1 - .45f * M(19, 21)) * (1 - .8f * M(21.5f, 24.5f)); }
    static int Choose(DaikokuRoads r, DaikokuRoads.Lane d, float busy, float x)
    {
        float all = 0; for (int p = 0; p < 2; p++) { float w = 0; for (int i = 0; i < r.选.Length; i++) { var c = r.选[i]; if (c.高 && d.矮 || c.重 && d.重 <= 0) continue; float g = c.深夜 + (c.白天 - c.深夜) * busy; if (c.重) g *= d.重; if (p == 0) all += g; else { w += g; if (w >= x * all) return c.车; } } }
        return r.选[0].车;
    }
    /// <summary>把第 c 台车放到 l 道 s 米处（车长中点）。两头都不在道上就返回 false。</summary>
    static bool Put(DaikokuRoads r, int l, int c, float s, ref DaikokuRide o)
    {
        var d = r.道[l]; var car = r.车[c]; float f = s + car.前轴 * d.比, b = s + car.后轴 * d.比; if (s + car.长 / 2 * d.比 < 0 || s - car.长 / 2 * d.比 > d.长) return false;
        At(d, f, out float x0, out float y0, out float z0); At(d, b, out float x1, out float y1, out float z1); float dx = x0 - x1, dy = y0 - y1, dz = z0 - z1, k = 1 / (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        o = new DaikokuRide { car = c, lane = l, s = s, scale = d.比, fx = dx * k, fy = dy * k, fz = dz * k, roll = car.轮R > 0 ? (float)(s / (car.轮R * d.比) % (2 * Math.PI)) : 0 }; float back = car.后轴 * d.比; o.ox = x1 - o.fx * back; o.oy = y1 - o.fy * back; o.oz = z1 - o.fz * back; return true;
    }
    /// <summary>出租车是不是空车（空车夜里亮顶灯）。只看这一趟的 paint，走到半路不会变。</summary>
    public static bool Vacant(int paint) => (paint * 40503 >> 4 & 15) < 10;
    static void At(DaikokuRoads.Lane d, float s, out float x, out float y, out float z)      // 两头直着延长出去
    {
        int n = d.点.Length / 3; float f = s / d.步; int i = Math.Min(n - 2, Math.Max(0, (int)Math.Floor(f))); f -= i; var p = d.点; i *= 3; x = p[i] + (p[i + 3] - p[i]) * f; y = p[i + 1] + (p[i + 4] - p[i + 1]) * f; z = p[i + 2] + (p[i + 5] - p[i + 2]) * f;
    }
    static float R(int lane, double k, int what) { ulong x = (ulong)(long)k * 0x9E3779B97F4A7C15UL ^ (ulong)(lane * 31 + what + 1) * 0xC2B2AE3D27D4EB4FUL; x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 32; return (x & 0xFFFFFF) / 16777216f; }
    /// <summary>从「一组四个数」的颜色表里按份额挑一个，返回从第几个数起；没有表是 −1。</summary>
    public static int Paint(float[] table, float x) { if (table == null || table.Length < 4) return -1; float all = 0; for (int i = 3; i < table.Length; i += 4) all += table[i]; x *= all; for (int i = 3; i < table.Length; i += 4) if ((x -= table[i]) < 0) return i - 3; return table.Length - 4; }
}
