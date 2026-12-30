using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

/// <summary>从哪里知道前台是不是 DeepSeek、键鼠多久没动。真的读系统（FishSystemProbe）和测试用的假数据（FishFakeProbe）都实现它。</summary>
/// <summary>前台是 DeepSeek 时看到的是哪一页：新对话；同一个窗口里刚从新对话变成有名字的；别的。只有这三个值，标题比完就抹掉。</summary>
public enum FishPage { Other, New, Named }
public interface IFishProbe
{
    /// <summary>上一次 Match 看到的是哪一页。</summary>
    FishPage Page { get; }
    /// <summary>前台是不是 DeepSeek；只回答是或否，标题不出这个函数。</summary>
    bool Match();
    /// <summary>键鼠多久没动（秒）。</summary>
    double IdleSeconds();
    /// <summary>上次问过以后鼠标指针挪过没有。坐标不出这个函数。</summary>
    bool MouseMoved();
    /// <summary>开机以来醒着的秒数（不含睡眠、休眠）；NaN = 不知道。</summary>
    double AwakeSeconds();
    /// <summary>开机以来的秒数（含睡眠、休眠）；对时、改时区都不影响它。</summary>
    double BootSeconds();
}

/// <summary>你在不在用 DeepSeek、用到哪一步。
/// 隐私：先看前台进程名，是浏览器、或进程名本身带 deepseek 才往下看；只有浏览器才读标题，别的程序一律不读标题、当「没在用」。标题只在内存里和关键词比一次就抹掉，不写盘、不进日志、不进 json、不对外提供。
/// 不装键盘钩子，不查任何一个键的状态，不读键入内容。鼠标坐标只和上一次比一下挪没挪。对外只有 Use 这个状态和几个时长。
/// 频率：最多 1 秒查一次，按单调时钟算，改系统时间不会多查。
/// 推断（宁可保守）：
///   在用（Reading 起步）：前台对得上；
///   在打字（Typing）：最近 9 次里有 7 次查到 1 秒内有输入，而且鼠标指针没挪。滚轮分不出来，所以刚切到前台、切走再回来都按「在看」起步，宁可晚几秒认出打字；连着打字、停一下又接着打（还没进入「在等」）时，5 次里有 3 次就算；
///   刚提交、在等回答（Waiting）：连着打了至少 3 秒，然后停了 2 秒以上。读不到「发送」，所以停下来想词也会被当成在等；
///   在看回答（Reading）：等了 8–22 秒（随机，读不到回答出没出来），或者等了 5 秒以上之后又动了一下；
///   离开前台：马上 None，防抖在 FishBrain 里做。</summary>
public sealed class ForegroundWatch
{
    public FishUse Use { get; private set; } public double Idle { get; private set; } public bool Enabled = true; public const double Every = 1;
    readonly IFishProbe probe; readonly FishRules r; readonly bool[] hits; int at, streak; bool answered = true; double next = double.NegativeInfinity, waitFrom, answerAt; uint rng = 88172645;
    public ForegroundWatch(IFishProbe p, FishRules rules) { probe = p; r = rules; hits = new bool[Math.Max(1, Math.Max(rules.typeWindow, rules.retypeWindow))]; }
    float Rnd() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
    int Last(int n) { int c = 0; n = Math.Min(n, hits.Length); for (int i = 1; i <= n; i++) if (hits[(at - i + hits.Length) % hits.Length]) c++; return c; }
    void Forget() { Array.Clear(hits, 0, hits.Length); streak = 0; }
    // 短问题：打 3–5 秒就发，上面那套认不出来。新对话的标题在第一次回答时才从固定那句变成对话名，所以：同一个窗口、在新对话页上打过字、标题变了、而且不是手弄变的 = 刚问了一个新问题。
    // 切标签页、点开旧对话也会让标题变，但那一下手一定刚动过：挪过鼠标以后又打了几秒字的，这一次查询期间手没动就算；最后是鼠标的（点开旧对话可能要加载一会儿），停够 askMouseSec 才算（标题可能是上次查完就变的，所以先减掉 gap）。已经演过「在等」的不再补
    int asks, keys; bool waited; double polled;   // asks：在这一页上打字的秒数；keys：最后一次挪鼠标以后的
    bool Asked(bool active, bool moved, bool hit, double gap)
    {
        if (probe.Page == FishPage.New) { if (asks == 0) { waited = false; keys = 0; } if (active && moved) keys = 0; if (hit) { asks++; keys++; } waited |= Use == FishUse.Waiting; return false; }
        bool yes = probe.Page == FishPage.Named && asks >= r.askHits && !waited && Use != FishUse.Waiting && Idle - gap > (keys >= r.askHits ? .2 : r.askMouseSec) && Idle < r.askLateSec; asks = 0; return yes;
    }
    /// <summary>每帧都可以调；到 1 秒才真的查一次。clock：单调递增的秒（不是墙上时钟）。</summary>
    public void Tick(double clock)
    {
        if (clock < next) return; double gap = clock - polled; polled = clock; next = clock + Every; Idle = probe.IdleSeconds(); if (!Enabled) { asks = 0; Use = FishUse.None; answered = true; Forget(); return; }
        bool moved = probe.MouseMoved(); if (!probe.Match()) { asks = 0; Use = FishUse.None; answered = true; Forget(); return; }   // answered：前面已经有回答可看，用严的那道门槛
        bool active = Idle < Every, hit = active && !moved; hits[at] = hit; at = (at + 1) % hits.Length; bool typing = answered ? Last(r.retypeWindow) >= r.retypeHits : Last(r.typeWindow) >= r.typeHits;
        if (hit) streak++; else if (!typing && streak < r.submitStreakSec && Use != FishUse.Waiting) streak = 0;
        if (Asked(active, moved, hit, gap)) { Use = FishUse.Waiting; waitFrom = clock; answerAt = clock + r.askMinSec + (r.askMaxSec - r.askMinSec) * Rnd(); Forget(); return; }
        switch (Use)
        {
            case FishUse.Waiting:
                if (typing) Use = FishUse.Typing; else if (clock >= answerAt || active && clock - waitFrom > 5) { Use = FishUse.Reading; answered = true; Forget(); }
                break;
            case FishUse.Typing:
                answered = false; if (Idle < r.submitIdleSec) break; if (streak >= r.submitStreakSec) { Use = FishUse.Waiting; waitFrom = clock; answerAt = clock + r.answerMinSec + (r.answerMaxSec - r.answerMinSec) * Rnd(); } else Use = FishUse.Reading; Forget();
                break;
            default: Use = typing ? FishUse.Typing : FishUse.Reading; break;
        }
    }
}

