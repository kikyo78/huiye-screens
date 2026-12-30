using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>外面的情况，全由 FishLife 读好喂进来；FishBrain 照旧不读系统。NaN = 不知道：不触发。</summary>
public sealed class FishWorld
{
    public float tempC = float.NaN;                            // 气温 °C
    public float rain = float.NaN;                             // 场景里的雨 0–1（毛毛雨 0.2–0.4，小雨 0.45，中雨 0.7；变化有 20 秒过渡）
    public float load = float.NaN;                             // 显卡占用 0–100（整卡，含辉叶自己）
    public float cpuTemp = float.NaN, gpuTemp = float.NaN;     // °C
    public float lamp = float.NaN;                             // 光照表里书桌台灯现在该多亮 0–1（天气算过、她还没动过）；书桌页没在画 = NaN：不压也不拍
}
/// <summary>四个数，都是 0–1。精神和饿从钟点直接算，心情和无聊跟着发生的事慢慢走。</summary>
[Serializable] public struct FishMood { public float energy, mood, bored, hungry; }
/// <summary>哪天你几点来、用到几点（钟点，凌晨 4 点换天，所以是 4–28；first 为 0 = 没看到你来）。只记时间。</summary>
[Serializable] public class FishDay { public int day; public float first, last; }

/// <summary>「她有自己的状态」的参数（brain.json 的 feel 块）。on = false 或没有这一块：行为和接入前一模一样。</summary>
[Serializable]
public class FishFeel
{
    public bool on;
    // 四个数怎么走
    public float boredFullMin = 20, boredLoseMin = 5, boredDrop = .5f, moodHours = 2, mealMood = .3f, pokeMood = .08f, backMood = .15f, backLongMood = .5f, backFullMin = 240, lonelyMin = 60, lonelyMood = .3f, hotMood = .35f, hotSleepy = .32f, lateSleepy = .15f, lateFullHours = 3;
    // 数怎么管动作：同一个动作 repeatMin 分钟内不再来，recentMin 分钟内做过的少挑；心情差或热着时放慢；间隔、看你的勤快程度
    public float repeatMin = 3, recentMin = 20, moodSlow = .12f, gapBored = .3f, gapMood = .3f, gapMin = .75f, gapMax = 1.25f, busyGap = 1.25f, glanceMood = 1, expectGlance = .4f, busyGlanceSec = 9, eventGapSec = 20, settleSec = 1.5f, cueKeepMin = 10;
    // 阈值：到 On 才算，退过 Off 才算过去
    public float hotC = 75, hotOffC = 70, hotEaseSec = 120, hotEveryMin = 10, coldC = 5, coldOffC = 7, rainOn = .15f, rainOff = .05f, busyLoad = 70, busyOffLoad = 50, busySec = 120, busyEveryMin = 20;
    public float backMin = 10, backLongMin = 60, hungryFromMin = 30, hungryToMin = 5, workMin = 90, workGraceMin = 5, lateYawnMaxMin = 12, lateYawnMinMin = 4, lateIdleMin = 5, lateStayMin = 180, comeGapMin = 180, expectMin = 15; public float[] awayLookMin = { }; public int habitDays = 3; public float coolSec = 20, chinMinSec = 15, chinMaxSec = 45;   // 凉下来连着多少秒才算「凉快了」；托腮待多久
    // 第三批。前三个 0 = 不演（老的 brain.json 没写，就和上一版一样）：白天先坐着睡几分钟再躺下（D-18）；夜里睡着时你动键鼠，隔多久才偷看一次（D-20）；隔多久才拍一次脸（D-21），精神低于 patBelow 时你开 DeepSeek 才拍
    public float napSitMin, peekEveryMin, patEveryMin, patBelow = .45f;
    // 等饭（cookWait 空着就照上一版那样等）：隔多久插一条；拉米绳前抬头看米盒的机会（K-05）；午饭、夜宵出门时精神低于 cookNapBelow，靠着睡的机会（K-20）
    public float cookMinSec = 50, cookMaxSec = 130, lookUp = .6f, cookNapBelow = .4f, cookNap = .6f;
    // 吃饭（G 组；0 或空着 = 不演，老的 brain.json 就和上一版一样）：前两口里烫着一次的机会（早饭第一口必演），最后一口后面刮碗底的机会，站起来回头看一眼锅的机会
    public float eatHot, eatScrape, eatBack;
    // 出门、回家（E1 组；0 = 不演）：走到拱门前停一下，朝你挥手的机会（D-43），不挥就看看木牌（H-02）；精神低于 walkSleepyBelow 时困着走出门，挥手的机会换成 doorWaveTired；walkFull 吃完饱着走回来；noteGrab 回来时你正开着 DeepSeek，纸条顺手一收（H-17）
    public float doorWave, doorWaveTired, walkSleepyBelow, walkFull, noteGrab;
    // 离开坐垫（E2 组；0 = 不去）：傍晚去拍亮台灯，至少亮到 tripLamp；睡前（离就寝 90 分钟起）去拍暗，暗到 tripLampOff；tripBook 去电脑另一头看本子（多久一次写在 big 池子里）
    public float tripLamp, tripLampOff, tripBook;
    // 平时的池子：只写 on 时才加的几条（读进来时拼在外面同名那三个后面），和每件事一个的事件池
    public FishPick[] small = { }, big = { }, drowsy = { };
    public FishPick[] hot = { }, rain = { }, clear = { }, back = { }, backLong = { }, busy = { }, hungry = { }, expect = { }, away = { }, work = { }, late = { }, poke = { }, cool = { }, full = { }, pause = { }, cookWait = { }, eatGap = { }, eatFull = { };   // cool 热过以后凉下来、full 吃完坐回坐垫、pause 打字中停一下想词（不是事件，FishBrain.Next 里挑）；cookWait 等饭、eatGap 两口之间、eatFull 吃完坐着那一条（FishBrain.Build 里挑）
    /// <summary>on 时用的池子 = 外面那个 + 这里加的几条。改原有动作的权重、倾向只改外面那一处。</summary>
    public void Join(FishRules r) { small = r.small.Concat(small).ToArray(); big = r.big.Concat(big).ToArray(); drowsy = r.drowsy.Concat(drowsy).ToArray(); }
}

