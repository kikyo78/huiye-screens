using System;

/// <summary>页面的设置，也是 DaikokuShow 的输入。cpu、gpu 由页面每帧从 Readings 填，NaN = 没有读数。</summary>
[Serializable] public class DaikokuNeon { public bool on; public int colour; public float power = 1; }   // colour：DaikokuPage.Tints 里第几个
[Serializable] public class DaikokuOptions
{
    public bool drift = true;    // 防烧屏平移
    public int pace;             // 0 照大黑的作息（DaikokuShow.Weekend、Weekday），1 随时都有车
    public float every = 4;      // 「随时都有车」和固定钟点的时候隔几分钟发一台
    public int view;             // 视角：0 正中、1 高 4°、2 低 4°（DaikokuBox.Steps）
    public DaikokuNeon[] neon = { new(), new(), new(), new() };   // 四台改装车的车底氛围灯，次序同 DaikokuShow.Names，默认都关
    [NonSerialized] public float cpu = float.NaN, gpu = float.NaN;
    [NonSerialized] public (int what, int minute, double cpu, double gpu) said = (-1, 0, 0, 0); [NonSerialized] public string said1, said2;   // DaikokuShow 拼过的情报板两行字：没变就不重拼，免得每帧分配
}

public struct DaikokuCar
{
    public string name; public bool visible, lamps;   // lamps：大灯开着（FD3S、NSX 的跳灯翻起）
    public string play;                               // 正在放哪一段编排：和 name 一样 = 烧胎发车；「入_」开进来、「直_」闭锁时直着开进来、「离_」不烧胎，安静地开走、「过_」从右边那条道直着穿过去、「出_」警车开走；停着时是 null
    public float frame;                               // 编排里的帧，带小数；负的 = 停着，位置看 a、b、yaw
    public long run;                                  // 这一台的编号：从开进来、停着到开走都不变，闭锁那一刻也不变。挑涂装用（DaikokuShow.Coat）；DaikokuState.turnNo 不行，车一起步它就加一
    public float a, b, yaw;                           // 只在停着时有意义；yaw 同编排的「偏」：度，车头往右为正
}

public struct DaikokuState
{
    public string lightA, lightB; public float mix;   // 夜、黄昏、白天；mix = B 占多少，分 256 级，免得换光的那一个多小时每帧都重画
    public DaikokuCar[] cars;                         // 五台固定的位置，次序同 DaikokuShow.Names
    public bool siren; public float turn;             // 警灯开着（警车开走的头 1.2 秒里暗下去，DaikokuView.Dawn）；转到一圈的哪里 0–1
    public float lift;                                // 警车的灯条升起来多少 0–1（停稳了升，开走之前收）
    public string line1, line2; public float glow;    // 情报板两行字；亮度 0–1，换字的 2 帧是 0
    public float rain; public bool closed;
    public int puff;                                  // 停着的车每 2 秒换一个号，尾气用它当种子
    public double since, slot, come, passAt; public long turnNo; public bool burn;   // 给剪影人看的：上一台（或者正在走的这台）发车多少秒了、到下一台发车一共多少秒、下一台第几秒开进来、改装车从右边直着穿过去的那一下是第几秒（没有是 −1）、第几台、它是不是烧胎走的
    public double five, shut, shutLen; public bool weekend, always;   // 今天从哪一秒算起（早上 5:00）；闭锁以后多少秒（还没有是负的，今晚不闭锁是负无穷）、一共锁多少秒；周五六日；随时都有车，不看作息
    public float guest; public int guestSeed;          // 穿过去的是一台普通车（DaikokuTraffic 画）：开进来几秒了，没有就是 −1；挑哪种车、什么颜色用的种子
    public bool held;                                // 钟点是设置里固定（或者循环）的：光线、有没有人、闭不闭锁按那个钟点，发车和动作照真实时间演
    public bool still; public int key;                // still：没有每帧都在动的东西；key 和上一帧一样就拷缓存
}