/// <summary>测试用的假数据源：由脚本摆布，不碰系统。</summary>
public sealed class FishFakeProbe : IFishProbe
{
    public FishPage page; public FishPage Page => page; public bool front, mouse; public double idle = 1e6, awake, boot; public int asked; public bool Match() { asked++; return front; } public double IdleSeconds() => idle; public bool MouseMoved() => mouse; public double AwakeSeconds() => awake; public double BootSeconds() => boot;
}

/// <summary>前台窗口对不对得上 DeepSeek 的判断，不含系统调用：怎么拿进程名、怎么拿标题由子类给（测试里给假的，数标题读了几次）。</summary>
public abstract class FishWindowMatch
{
    enum Kind { Other, Browser, DeepSeek }
    protected readonly char[] buf = new char[1024]; readonly string[] titles, processes; readonly List<string> fresh = new(); protected IntPtr window; IntPtr newAt; public FishPage Page { get; private set; } readonly HashSet<string> browsers = new(StringComparer.OrdinalIgnoreCase); uint lastPid; double sortedAt; Kind kind; const double Trust = 60;
    /// <summary>单调时钟（秒）。进程号 → 哪一类只信 60 秒：浏览器关掉以后，别的程序可能拿到同一个号。测试换成假的。</summary>
    public Func<double> Clock = () => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
    protected FishWindowMatch(FishRules r, string[] more, string[] moreFresh = null) { foreach (var l in new[] { r.fresh, moreFresh }) if (l != null) foreach (var s in l) if (!string.IsNullOrWhiteSpace(s)) fresh.Add(s.Trim()); titles = r.titles; processes = r.processes; foreach (var l in new[] { r.browsers, more }) if (l != null) foreach (var b in l) if (!string.IsNullOrWhiteSpace(b)) browsers.Add(Bare(b.Trim())); }
    static string Bare(string s) => s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s[..^4] : s;
    /// <summary>前台窗口属于哪个进程；0 = 没有前台窗口。顺便把窗口句柄记进 window：只拿来比「还是不是同一个窗口」。</summary>
    protected abstract uint Front();
    /// <summary>把进程的 exe 完整路径写进 buf，返回长度；拿不到返回 0。</summary>
    protected abstract int ProcessPath(uint pid);
    /// <summary>把前台窗口标题写进 buf，返回长度。只有前台是浏览器时才会被调。</summary>
    protected abstract int Title();
    public bool Match()
    {
        var was = newAt; newAt = IntPtr.Zero; Page = FishPage.Other;
        try
        {
            uint pid = Front(); if (pid == 0) return false; double now = Clock(); if (pid != lastPid || now - sortedAt >= Trust) { kind = Kind.Other; lastPid = pid; sortedAt = now; kind = Sort(ProcessPath(pid)); }
            if (kind != Kind.Browser) return kind == Kind.DeepSeek; int n = Title(); if (!Any(0, n, titles)) return false;
            if (Starts(n)) { Page = FishPage.New; newAt = window; } else if (was != IntPtr.Zero && was == window) Page = FishPage.Named; return true;
        }
        finally { Array.Clear(buf, 0, buf.Length); }   // 不管中途出什么事，比完就抹掉
    }
    Kind Sort(int n)
    {
        int cut = n; while (cut > 0 && buf[cut - 1] != '\\' && buf[cut - 1] != '/') cut--; int end = n - cut > 4 && buf[n - 4] == '.' ? n - 4 : n; if (end <= cut) return Kind.Other;
        if (Any(cut, end, processes)) return Kind.DeepSeek; return browsers.Contains(new string(buf, cut, end - cut)) ? Kind.Browser : Kind.Other;   // 只有换了前台进程、或者过了 60 秒才走到这里；这个短字符串只是 exe 的名字
    }
    /// <summary>标题是不是以「新对话」那句开头。</summary>
    bool Starts(int n) { foreach (var k in fresh) { int j = 0; while (j < k.Length && j < n && char.ToLowerInvariant(buf[j]) == char.ToLowerInvariant(k[j])) j++; if (j == k.Length) return true; } return false; }
    /// <summary>缓冲区 [a, b) 里有没有任何一个关键词（不分大小写）。逐字比，不生成字符串。</summary>
    bool Any(int a, int b, string[] keys)
    {
        foreach (var k in keys)
            for (int i = a; k.Length > 0 && i + k.Length <= b; i++) { int j = 0; while (j < k.Length && char.ToLowerInvariant(buf[i + j]) == char.ToLowerInvariant(k[j])) j++; if (j == k.Length) return true; }
        return false;
    }
}

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
/// <summary>真的读系统。进程 id → 是哪一类有缓存，换了前台进程、或者过了 60 秒才查一次进程名；缓冲区复用，不分配。</summary>
public sealed class FishSystemProbe : FishWindowMatch, IFishProbe
{
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint size, time; } [StructLayout(LayoutKind.Sequential)] struct Point { public int x, y; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i); [DllImport("kernel32.dll")] static extern uint GetTickCount(); [DllImport("kernel32.dll")] static extern ulong GetTickCount64(); [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, [Out] char[] s, int n);   // char[] 直接钉住，不生成字符串
    [DllImport("kernel32.dll")] static extern bool QueryUnbiasedInterruptTime(out ulong t);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, [Out] char[] s, ref uint n);
    Point mouse;
    public FishSystemProbe(FishRules r, string[] more = null, string[] moreFresh = null) : base(r, more, moreFresh) { }
    public double IdleSeconds() { var i = new LastInput { size = 8 }; return GetLastInputInfo(ref i) ? unchecked(GetTickCount() - i.time) / 1000.0 : 1e6; }
    public bool MouseMoved() { if (!GetCursorPos(out var p)) return false; bool m = p.x != mouse.x || p.y != mouse.y; mouse = p; return m; }
    public double AwakeSeconds() => QueryUnbiasedInterruptTime(out var t) ? t / 1e7 : double.NaN;
    public double BootSeconds() => GetTickCount64() / 1000.0;
    protected override uint Front() { window = GetForegroundWindow(); if (window == IntPtr.Zero) return 0; GetWindowThreadProcessId(window, out uint pid); return pid; }
    protected override int ProcessPath(uint pid) { var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return 0; uint n = (uint)buf.Length; bool ok = QueryFullProcessImageNameW(h, 0, buf, ref n); CloseHandle(h); return ok ? (int)n : 0; }   // PROCESS_QUERY_LIMITED_INFORMATION
    protected override int Title() => GetWindowTextW(window, buf, buf.Length);
}
#endif