public sealed partial class FishBrain
{
    /// <summary>等着演的事，次序就是先后：热了、凉快了、下雨 > 你回来 > 其余。吃饭、睡觉、陪 DeepSeek 时都不演（Free），过期作废。</summary>
    enum Q { Hot, Cool, Rain, Clear, Back, Busy, Hungry, Expect, Away, Late, N }
    static readonly string[] Why = { "热了", "凉快了", "开始下雨", "雨停了", "你回来了", "显卡忙了一阵", "快到饭点，饿了", "快到你平时来的点", "你走开一阵了", "很晚了" }; static readonly FishWorld Unknown = new();
    readonly float[] cue = new float[(int)Q.N]; float sinceAct = 1e9f, hotIn, busyFor, busyIn, workFor, yawnIn, usual, rainFor, coolFor; int looked, habitDay; bool longBack, hot, cold, raining, seenHungry, expect, sweaty;   // rainFor：已经知道外面下没下雨多少秒了；sweaty、coolFor：演过「热了」、退热以后过了多少秒
    float mood = .5f, bored, heat, late, droop; bool resting;   // late：你昨晚用到多晚；droop：加在困意上的；resting：连着陪你太久或夜深了，停下来歇一下
    double seenAt, hereAt; readonly List<FishDay> days = new(); readonly Dictionary<string, double> did = new();   // 你最后一次动键鼠；最后一次停手满一分钟是什么时候（从那以后你一直在）；每天几点来几点走；每个动作上次什么时候做的