/// <summary>大黑PA 什么时候放什么。纯函数：同样的输入永远得到同样的状态，不记上一帧，也不碰 Unity，可以离线测。
/// hour：要显示的钟点；seconds：真实的本地时间，从公元 1 年算起的秒数（DateTime.Now.Ticks / 1e7）；live：放动画，钟点也从 seconds 取，不看 hour；held：放动画，但钟点固定在 hour（闭锁那两个钟头里停在警察守着的样子，只有灯在转）；cars：给了就把五台车写进这个数组，不新建（页面每帧用）。
/// 三张表：作息（Weekend、Weekday）管什么钟点有多热闹，车单（Deck）管有哪些车，走法（烧胎、安静开走、直穿）按作息和车单抽。一天从早上 5 点算起，周日的夜里到周一 5 点还算周日。</summary>
public static class DaikokuShow
{
    public static readonly string[] Names = { "A80", "FD3S", "NSX", "R34", "警车" };
    /// <summary>车单：一行一台，car 是 Names 里第几个，love 是多爱烧胎（平均 1）。抽车像洗牌，一副牌发完再洗，想让哪台多来就多写一行。</summary>
    public static readonly (int car, float love)[] Deck = { (0, 1.15f), (1, 1.25f), (2, .7f), (3, .9f) };
    /// <summary>作息：从几点起（过了零点接着往上数，29 = 早上 5 点）、一小时发几台、几成烧胎、右边穿过去的几成是普通车、车位空着的时候隔几秒可能穿过去一台、停下等几秒才走、下坡道上几成是改装车。一小时 10 台以上的，整点和半点正好有一台起步，闭锁要靠它。</summary>
    struct Row { public int from, n; public float burn, plain, ramp; public double gap, stay; public Row(int from, int n, float burn, float plain, double gap, double stay, float ramp) { this.from = from; this.n = n; this.burn = burn; this.plain = plain; this.gap = gap; this.stay = stay; this.ramp = ramp; } }
    static readonly Row[] Weekend = { new(5, 2, 0, 1, 45, 45, 0), new(16, 20, .5f, .35f, 12, 600, .35f), new(23, 40, .8f, 0, 12, 600, .6f), new(25, 30, .8f, .1f, 12, 600, .5f), new(26, 12, .6f, .4f, 30, 240, .25f), new(27, 6, .4f, .7f, 60, 120, .1f), new(28, 4, .2f, 1, 90, 90, 0) };
    static readonly Row[] Weekday = { new(5, 1, 0, 1, 45, 45, 0), new(16, 10, .5f, .5f, 30, 180, .15f), new(23, 12, .7f, .3f, 30, 240, .25f), new(26, 2, .2f, 1, 120, 90, 0) };
    public const double Drive = 22, Fps = 30;                                          // 一段发车戏的秒数、帧率，同 编排.py
    public const double First = 34, Gap = 34, Hurry = 8, Reopen = 23 * 3600;           // 闭锁后第一台几秒走、隔几秒走一台、上一台起步后几秒下一台开进来；几点重新开放
    public const double Pass = 22.4;      // 烧胎走的那台起步后几秒，过路的车开进来
    public const int Away = 42;           // 过路的车放完编排再照原来的速度往前开这么多帧：视角调低 4° 能从桥底下看到 70 米开外，开过了那里才收
    const double Day = 86400, Dawn = 5 * 3600, Come = 31.5, Rise = 6.4, Lift = 2.5, Cross = 9.1;   // 上一台起步后最快多少秒下一台开进来；警车的灯条什么时候升，升一趟几秒；穿过去要几秒
    public static readonly int[] In = { 188, 185, 186, 189 }, Straight = { 159, 158, 159, 161 }, Through = { 224, 221, 223, 224 }, Leave = { 211, 211, 211, 211 }; public const int CopIn = 168, CopOut = 191;   // 各段多少帧，编排_进出.py 出的，测试会对
    static readonly string[] InName = Array.ConvertAll(Names, x => "入_" + x), StraightName = Array.ConvertAll(Names, x => "直_" + x), OutName = Array.ConvertAll(Names, x => "出_" + x), ThroughName = Array.ConvertAll(Names, x => "过_" + x), LeaveName = Array.ConvertAll(Names, x => "离_" + x);
    static readonly (double from, double to, string a, string b)[] Turns = { (5, 6.5, "夜", "白天"), (16.5, 17.5, "白天", "黄昏"), (18, 19, "黄昏", "夜") };

