using System;

/// <summary>剪影人（人群.json，打包人.py 从 09_剪影人/人 收来的）：每个动作是一张张画 + 每张停几拍，一拍 1/12 秒。画的号是「人」图里的第几格，64×64 一格，脚底中心在 (32, 从下数 4)。</summary>
[Serializable] public class DaikokuCast
{
    [Serializable] public class Act { public int[] 画, 拍; [NonSerialized] int all; public int Ticks { get { if (all == 0) foreach (int x in 拍) all += x; return all; } } }
    [Serializable] public class Person { public string 名; public float a, b, h, 来, 散, 去a, 去b, 去长; public bool 去翻, 翻, 聊翻; public int 警, 伙, 角; public Act 闲, 起, 拍, 嗨, 收, 走, 聊; }   // 来：警察用，闭锁以后几秒来（围观的人几点来看 Weekend、Weekday 两张表）；散：闭锁以后几秒开始走（负的 = 提前），警察的按锁 1800 秒写，锁得久就往后推；去：散场往哪边走（单位方向）、走几米、画要不要左右翻；翻：站着的画左右翻过来（同一份画给站在对面的另一个人用）；警：1 = 拿指挥棒的，2 = 查车的，这两位只在闭锁时来。伙：第几伙（0 = 没分伙，老数据）；一伙的同一阵来、往同一边走。角：在伙里 0 = 先举手机的，1 = 晚一两秒，2 = 只看；聊：没车时跟同伙说话的画，聊翻：说话时画要不要左右翻（跟同伙面对面）
    public Person[] 人; public int 列, 行;
}
public struct DaikokuFigure { public int draw, lamp; public bool flip; public float a, b, h, show; }   // draw < 0 = 不在；show 0–1；lamp：手里亮的是什么（0 手机屏，1 红色指挥棒，2 手电）