    public FishMood Mood(double t) => new() { energy = 1 - Sleepy(t), mood = mood, bored = bored, hungry = Hungry(t) };
    /// <summary>饿：从上一顿吃完到下一顿饭点，0 → 1；吃的时候一口口降到 0。</summary>
    float Hungry(double t)
    {
        if (Meal != null) return 1 - Mathf.Clamp01((float)((t - Meal.eatStart) / (Meal.kitchenOut - Meal.eatStart))); if (pending.Count > 0) return 1;
        double a = mealEndAt, b = t + Day; int d = (int)Math.Floor(t / Day) * 4; for (int k = d - 4; k < d + 8; k++) { double x = MealAt(k); if (x <= t) a = Math.Max(a, x); else b = Math.Min(b, x); } return Mathf.Clamp01((float)((t - a) / (b - a)));
    }
    double Ago(string action, double t) => did.TryGetValue(action, out double x) ? t - x : 1e9;
    bool Fresh(string action, double t) => Ago(action, t) >= R.feel.repeatMin * 60;
    /// <summary>这条现在有多想做：权重 × 四个数的倾向 × 下雨、冷 × 多久没做过了。</summary>
    float Weight(FishPick p, double t)
    {
        if (!R.feel.on) return p.weight; return Lean(p, Mood(t)) * (raining ? 1 + p.rain : 1) * (cold ? 1 + p.cold : 1) * Mathf.Clamp((float)Ago(p.action, t) / (R.feel.recentMin * 60), .05f, 1);
    }
    /// <summary>权重 × 四个数的倾向。</summary>
    static float Lean(FishPick p, FishMood m) { static float K(float k, float x) => Mathf.Max(0, 1 + k * (x - .5f)); return p.weight * K(p.energy, m.energy) * K(p.mood, m.mood) * K(p.bored, m.bored) * K(p.hungry, m.hungry); }
    /// <summary>出门那一刻的四个数，带着去做饭：等饭时演什么看它，跟着这顿饭存档。去吃饭的时候就是饿的。</summary>
    FishMood? Packed(double t) { if (!R.feel.on) return null; var m = Mood(t); m.hungry = 1; return m; }
    /// <summary>做了一件事：记下时刻，无聊降一截（好久没做的降得多）。</summary>
    void Did(string action, double t) { var f = R.feel; if (!f.on || action == "") return; bored *= 1 - f.boredDrop * Mathf.Clamp01((float)Ago(action, t) / (f.recentMin * 60)); lastInsert = action; did[action] = t; sinceAct = 0; if (action == "idle.yawn") lastYawn = t; }
    void Cheer(float x) { if (R.feel.on) mood += (1 - mood) * x; }
    FishPick[] Pool(FishPick[] mine, FishPick[] old) => R.feel.on && mine.Length > 0 ? mine : old;
    double Gap() { var f = R.feel; return !f.on ? 1 : Mathf.Clamp((1 - f.gapBored * (bored - .5f) - f.gapMood * (mood - .5f)) * (busyFor >= f.busySec ? f.busyGap : 1), f.gapMin, f.gapMax); }
    double GlanceGap() { var f = R.feel; return !f.on ? 1 : Mathf.Clamp(1 - f.glanceMood * (mood - .5f), .5f, 2) * (expect ? f.expectGlance : busyFor >= f.busySec ? f.busyGap : 1); }
    /// <summary>没精神就慢一点：心情差、热着的时候整段放慢。</summary>
    FishSeg Slow(FishSeg s) { if (!R.feel.on) return s; float k = 1 - R.feel.moodSlow * Mathf.Max(1 - 2 * mood, heat); s.t1 = s.t0 + (s.t1 - s.t0) / k; s.speed *= k; return s; }
    /// <summary>回差：on > off 是越大越算（热），on < off 是越小越算（冷）。x 是 NaN 当没有。</summary>
    static bool Band(bool was, float x, float on, float off) => on > off ? x >= on || was && x > off : x <= on || was && x < off;
    static float Top(float a, float b) => float.IsNaN(a) || b > a ? b : a;

    /// <summary>从事件池挑一条排上，then 是紧跟着的第二条。返回排上的动作名，没得挑（池子空、片段还没做、刚做过）返回 ""。must：刚做过也照演。事件池只放身体片段，不放 tail 和尾巴层。</summary>
    string Fire(FishPick[] pool, double now, string why, bool must = false)
    {
        string a = Pick(pool, now); if (a == "") a = Pick(pool, now, true, must); if (!book.Has(a) || Layer(a) != null) return ""; forced.Enqueue(a);
        foreach (var p in pool) if (p.action == a && book.Has(p.then) && Fresh(p.then, now)) { forced.Enqueue(p.then); break; }
        nextSmall = Math.Max(nextSmall, now + R.smallMinSec); Say(now, why + "：" + a); return a;
    }
    void Arm(Q q, float sec) => cue[(int)q] = sec;
    FishPick[] Pool(Q q) { var f = R.feel; return q switch { Q.Hot => f.hot, Q.Cool => f.cool, Q.Rain => f.rain, Q.Clear => f.clear, Q.Back => longBack ? f.backLong : f.back, Q.Busy => f.busy, Q.Hungry => f.hungry, Q.Expect => f.expect, Q.Late => f.late, _ => f.away }; }
    /// <summary>过了就寝时间：你还在动键鼠（停手不到 lateIdleMin 分钟），她就撑着陪你，最晚撑 lateStayMin 分钟。睡着以后键鼠吵不醒她。</summary>
    bool StayUp(double t) => R.feel.on && idle < R.feel.lateIdleMin * 60 && SinceBed(t) < R.feel.lateStayMin * 60;
    /// <summary>深夜打完一个哈欠，下一个隔多久：越晚越勤。</summary>
    float NextYawn(double t) => 60 * Mathf.Lerp(R.feel.lateYawnMaxMin, R.feel.lateYawnMinMin, (float)SinceBed(t) / 3600 / R.feel.lateFullHours);