    static bool IsWeekend(long day) => ((day % 7) + 7) % 7 is 4 or 5 or 6;   // 公元 1 年 1 月 1 日是周一，第 0 天
    static ref readonly Row At(long hour) { var r = IsWeekend((long)Math.Floor((hour - 5) / 24d)) ? Weekend : Weekday; int h = (int)((hour - 5) % 24) + 5, i = r.Length - 1; while (r[i].from > h) i--; return ref r[i]; }
    /// <summary>闭锁从 20:00、20:30、21:00 里按日期挑一个（当天 0 点起第几秒）。</summary>
    static double Shut(long day) => 20 * 3600 + 1800 * (int)(U(day, 21) * 3);
    /// <summary>闭锁以后第 i 台几秒走。头四台一台接一台清走，后面大约十分钟才有一台。最后一分半不再放车。day：DaikokuState.five 那一天。</summary>
    public static double Out(double five, int i) => i < 4 ? First + i * Gap : 600 * (i - 3) + Math.Floor((U((long)(five / 3600) + i, 22) - .5) * 300);
    public const double Quit = 90;

    /// <summary>一个钟头里第 k 台几秒起步。间隔有长有短，最短 62 秒；every：随时都有车，不错开。</summary>
    static double Go(long hour, int k, int n, bool every)
    {
        double one = 3600d / n; if (every) return k * one; double j = (U(hour * 64 + k, 11) * 2 - 1) * Math.Min(.33, Math.Max(0, (1 - 62 / one) / 2));
        return Math.Round(n < 10 ? (k + .5 + j) * one : k == 0 || k * 2 == n ? k * one : (k + j) * one);
    }
    static int Count(long hour, int every) => every > 0 ? every : At(hour).n;
    /// <summary>第几台：一天里连着数，洗牌用。</summary>
    static long Turn(long hour, int k, int every) { if (every > 0) return hour * every + k; long day = (long)Math.Floor((hour - 5) / 24d), n = day * 2048 + k; for (long h = day * 24 + 5; h < hour; h++) n += At(h).n; return n; }
    /// <summary>刚走的（或者正在走的）那台和下一台：什么时候起步、第几台。</summary>
    static ((double at, long turn) was, (double at, long turn) next) Around(double seconds, int every)
    {
        long h = (long)Math.Floor(seconds / 3600); double x = seconds - h * 3600d; int n = Count(h, every), k = 0; while (k < n && Go(h, k, n, every > 0) <= x) k++; int m = k > 0 ? 0 : Count(h - 1, every);
        return (k > 0 ? (h * 3600d + Go(h, k - 1, n, every > 0), Turn(h, k - 1, every)) : ((h - 1) * 3600d + Go(h - 1, m - 1, m, every > 0), Turn(h - 1, m - 1, every)),
                k < n ? (h * 3600d + Go(h, k, n, every > 0), Turn(h, k, every)) : ((h + 1) * 3600d + Go(h + 1, 0, Count(h + 1, every), every > 0), Turn(h + 1, 0, every)));
    }
    /// <summary>第 turn 台是车单里的哪一行：一副牌洗好了挨个发，两副牌接头的地方不重样。</summary>
    static int Pick(long turn)
    {
        int n = Deck.Length; long hand = (long)Math.Floor(turn / (double)n); int k = (int)(turn - hand * n), i = Card(hand, k); if (k > 1) return i;
        return Card(hand, 0) == Card(hand - 1, n - 1) ? Card(hand, 1 - k) : i;
    }
    /// <summary>闭锁以后第 i 台：头一台是已经停在那里的，后面三台各不相同，再往后照常抽。</summary>
    static int Shoo(long turn, long day, int i)
    {
        int parked = Pick(turn), n = 0; if (i == 0) return parked; if (i > 3) { int c = Pick(turn + i); return i == 4 && c == Shoo(turn, day, 3) ? Shoo(turn, day, 1) : c; }
        for (int k = 0; k < Deck.Length; k++) { int c = Card(day * 7 + 3, k); if (c != parked && ++n == i) return c; } return parked;
    }
    static int Card(long hand, int k) { int n = Deck.Length, at = k; for (int i = 1; i < n; i++) { int j = (int)(U(hand * 64 + i, 31) * (i + 1)); if (at == i) at = j; else if (at == j) at = i; } return at; }   // 逐次对换，倒不倒着做都是一个排列
    static double U(long n, int k) { ulong x = (ulong)n * 0x9E3779B97F4A7C15UL ^ (ulong)(k + 1) * 0xC2B2AE3D27D4EB4FUL; x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 32; x *= 0x94D049BB133111EBUL; x ^= x >> 31; return (x & 0xFFFFFF) / 16777216d; }
    /// <summary>右边下坡道上改装车占几成 0–1，给 DaikokuTraffic：seconds 用那一格上路的时刻，车走到半路就不会变。steady：随时都有车，或者钟点是固定的。</summary>
    public static float Ramp(double seconds, bool steady)
    {
        if (steady) return .3f; long day = (long)Math.Floor((seconds - Dawn) / Day); double late = seconds - day * Day; return IsWeekend(day) && late >= Shut(day) && late < Reopen ? 0 : At((long)Math.Floor(seconds / 3600)).ramp;
    }
    /// <summary>这一台穿哪套涂装，0 到 n − 1：run 是 DaikokuCar.run。水冷屏和副屏用同一个，两边颜色才一样。</summary>
    public static int Coat(long run, int n) => (int)(U(run, 41) * n);
    static bool Lit(double seconds) { double h = seconds % Day / 3600; return h < 5.75 || h >= 17; }