/// <summary>围着看车的人什么时候做什么。和 DaikokuShow 一样是纯函数。车是主角，人要慢：平时一个姿势停好几秒；发车时慢慢举起来，一直端着，车走了再放下。</summary>
public static class DaikokuCrowd
{
    const double Tick = 1 / 12d, Window = 30, Stride = 3 * Tick, Speed = .83;   // 等车时每 30 秒看看有没有人想拍一张；走路 3 拍一步、每秒几米
    // 围观的人几点来、几点回家，次序同 人群.json（第 8、9 行是两位警察，不看这里）。99：那一段不来，等重新开放以后才来。钟点过了零点接着往上数。周五六日闭锁时散掉，重新开放以后几分钟再回来
    static readonly (double come, double back, double home)[] Weekend = { (16.2, 2, 26.3), (17, 4, 25.9), (17.5, 1, 27), (15.5, 3, 27.5), (10, 6, 26.6), (16.5, 8, 26.1), (18.2, 5, 25.6), (99, 0, 0), (99, 0, 0), (17.2, 5, 25.3), (99, 2, 25.8), (18, 7, 25), (99, 9, 25.5) }, Weekday = { (17.5, 0, 24.5), (99, 0, 0), (19, 0, 25.5), (16.5, 0, 25.2), (11, 0, 24.8), (18.5, 0, 26), (99, 0, 0), (99, 0, 0), (99, 0, 0), (20.5, 0, 24.2), (99, 0, 0), (21, 0, 24.6), (99, 0, 0) };
    // 分了伙的：一伙一行，按伙的编号（从 1 起）：护栏边三个、树下三个、路边两个、岛上两个、三脚架、远处护栏边一个。傍晚头一批来的是岛上那两个。平日 2 + 2 + 1
    static readonly (double come, double back, double home)[] WeekendMates = { (17.4, 3, 26.6), (18.8, 6, 25.9), (19.2, 8, 25.4), (16.3, 1, 27.2), (10.5, 2, 27.5), (19.5, 11, 25.1) }, WeekdayMates = { (99, 0, 0), (99, 0, 0), (19, 0, 24.5), (17.2, 0, 25.1), (99, 0, 0), (11, 0, 24.8) };
    /// <summary>第 i 个人现在（或者刚过去、马上要来）的那一趟，从今天 5 点起第几秒来、第几秒走。每天前后错开几分钟。</summary>
    static (double, double) Stay(int i, DaikokuCast.Person who, in DaikokuState s, double now)
    {
        if (s.always) return (double.NegativeInfinity, double.PositiveInfinity);
        int g = who.伙; float leave = who.散; var p = g > 0 ? (s.weekend ? WeekendMates : WeekdayMates)[(g - 1) % WeekendMates.Length] : (s.weekend ? Weekend : Weekday)[i % Weekend.Length]; double H(double h) => Math.Floor((h - 5) * 3600); double late = Hash(g > 0 ? 100 + g : i, (long)(s.five / 86400), 31) % 600 - 300d + who.角 * .8, shut = now - s.shut;   // shut：几点闭锁
        return double.IsInfinity(s.shut) || !s.weekend ? (H(p.come) + late, H(p.home) + late) : now < shut + s.shutLen - 600 ? (H(p.come) + late, shut + leave) : (shut + s.shutLen + p.back * 60 + late / 10, H(p.home) + late);
    }
    public static int Fill(in DaikokuState s, float hour, double seconds, bool live, DaikokuCast cast, DaikokuFigure[] o)
    {
        bool move = live && !s.held; double now = move ? seconds - s.five : (hour % 24 + 19) % 24 * 3600.0, shut = s.shut; int key = 17; void Add(int v) => key = unchecked((key ^ v) * 16777619);   // now：从早上 5 点起第几秒；shut：闭锁以后多少秒，之前是负的
        for (int i = 0; i < o.Length; i++)
        {
            ref var f = ref o[i]; f = new DaikokuFigure { draw = -1 }; if (i >= cast.人.Length) continue; var p = cast.人[i]; f.lamp = p.警; f.a = p.a; f.b = p.b; f.h = p.h; f.show = 1; f.flip = p.翻;
            bool cop = p.警 > 0; double way = p.去长 / Speed; var (a0, a1) = cop ? (now - shut + p.来, now - shut + s.shutLen - 1800 + p.散) : Stay(i, p, s, now); if (!cop) a0 = Math.Ceiling(a0 + way) + (.8 + i % 4 * .25) % 1 - way;   // 走到的那一下正好落在他自己的节拍上，不会站住又马上换姿势
            double away = now - a1, came = now - a0; if (cop && (double.IsInfinity(shut) || shut < 0) || away >= (move ? way : 0) || came < 0 && !(cop && !move)) { Add(-1); continue; }
            bool leaving = away >= 0; double walk = !move ? -1 : leaving ? away : came < way ? way - came : -1;   // 散场走了多少秒；来的时候是倒着的
            DaikokuCast.Act act; double at;
            if (walk >= 0) { act = p.走; at = leaving ? walk : came; double m = Math.Floor(walk / Stride) * Stride * Speed, turn = p.警 == 2 ? Math.Max(0, m - 3.5) : 0; f.a += (float)(p.去a * (m - turn) + turn); f.b += (float)(p.去b * (m - turn) + .3 * turn); f.show = (float)Math.Min(1, Math.Max(0, (p.去长 - m) / 1.2)); f.flip = p.去翻 == leaving; }
            else if (move && cop) (act, at) = Cop(p, shut, p.来 + way, s);
            else if (live && (s.closed || s.held || came - way >= s.since)) (act, at) = Now(p, i, s, seconds, -away);
            else (act, at) = p.伙 > 0 ? (p.聊, live ? Math.Floor(seconds - .8 - i % 4 * .25) + i * 7 : i * 7) : (p.闲, live && !cop ? Math.Floor(seconds - .8 - i % 4 * .25) + i * 7 : 0);   // 这一格里刚走到的人先站着，不从半截接着演
            if (walk < 0 && p.伙 > 0 && act == p.聊) f.flip = p.聊翻;   // 说话时朝着同伙，看车时朝着车
            f.draw = act.画[Frame(act, at)]; Add(f.draw * 2 + (f.flip ? 1 : 0)); if (walk >= 0) Add((int)(walk / Stride));
        }
        return key;
    }
    static int Frame(DaikokuCast.Act a, double t) { double k = Math.Floor(t / Tick + 1e-6) % a.Ticks; int i = 0; while (k >= a.拍[i]) k -= a.拍[i++]; return i; }
    /// <summary>left：还有多少秒就要散场走了。</summary>
    static (DaikokuCast.Act, double) Now(DaikokuCast.Person p, int i, in DaikokuState s, double seconds, double left)
    {
        double slip = Math.Ceiling(seconds - s.since - 1e-4) - (seconds - s.since), x = s.since < 0 ? -1 : s.since - slip, beat = .8 + i % 4 * .25, first = Hash(p.伙 > 0 ? 100 + p.伙 : i, s.turnNo, 1) % 2, after = p.角 != 1 ? 0 : first > 0 ? 1 : 1 + Hash(i, s.turnNo, 6) % 2, soon = p.角 == 1 ? 1 : 0, lag = beat - .8 + first + after, up = p.起.Ticks * Tick, down = Math.Ceiling(p.收.Ticks * Tick); var idle = (p.伙 > 0 ? p.聊 : p.闲, Math.Floor(seconds - beat) + i * 7); long turn = s.turnNo;   // x：这一格的开头对到整秒（间隔除不尽的时候开头带小数）。beat：每个人自己的一秒节拍。闲着换姿势、开始举、放下都落在上面，免得一个姿势只闪一下。after、soon：伙里第二个举的晚一两秒，早一秒放下
        bool Pass(int k, int n) => p.伙 == 0 ? Hash(i, turn, k) % n != 0 : p.角 == 2 || Hash(100 + p.伙, turn, k) % n != 0 || p.角 == 1 && Hash(i, turn, k + 50) % 2 != 0;   // 这一回不拍。一伙的看先举的那个：他拍，另一个有一半机会跟着
        (DaikokuCast.Act, double) Lower(double t) => (p.收, Math.Min(t, (p.收.Ticks - .5) * Tick));
        (DaikokuCast.Act, double) Shoot(double t, double long_) { double all = long_ - soon; return t < 0 || t >= all || t + left < all ? idle : t < up ? (p.起, t) : t < all - down ? (p.拍, Math.Min(t, all - down - 1.5) - up) : Lower(t - all + down); }   // 举到一半就得走的，不举
        if (x < 0 || s.closed) return idle;   // 闭锁以后没有戏，站着看警察查车
        if (!s.burn && x < 10.4) return Pass(5, 4) ? idle : Shoot(x - .8 - lag, 7);   // 安静开走的，也有人拍一张
        if (s.burn && x < DaikokuShow.Drive)   // 烧胎、点油门、射出去：编排.py 的时间表。车冲出去的时候大约三分之一的人动一下
        {
            x -= lag; double end = 16.8 - soon; if (x < .8 || x >= end + down) return idle; if (p.伙 > 0 && p.角 == 2) return (p.闲, idle.Item2); if (x < .8 + up) return (p.起, x - .8); if (x >= end) return Lower(x - end);
            bool cheer = Hash(i, s.turnNo, 4) % 3 == 0; return cheer && x >= 13.9 ? (p.嗨, Math.Min(x - 13.9, 1.9 - soon)) : (p.拍, Math.Min(x, (cheer ? 13.9 : end) - 1.5) - .8 - up);   // 端着的最后一秒半不再换姿势
        }
        if (s.passAt >= 0 && x < s.passAt + 10.4) return Pass(100 + (int)s.passAt, 3) ? idle : Shoot(x - s.passAt - .4 - lag, slip > .01 ? 7 : 8);   // 听见声音先举起来。间隔除不尽的时候这里晚了 slip 秒，少端一秒，赶在 passAt 收走之前放下
        double next = s.come + 1.3, wait = s.come + 12.5; if (x < next) return idle; if (x < wait) return Pass(3, 3) ? idle : Shoot(x - next - lag, 9);   // 下一台开进来
        double k = Math.Floor((x - wait) / Window); if (wait + (k + 1) * Window > s.slot || Pass(10 + (int)k, 6)) return idle; return Shoot(x - wait - .8 - k * Window - lag, 16);
    }
    /// <summary>两位警察。拿指挥棒的：下一台开过来时示意停下，查完了挥棒放行；查车的：蹲下看、站起来照一圈，再指出口。x：闭锁以后几秒；rest：从什么时候起没事做。</summary>
    static (DaikokuCast.Act, double) Cop(DaikokuCast.Person p, double x, double rest, in DaikokuState s)
    {
        double up = p.起.Ticks * Tick, down = p.收.Ticks * Tick, sign = p.嗨.Ticks * Tick; (DaikokuCast.Act, double) Once(DaikokuCast.Act a, double t) => (a, Math.Min(t, (a.Ticks - .5) * Tick)); (DaikokuCast.Act, double) Rest(double until) => (p.闲, Math.Max(0, Math.Min(x - rest, until - rest - 1.5)));   // 做事之前的一秒半不再换姿势
        for (int k = 0; ; k++)   // 每台车两件事
        {
            double go = DaikokuShow.Out(s.five, k / 2); if (go > s.shutLen - DaikokuShow.Quit) break; bool sweep = p.警 == 1 == (k % 2 == 1); if (k == 0 && !sweep) continue;   // 第一台本来就停在那里，不用示意
            double from = p.警 == 1 ? sweep ? go - 4 : go - DaikokuShow.Gap + DaikokuShow.Hurry - 1 : sweep ? go - 21 : go - 5, stop = p.警 == 1 ? go + 3 : go - 5 - down, to = sweep ? stop + down : from + sign;   // sweep：先「起」、一直做「拍」、再「收」（挥棒、查车）；不然只做一遍「嗨」（示意停下、指出口）
            if (x < from) return Rest(from); if (x < to) return !sweep ? Once(p.嗨, x - from) : x < from + up ? (p.起, x - from) : x < stop ? (p.拍, Math.Min(x, stop - 1) - from - up) : Once(p.收, x - stop); rest = to;
        }
        return Rest(s.shutLen - 1800 + p.散);
    }
    static uint Hash(int i, long n, int k) { uint x = unchecked((uint)n * 2654435761u + (uint)i * 40503u * 65537u + (uint)k * 2246822519u); x ^= x >> 15; x = unchecked(x * 2246822519u); x ^= x >> 13; return x; }
}