    /// <summary>每帧一次，在 Follow 之后、Decide 之前。只读时钟和输入，不碰场景。</summary>
    void Feel(double now, FishWorld w)
    {
        var f = R.feel; if (!f.on) return; w ??= Unknown; float dt = (float)Math.Min(now - last, R.gapSec), keep = f.cueKeepMin * 60; bool night = Night(now); sinceAct += dt; for (int i = 0; i < cue.Length; i++) cue[i] -= dt;
        You(now, night, keep); if (idle >= 60) hereAt = now;
        if (Meal != null && Meal.point < 1e9) { if (engaged && engagedAt == now) { if (Ago("cook.point", now) >= 60) Aside("cook.wave", now); } else if (now - hereAt >= 60 && Ago("cook.wave", now) >= 60 && now >= Meal.cookStart + Meal.point) Aside("cook.point", now); }   // 两样隔满一分钟，指锅让挥手：你回来满一分钟她才指
        // 外面
        bool h = Band(hot, Top(w.cpuTemp, w.gpuTemp), f.hotC, f.hotOffC); hotIn -= dt; if (h && heat >= .5f && hotIn <= 0) { hotIn = f.hotEveryMin * 60; Arm(Q.Hot, keep); } if (!h) Arm(Q.Hot, 0); hot = h; Cool(w, dt, keep); heat = Mathf.MoveTowards(heat, h ? 1 : 0, dt / f.hotEaseSec);   // heat 过半才演 = 连着热满一分钟（hotEaseSec 的一半）：开程序时冲一下不算
        cold = Band(cold, w.tempC, f.coldC, f.coldOffC);
        rainFor = float.IsNaN(w.rain) ? 0 : rainFor + dt; bool r = Band(raining, w.rain, f.rainOn, f.rainOff); if (r != raining && rainFor > 30) { Arm(r ? Q.Rain : Q.Clear, keep); Arm(r ? Q.Clear : Q.Rain, 0); } raining = r;   // 刚知道的头 30 秒（雨有 20 秒过渡）只跟着变、不演：本来就在下的，预报取到时不算「开始下雨」，断掉时也不算「雨停了」
        if (Band(busyFor > 0, w.load, f.busyLoad, f.busyOffLoad)) { busyFor += dt; if (busyFor >= f.busySec && busyIn <= 0) { busyIn = f.busyEveryMin * 60; Arm(Q.Busy, keep); } } else { busyFor = 0; busyIn -= dt; }   // 一直忙着只看一次
        // 四个数
        bool lonely = !night && now - seenAt > f.lonelyMin * 60; float aim = Mathf.Max(0, .5f - f.hotMood * heat - (lonely ? f.lonelyMood : 0)); mood = aim + (mood - aim) * Mathf.Exp(-dt / (f.moodHours * 3600)); droop = f.hotSleepy * heat + f.lateSleepy * late;
        bored = pose == P.Curl || Doze || engaged || Meal != null ? Mathf.MoveTowards(bored, 0, dt / (f.boredLoseMin * 60)) : Mathf.Min(1, bored + dt / (f.boredFullMin * 60));
        // 饭前
        double next = NextMealIn(now); bool soon = next <= f.hungryFromMin * 60 && next > f.hungryToMin * 60; if (soon && !seenHungry) Arm(Q.Hungry, (float)next - f.hungryToMin * 60); seenHungry = soon;
        if (!night || pose == P.Curl) yawnIn = f.lateYawnMaxMin * 60; else if (Meal == null) yawnIn -= dt; Arm(Q.Late, yawnIn <= 0 ? 1 : 0);   // 陪你用 DeepSeek 时由 Work 演，平时在下面和别的事一起排
        if (Work(now, dt)) return;
        if (Meal != null || pose != P.Sit || engaged || leaving || sleepWant || pending.Count > 0 || forced.Count > 0 || Cur == null || Cur.kind != "base" || now - Cur.t0 < f.settleSec) return;   // 刚坐定先待一下，不一段压着一段
        for (int i = 0; i < cue.Length; i++) { if (cue[i] <= 0) continue; if (i != (int)Q.Back && sinceAct < f.eventGapSec) return; string a = Fire(Pool((Q)i), now, Why[i], i is (int)Q.Back or (int)Q.Cool); if (a == "") continue; cue[i] = 0; if (i == (int)Q.Hot) sweaty = true; if (i == (int)Q.Back && a is "idle.look" or "idle.wave") PatAt = now + 5; if (i == (int)Q.Busy) nextGlance = now + f.busyGlanceSec; if (i == (int)Q.Late) yawnIn = NextYawn(now); return; }
    }
    /// <summary>等饭时临场插一条，一顿最多一次：你开了 DeepSeek，她朝家挥手（K-27）；你在电脑前，她指指锅（K-26）。从现在起 20 秒里找一圈 K-18，切成「前半 + 它 + 后半」，后半接着这圈本来该到的那一帧，所以后面每一段的时刻都不变。
    /// 两刀都落在 K-18 的安全帧上，前半至少半秒（短过一帧的段演出层会漏掉，屏上闪一下），后半至少 2 秒（指锅不急，后面紧接着别的动作就要 10 秒，免得刚指完就打盹）；这圈前面刚演过别的就换下一圈。找不到返回假。不存档：重开就是原来那条线。</summary>
    bool Aside(string action, double now)
    {
        var l = Meal.segs; var a = book.Action(action); if (a == null || Cur.action == "cook.sleep" || Ago(action, now) <= now - Meal.start) return false; double len = book.Clip(a.clips[0]).last / 30.0 / a.speed; int k = l.IndexOf(Cur);
        for (int i = Math.Max(k, 1); i < l.Count && l[i].t0 < now + 20; i++)
        {
            var s = l[i]; if (s.action != "cook.wait" || l[i - 1].action != "cook.wait") continue; var safe = book.Clip(s.clip).safe;
            foreach (int f in safe)
            {
                double t = s.t0 + (f - s.from) / 30 / s.speed; if (t < Math.Max(now, s.t0 + .5) || t > now + 20 || t + len + (action == "cook.wave" || l[i + 1].action == "cook.wait" ? 2 : 10) > s.t1) continue; float g = s.Frame(t + len); if (Array.IndexOf(safe, (int)(g + .5f)) < 0) continue;
                var x = One(action, "wait", t, -1, -1, FishPlace.Kitchen); var y = One(s.action, "wait", x.t1, g, -1, FishPlace.Kitchen, 0); y.speed = s.speed; y.t1 = s.t1; s.t1 = t; l.Insert(i + 1, x); l.Insert(i + 2, y);
                for (int j = k + 1; j < l.Count; j++) l[j].serial = l[j - 1].serial + 1; serial = l[^1].serial; did[action] = t; Say(now, "等饭时插一条：" + action); return true;   // 段号重编：断了号，演出层会当成中间有几段没演到
            }
        }
        return false;
    }
    /// <summary>凉快了：演过「热了」才有，退下来连着 coolSec 秒才算，又热了就重数。读不到温度时停着不数。</summary>
    void Cool(FishWorld w, float dt, float keep)
    {
        if (hot) { coolFor = 0; Arm(Q.Cool, 0); return; } if (!sweaty || float.IsNaN(Top(w.cpuTemp, w.gpuTemp)) || (coolFor += dt) < R.feel.coolSec) return; sweaty = false; Arm(Q.Cool, keep);
    }
    /// <summary>你：来了、走了、平时几点来、昨晚用到几点。</summary>
    void You(double now, bool night, float keep)
    {
        var f = R.feel; double inp = now - idle, gone = inp - seenAt; const double Turn = 4 * 3600; int today = (int)Math.Floor((now - Turn) / Day); float hour(double t, int day) => (float)((t - day * Day) / 3600);
        if (gone > 0)
        {
            int d = (int)Math.Floor((inp - Turn) / Day); if (days.Count == 0 || days[^1].day != d) NewDay(d);
            var r = days[^1]; if (gone > f.comeGapMin * 60 && r.first == 0) r.first = hour(inp, d); r.last = hour(inp, d);
            if (seenAt > 0 && gone > f.backMin * 60 && idle < 120) { longBack = gone >= f.backLongMin * 60; Arm(Q.Back, keep); Cheer(Mathf.Lerp(f.backMood, f.backLongMood, (float)(gone / (f.backFullMin * 60)))); } seenAt = inp;   // 120 秒：开机、睡醒时第一帧手常常已经停了一会儿
        }
        if (habitDay != today)
        {
            habitDay = today; var come = new List<float>(); late = 0; foreach (var x in days) { if (x.day < today && x.first > 0) come.Add(x.first); if (x.day == today - 1) late = Mathf.Clamp01((x.last - R.bed - (R.bed < 12 ? 24 : 0)) / f.lateFullHours); }
            come.Sort(); usual = come.Count < f.habitDays ? 0 : come[come.Count / 2];   // 中位数；ponytail: 不分平日周末，真差得多再分两组
        }
        bool e = usual > 0 && !night && Math.Abs(hour(now, today) - usual) * 60 <= f.expectMin && (days[^1].day != today || days[^1].first == 0) && idle > 60; if (e != expect) Arm(Q.Expect, e ? f.expectMin * 60 : 0); expect = e;   // 你一到就作废
        double q = Quiet(now); if (q < 60 || engaged) looked = 0; else if (looked < f.awayLookMin.Length && q >= f.awayLookMin[looked] * 60) { looked++; Arm(Q.Away, 120); }
    }
    void NewDay(int d) { days.RemoveAll(x => x.day >= d || x.day < d - 30); days.Add(new FishDay { day = d }); habitDay = 0; }   // 单列出来：闭包只在换天时分配
    /// <summary>陪你用 DeepSeek 的时候：连着 workMin 分钟停下伸个懒腰；过了就寝时间，哈欠越打越勤。歇一下 = 收手坐好（D-36）→ 演完排着的 → 接着开工（D-23）。</summary>
    bool Work(double now, float dt)
    {
        var f = R.feel; if (!engaged || Meal != null) { workFor = 0; resting = false; return false; } if (!resting) forced.Clear();   // 开工前排着还没演的作废
        workFor += dt; if (resting || leaving || pending.Count > 0 || pose is not (P.Type or P.Think)) return true;
        bool Due(float over) => over >= 0 && (use != FishUse.Typing || over >= f.workGraceMin * 60);   // 你正打着字，最多再等 workGraceMin 分钟
        if (Due(workFor - f.workMin * 60) && Fire(f.work, now, "陪你很久了，歇一下") != "") { resting = true; workFor = 0; }
        else if (Due(-yawnIn) && Fire(f.late, now, "很晚了") != "") { resting = true; yawnIn = NextYawn(now); }
        return true;
    }