    public static DaikokuState At(float hour, double seconds, bool live, float rain, DaikokuOptions o, DaikokuCar[] cars = null, bool held = false)
    {
        bool move = live && !held, always = o.pace == 1; double t = move ? seconds % Day : (hour % 24 + 24) % 24 * 3600.0; long day = (long)Math.Floor((seconds - Dawn) / Day);   // t：当天第几秒；day：第几天，早上 5 点换
        // 闭锁：周五六日晚上。固定钟点的时候不看星期，21 点到 23 点都算
        double from = move ? Shut(day) : 21 * 3600, late = t < Dawn ? t + Day : t, shut = move && (always || !IsWeekend(day)) || !move && always ? double.NegativeInfinity : late - from, len = Reopen - from;
        var s = new DaikokuState { held = held, always = always, weekend = !move || IsWeekend(day), five = day * Day + Dawn, shut = shut, shutLen = len, closed = shut >= 0 && shut < len, passAt = -1, since = -1, guest = -1, rain = (float)Math.Round(Math.Min(1, Math.Max(0, rain)) * 64) / 64, cars = cars ?? new DaikokuCar[Names.Length] };
        s.lightA = s.lightB = "夜";
        foreach (var x in Turns)
            if (t >= x.to * 3600) s.lightA = s.lightB = x.b;
            else if (t > x.from * 3600) { double k = (t / 3600 - x.from) / (x.to - x.from); s.lightA = x.a; s.lightB = x.b; s.mix = (float)Math.Round(k * k * (3 - 2 * k) * 256) / 256; }

        for (int i = 0; i < Names.Length; i++) s.cars[i] = new DaikokuCar { name = Names[i], frame = -1, a = 1.5f, b = 5.4f };
        bool drives = false, waits = false; bool On(double at) => Lit(held ? t : at);   // 钟点固定的时候车灯也看那个钟点
        void Put(int card, long run, string[] play, double frame, bool lamps, DaikokuCar[] to) { int w = Deck[card].car; ref var c = ref to[w]; c.visible = true; c.lamps = lamps; c.run = run; if (play == null) { waits = true; return; } c.play = play[w]; c.frame = (float)frame; drives = true; }
        if (!live) { if (!s.closed) { ref var c = ref s.cars[(int)(Math.Floor(seconds / Day) % 4)]; c.visible = true; c.lamps = Lit(t); c.run = (long)Math.Floor(seconds / Day); } }      // 不放动画：停着一台，每天换；闭锁后路口空着
        else if (s.closed)
        {
            // 警车停在右边，左转进来会蹭到它，所以直着开进来。固定钟点的时候停在警察守着的样子，不放车
            int i = 0; if (move) while (Out(s.five, i) + Leave[0] / Fps <= shut) i++;
            double go = shut - Out(s.five, i); s.turnNo = i; s.slot = Gap; s.since = go >= 0 ? go : i > 0 ? shut - Out(s.five, i - 1) : -1;
            if (move && Out(s.five, i) <= len - Quit && (i == 0 || go >= Hurry - Gap))
            {
                long first = Around(s.five - Dawn + from, 0).was.turn, run = i == 0 ? first : -(day * 64 + i); int card = Shoo(first, day, i), w = Deck[card].car; double inside = (go + Gap - Hurry) * Fps;   // 第一台是闭锁的时候已经停在那里的
                if (go >= 0) Put(card, run, LeaveName, Math.Min(go * Fps, Leave[w] - 1), true, s.cars); else if (i > 0 && inside < Straight[w] - 1) Put(card, run, StraightName, inside, true, s.cars); else Put(card, run, null, 0, true, s.cars);
            }
        }
        else
        {
            int every = always || held ? (int)Math.Min(60, Math.Max(1, Math.Round(60 / o.every))) : 0; var (was, next) = Around(seconds, every); var r = every > 0 ? new Row(0, every, 9, .5f, 12, 3600, .3f) : At((long)Math.Floor(was.at / 3600));
            double go = seconds - was.at; int mine = Pick(was.turn), then = Pick(next.turn), a = Deck[mine].car, b = Deck[then].car; bool fresh = move && !always && s.weekend && was.at == s.five - Dawn + Reopen;   // 重新开放的头一格：警车刚走，没有车可走，只有下一台开进来
            s.burn = !fresh && U(was.turn, 12) < r.burn * Deck[mine].love; s.since = go; s.slot = next.at - was.at; s.turnNo = was.turn;
            double show = s.burn ? Drive : Leave[a] / Fps, empty = s.burn ? Pass : 10.4; s.come = Math.Max(Come, Math.Floor(s.slot - r.stay - In[b] / Fps) + .5);
            if (go < show && !fresh) Put(mine, was.turn, s.burn ? Names : LeaveName, Math.Min(go * Fps, show * Fps - 1), On(was.at), s.cars);
            else if (go >= s.come) { double f = (go - s.come) * Fps; Put(then, next.turn, f < In[b] - 1 ? InName : null, f, On(next.at), s.cars); }
            if (go >= empty && go < s.come + 1.3)
            {
                // 路口空着：车从右边那条道直着开进来，不停，直接出去。停着车的时候不行，两条道会擦到。下一台进来以前一定走完了，多算 1.3 秒是给剪影人放下手
                double room = s.come - empty; int n = Math.Max(1, (int)(room / Math.Max(12, r.gap))); double one = room / n; int i = Math.Min(n - 1, (int)((go - empty) / one)); long id = was.turn * 128 + i;
                double at = empty + Math.Ceiling(i * one) + Math.Floor(U(id, 13) * Math.Max(0, one - 12.5)), over = go - at; bool plain = U(id, 15) < r.plain;      // 开头总在 .4 秒上，剪影人的节拍跟得上
                if (room > Cross - .01 && U(id, 14) < .7)
                {
                    if (!plain) { if (over >= 0) s.passAt = at; int card = (int)(U(id, 16) * Deck.Length); for (int g = 0; g < Deck.Length && (Deck[card].car == a || Deck[card].car == b); g++) card = (card + 1) % Deck.Length; int k = Deck[card].car; if (over >= 0 && over * Fps < Through[k] + Away - 1) Put(card, id, ThroughName, over * Fps, On(seconds - over), s.cars); }
                    else if (over >= 0 && over < 8.8) { s.guest = (float)over; s.guestSeed = (int)(U(id, 17) * 65536); drives = true; }
                }
            }
        }
        ref var police = ref s.cars[4]; police.a = 3; police.b = 7.5f; police.lamps = true; police.visible = shut >= 0 && shut < len + (move ? CopOut / Fps : 0);   // 闭锁的时候从正前面开进来，贴着右边停下，一直守到重新开放，往里开走
        if (move && police.visible && (shut >= len || shut * Fps < CopIn - 1)) { police.play = (shut >= len ? OutName : InName)[4]; police.frame = (float)Math.Min((shut >= len ? shut - len : shut) * Fps, CopOut - 1); }
        s.siren = shut >= 0 && shut < len + (move ? 1.2 : 0); if (live && s.siren) s.turn = (float)(seconds % 1);                         // 一秒一圈
        s.lift = !police.visible ? 0 : !move ? 1 : (float)(Ease((shut - Rise) / Lift) * (1 - Ease((shut - len + 5) / Lift)));   // 停稳了把灯举高，让远处的车看见；人上了车再收，收好才走
        if (live && waits) s.puff = (int)(seconds / 2 % 1000);
        s.still = !drives && police.frame < 0 && !(live && s.siren);

        // 情报板：时间 20 秒、温度 10 秒；闭锁时前面再加 30 秒「閉鎖」。一分钟正好轮完，分钟跳的时候总在换字
        double p = seconds % 60, q = s.closed && p < 30 ? p : p % 30; int m = (int)(seconds % Day / 60), what = s.closed && p < 30 ? 0 : q < 20 ? 1 : 2; if (what == 2) q -= 20;
        var say = (what, m, Math.Round(o.cpu), Math.Round(o.gpu));
        if (!say.Equals(o.said))
        {
            string now = $"{m / 60:00}:{m % 60:00}", cpu = Deg(o.cpu), gpu = Deg(o.gpu); o.said = say;
            (o.said1, o.said2) = what == 0 ? ("大黒PA 閉鎖", $"{now}  C{cpu} G{gpu}") : what == 1 ? (now, $"CPU {cpu}  GPU {gpu}") : ($"{cpu}℃  {gpu}℃", "CPU      GPU");
        }
        s.line1 = o.said1; s.line2 = o.said2;
        s.glow = q < 2 / Fps ? 0 : t < 5 * 3600 ? .6f : 1;

        int key = 17; void Add(int v) => key = unchecked((key ^ v) * 16777619); void AddF(float v) => Add(BitConverter.SingleToInt32Bits(v)); void AddS(string v) { foreach (char x in v) Add(x); }
        AddS(s.lightA); AddS(s.lightB); AddF(s.mix); AddF(s.rain); AddS(s.line1); AddS(s.line2); AddF(s.glow); AddF(s.turn); AddF(s.lift); AddF(s.guest); Add(s.puff); Add((s.siren ? 1 : 0) + (s.closed ? 2 : 0));
        foreach (var x in s.cars) { Add(x.visible ? x.lamps ? 2 : 1 : 0); if (x.visible) { AddF(x.frame); Add((int)x.run); Add(x.play == null ? 0 : x.play[0]); } }
        s.key = key; return s;
    }
    static double Ease(double x) { x = Math.Min(1, Math.Max(0, x)); return x * x * (3 - 2 * x); }
    static string Deg(float v) => float.IsNaN(v) ? "--" : Math.Round(v).ToString("F0");
}