    // ---------------- 存档、断档、调钟 ----------------
    public sealed partial class Save { public bool felt; public float mood, bored, heat; public double ateAt, seenAt; public FishDay[] days = { }; public string[] did = { }; public double[] didAt = { }; public bool left; public FishMood leave; }   // left、leave：正在吃的这顿出门时的四个数；上一版的存档没有，left 就是假
    Save Note(Save s) { if (!R.feel.on) return s; s.felt = true; s.mood = mood; s.bored = bored; s.heat = heat; s.ateAt = mealEndAt; s.seenAt = seenAt; s.days = days.ToArray(); s.did = new string[did.Count]; s.didAt = new double[did.Count]; did.Keys.CopyTo(s.did, 0); did.Values.CopyTo(s.didAt, 0); if (Meal?.mood is FishMood m) { s.left = true; s.leave = m; } return s; }
    void Recall(Save s, double d) { seenHungry = true; if (!R.feel.on || !s.felt) return; mood = s.mood; bored = s.bored; heat = s.heat; hotIn = heat > 0 ? R.feel.hotEveryMin * 60 : 0; mealEndAt = s.ateAt + d; seenAt = s.seenAt + d; days.AddRange(s.days); for (int i = 0; i < Math.Min(s.did.Length, s.didAt.Length); i++) did[s.did[i]] = s.didAt[i] + d; }
    /// <summary>断档（页面关了、电脑睡了、辉叶退出过）：心情慢慢回到中间，无聊清零，等着演的作废。</summary>
    void Lapse(double sec) { mood = .5f + (mood - .5f) * Mathf.Exp((float)(-sec / (R.feel.moodHours * 3600))); bored = workFor = busyFor = rainFor = coolFor = 0; resting = sweaty = false; Array.Clear(cue, 0, cue.Length); }
    void Moved(double d) { seenAt += d; hereAt += d; foreach (var k in new List<string>(did.Keys)) did[k] += d; }
}
