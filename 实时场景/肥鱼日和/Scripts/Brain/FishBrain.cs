using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public enum FishPlace { Desk, Gap, Kitchen }
/// <summary>你在用 DeepSeek 的哪一步（ForegroundWatch 推断）：没在前台、在用、在打字、刚提交在等、在看回答。</summary>
public enum FishUse { None, Reading, Typing, Waiting }
public struct FishInput
{
    public double now;       // 墙上时钟：本地时间的秒数（DateTime.Now.Ticks / 1e7）
    public double awake;     // 开机以来醒着的秒数（不含睡眠）；NaN = 不知道
    public double boot;      // 开机以来的秒数（含睡眠）；NaN = 不知道
    public double idle;      // 键鼠多久没动（秒）
    public FishUse use;
    public FishWorld world;  // 天气、温度、负载（FishMood.cs）；null = 都不知道
}
/// <summary>池子里的一条：动作名 + 权重。afterMealMin / afterWakeMin：吃完饭、醒来以后多少分钟内不挑这条（0 = 不管；写在 brain.json，不写死在代码里）。
/// afterWorkMin：陪你用 DeepSeek 满多少分钟以后才挑。后面这些只在 feel.on 时有用：energy、mood、bored、hungry 是四个数的倾向（×(1 + k·(数 − 0.5))，0 = 不看），rain、cold 是下雨、冷时多挑几成，everyMin 是多少分钟内最多一次，then 是事件池里紧跟着演的第二条。
/// fromPart、toPart、perMeal、meals 只有一顿饭里的 cookWait、eatGap、eatFull 看：饭煮到（吃到）几成（0–1）之间才挑，一顿最多几次，哪几顿才挑（0 早饭、1 午饭、2 晚饭、3 夜宵）；0 或空 = 不管。</summary>
[Serializable] public class FishPick { public string action = ""; public float weight = 1, afterMealMin, afterWakeMin, afterWorkMin, energy, mood, bored, hungry, rain, cold, everyMin, fromPart, toPart; public int perMeal; public int[] meals = { }; public string then = ""; }
/// <summary>作息和节奏（Data~/brain/brain.json → Resources/FishBrain/brain.json）。</summary>
[Serializable]
public class FishRules
{
    public float wake = 7.5f, bed = .5f, bedIdleMin = 2, bedGraceMin = 10, cookMin = 25, eatMinMin = 4, eatMaxMin = 6, biteEveryMinSec = 20, biteEveryMaxSec = 25, mealWindowMin = 150, gapSec = 60, stairsSec = 5;
    public float deepSeekEnterSec = 2, handsOnSec = 15, standbySec = 180, noInputSec = 240, mealLeaveAwaySec = 15, mealLeaveIdleSec = 30, sentenceMinSec = 20, sentenceMaxSec = 60, mealWaitMaxSec = 120;
    public float drowsyIdleMin = 5, napIdleMin = 18, napMealGuardMin = 10, napMaxMin = 90, smallMinSec = 90, smallMaxSec = 200, bigMinSec = 600, bigMaxSec = 1200, glanceMinSec = 60, glanceMaxSec = 150, workGlanceMinSec = 300, workGlanceMaxSec = 600;
    public int bitesMin = 10, bitesMax = 14; public float waitExtraMinSec = 60, waitExtraMaxSec = 180, pokeCooldownSec = 6, waitSlow = .85f, waitFast = 1.2f;
    public float answerEverySec = 60, sleepMoveMinSec = 25, sleepMoveMaxSec = 75, stayUpMin = 60;   // 「回答出来了」至少隔多久演一次；睡着时隔多久动一下耳鳍或尾巴；就寝前后多少分钟内还有一顿饭，就先不睡
    public FishPick[] small = { }, big = { }, drowsy = { };
    // 事件池：饭点到了（mealIdle 在坐垫上闲着、mealBusy 正陪你打字），起身以后写纸条之前站一下（deskStand），按下开始键以后靠过去之前站一下（kitchenStand）。挑法同上面三个，空池子就不演
    public FishPick[] mealIdle = { }, mealBusy = { }, deskStand = { }, kitchenStand = { };
    public float tailHoldMinSec = 4, tailHoldMaxSec = 9;   // 卷尾（池子里挑到 tail.curl）在停留段停几秒
    public string[] titles = { "DeepSeek" }, processes = { "deepseek" }, browsers = { "chrome", "msedge", "firefox" };   // 完整的浏览器名单在 brain.json；用户自己加的在 大肥鱼.json 的 browsers
    public int typeWindow = 5, typeHits = 3, retypeWindow = 9, retypeHits = 7; public float submitStreakSec = 3, submitIdleSec = 2, answerMinSec = 8, answerMaxSec = 22;
    public string[] fresh = { }; public int askHits = 3; public float askMinSec = 5, askMaxSec = 7, askMouseSec = 3, askLateSec = 20;   // 短问题：新对话的标题以哪句开头；那一页上至少打了几秒；补演几秒「在等」；最后动的是鼠标时要停够几秒；停手太久就不补了（ForegroundWatch.Asked）
    public FishFeel feel = new();   // 「她有自己的状态」（FishMood.cs）
    public FishRules Copy() => (FishRules)MemberwiseClone();
    public static FishRules Load() { var t = Resources.Load<TextAsset>("FishBrain/brain"); var r = t ? JsonUtility.FromJson<FishRules>(t.text) : new FishRules(); r.feel.Join(r); return r; }
}

/// <summary>她正在演的一段：哪个片段的哪几帧，从什么时刻到什么时刻。演出层只看它和当前时刻，所以任何时刻都能直接摆到位。</summary>
public sealed class FishSeg
{
    /// <summary>一段接一段连着编号：演出层看到号不连着，就知道中间有几段没演到，要把道具重新摆一遍。</summary>
    public int serial; public string action = "", clip = "", walk = ""; public float from, to, speed = 1, fade = .25f, mix0, mix1; public double t0, t1; public bool loop, snap; public string beats = ""; public const float ChewSec = 148 / 30f; public FishPlace place; public string kind = "", note = "";   // note：cut = 已经定好在哪一帧切走；gulp = 这一口烫着了，不加嚼（FishProps.ChewFace）
    /// <summary>tail：这一段叠着哪条尾巴层（动作名，L-07 卷尾），从 t0 起放；hold：在停留段停几秒。pinned：根钉在 pin（房间局部 x, y, z, yaw），给自己没有根位移、接在哪就站在哪的片段（G-25 站着等、G-15 站着伸懒腰）。</summary>
    public string tail = ""; public float hold; public bool pinned; public Vector4 pin;
    /// <summary>turns：片段中间那一圈（ringA–ringB 两帧，face.json 的 stay）一共转几圈，1 = 从头放到尾。还是这一段、这一个片段，只是帧往回走，不淡化、不多混片段。</summary>
    public int turns = 1, ringA, ringB;
    /// <summary>gait：这一段走路叠着哪种走法（动作名，FishBook.Gaits），空 = 平常走。lookA–lookB：走位表里的回头、点头、眼睛从 A 帧的 0 成走到 B 帧的 10 成（A 可以比 B 大，那就是收掉）；两个一样 = 不管，照表。</summary>
    public string gait = ""; public float lookA, lookB; public float Look(float f) => lookA == lookB ? 1 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lookA, lookB, f));
    public float Frame(double t) => Past(Math.Min(t, t1));
    /// <summary>同上，只是到了 t1 不停：正在淡出的那一段用它接着往前放（不循环的放到 to 为止），换段时身子不会先定住再走。</summary>
    public float Past(double t)
    {
        float f = (float)Math.Max(0, (t - t0) * 30 * speed), n = to - from; if (n <= 0) return from;
        if (!loop) { float x = from + f; if (turns > 1 && x >= ringB) x -= (ringB - ringA) * Math.Min(turns - 1, (int)((x - ringA) / (ringB - ringA))); return Mathf.Min(x, to); }   // 到圈尾那一刻就算下一圈的头，圈尾那帧的事件（看回正面）只在出圈时生效
        float r = Mathf.Repeat(f, n); return from + (r < .001f && f > 0 ? n : r);   // 刚好转完一圈时停在末帧，不绕回 0：接下一段淡化要从这里开始
    }
    /// <summary>和低位那条片段（K-37_OneBiteLow）混多少：碗里的饭低下去，勺子跟着低。两口之间慢慢过渡。</summary>
    public float Mix(double t) => mix0 == mix1 ? mix0 : Mathf.Lerp(mix0, mix1, (float)((t - t0) / Math.Max(1e-3, t1 - t0)));
    /// <summary>两口之间的小节拍：第一拍固定是嚼（ChewSec 秒），其余平分剩下的时间；中间插了一条的，后半段不从嚼开始，几拍平分。c 嚼、l 看液晶屏、y 看你、p 拍尾、s 晃晃、r 看着碗。x：这一拍走了几秒，len：一共几秒。</summary>
    public char Beat(double t, out float x, out float len)
    {
        x = (float)(t - t0); len = ChewSec; if (beats == "") return ' '; if (beats[0] != 'c') { len = (float)(t1 - t0) / beats.Length; int j = Mathf.Clamp((int)(x / len), 0, beats.Length - 1); x -= j * len; return beats[j]; }
        if (x < ChewSec || beats.Length == 1) return beats[0]; x -= ChewSec; len = (float)(t1 - t0 - ChewSec) / (beats.Length - 1); int i = Mathf.Clamp((int)(x / len), 0, beats.Length - 2); x -= i * len; return beats[i + 1];
    }
    public override string ToString() => $"{place}/{kind}/{action}{(walk != "" ? ":" + walk : "")}";
}

/// <summary>一顿饭：出门前就把整条时间线排好（写纸条 → 下楼 → 做饭 → 等 → 盛 → 吃 → 回家），之后只按时钟走，不折返。</summary>
public sealed class FishMeal
{
    public int key; public uint seed; public double start, end, noteUp, noteGone, kitchenIn, cookStart, cookEnd, serve, eatStart, kitchenOut; public int bites; public readonly List<FishSeg> segs = new();
    /// <summary>mood：出门那一刻的四个数，等饭演什么只看它，重启后才排得回一样；null = feel 关着，或者是上一版的存档，照原来那样等。point：开煮多少秒以后可以朝你指指锅（K-26）。</summary>
    public FishMood? mood; public double point = 1e9;
    public int At(double t) { int i = 0; while (i < segs.Count - 1 && segs[i].t1 <= t) i++; return i; }
    /// <summary>吃完第 k 口以后碗里还剩多少（1 = 满碗）：和 Kitchen_Rice.json 的 bites 表同一条公式，推广到 10–14 口。最后剩 0.1，收尾那段归零。</summary>
    public static float After(int k, int n) => k <= 0 ? 1 : k >= n ? .1f : 1 - .8f * k / (n - 1);
    /// <summary>碗里的饭到哪一步了：吃完几口、盛好没有、是不是空碗。收尾那段（F214 饭没了）演完以后一直是空的：后面再哈气、歇着，碗里也不会又冒出饭来。</summary>
    public void Bowl(FishSeg now, double t, out int eaten, out bool served, out bool empty)
    {
        eaten = 0; served = empty = false; foreach (var x in segs) { if (x.t1 > t && x != now) break; bool done = x.t1 <= t; if (x.action == "cook.serve") served = done; if (x.action == "eat.bite" && x.kind == "eat" && done) { if (x.from == 31) eaten++; if (x.from == 194) empty = true; } if (x.action == "eat.rise") empty = true; }
    }
    /// <summary>这个片段自己带勺子轨（她拿着勺）。</summary>
    public static bool Spoon(FishClip c) { if (c != null) foreach (var k in c.props) if (k.prop == "勺子") return true; return false; }
    /// <summary>第 f 帧勺里有没有饭：片段里 Show SpoonRice 那一帧出，Hide 后 3 帧嘴合上了才没（end）。</summary>
    public static bool Scoop(FishClip c, float f, out float end) { float show = 1e9f; end = -1; if (c != null) foreach (var e in c.events) if (e.target == "SpoonRice") { if (e.name == "Show") show = e.frame; else if (e.name == "Hide") end = e.frame + 3; } return f >= show && f < end; }
    /// <summary>她在走路，或者在动手做饭、收拾（厨房里带道具轨的那几步，吃饭除外）。站着看、靠着等、饭好了竖耳朵都不算。</summary>
    public static bool Hands(FishSeg s) => s.walk != "" || s.action is "cook.open" or "cook.rice" or "cook.close" or "cook.start" or "cook.steam" or "cook.bowl" or "cook.serve" or "eat.leave";
    /// <summary>画面该不该升到 30 帧：在走、在动手，或者刚停下不到 5 秒。5 秒盖得过两段路中间收纸条的 4.8 秒，帧率不来回跳。她只有去吃饭这一趟才走路，所以只看这条时间线。</summary>
    public bool Busy(double t) { foreach (var s in segs) if (t >= s.t0 && t < s.t1 + 5 && Hands(s)) return true; return false; }
}

/// <summary>作息、四餐、陪你用 DeepSeek、犯困、小动作。纯逻辑：不碰场景、不读系统、不跑协程；喂给它「现在几点、你多久没动键鼠、DeepSeek 在不在用」，
/// 它给出现在该演哪一段（Cur）。加速跑和真实运行是同一条路。所有长状态都按墙上时钟算，页面关掉再开、断帧、冷启动都能从时钟推回来（规则见 REPORT_B1 第 1 节）。</summary>
public sealed partial class FishBrain
{
    enum P { Sit, Type, Think, Curl }
    public readonly FishBook book; public FishRules R; public readonly float[] mealHours = { 8, 12, 18.5f, 22.5f }; public bool sync = true;
    public FishSeg Cur { get; private set; } public FishMeal Meal { get; private set; }
    public Action<double, string> Log;
    /// <summary>给演出层的小信号（时刻）：拍尾触地、瞄你一眼的起止、耳鳍一弹。</summary>
    /// <summary>时钟被调过的总量（秒）。演出层拿它把自己记的时刻一起挪，画面不跳。</summary>
    public double Shifted { get; private set; }
    public double PatAt = -1e9, GlanceFrom = -1e9, GlanceTo = -1e9, FlickAt = -1e9;

    P pose = P.Sit; double last = -1, scan, lastAwake = double.NaN, lastBoot = double.NaN;   // scan：饭点看到哪了（时钟往前跳时它留在原处，跳过的饭点不丢）
    uint rng = 2463534242; int serial;
    // DeepSeek
    bool engaged, parked, on; double onSince = -1, lastOn = -1e9, lastEngaged = -1e9, engagedAt; FishUse use; bool answerDue; double lastAnswer = -1e9; int typeRun, lastType = -1, ponder;
    // 饭
    readonly List<(int key, double at)> pending = new(); readonly List<int> eaten = new(); bool leaving, waiting, mealCue; double waitFrom, sentence; double mealEndAt = -1e9;   // mealCue：饭点刚到，还没从 mealIdle / mealBusy 里挑一条演
    // 睡
    bool sleepWant, workWant, nightSleep, yawned, peek; double napStart, lastWake = -1e9, lastInput = -1e9, idle, nextStir; int stirs;
    readonly float[] hours = new float[4], said = new float[4]; double hoursAt = -1;   // 看到的饭点、记过日志的饭点：改动停下 3 秒才记一笔
    // 小动作
    bool Doze => Cur != null && Cur.kind == "doze";   // 坐着睡着了（D-18）：pose 还是 Sit
    double nextSmall, nextBig, nextGlance, lastYawn = -1e9, lastPoke = -1e9; string lastInsert = ""; readonly Queue<string> forced = new(); int pokes;

    public FishBrain(FishBook b, FishRules r, uint seed = 2463534242) { book = b; R = r; rng = seed == 0 ? 1 : seed; }

    // ---------------- 时钟 ----------------
    public const double Day = 86400;
    public static double Seconds(DateTime t) => t.Ticks / 1e7; public static DateTime Date(double s) => new((long)(s * 1e7));
    static double Tod(double t) => t - Math.Floor(t / Day) * Day;
    /// <summary>睡觉时段 [就寝, 起床)，可以跨零点。</summary>
    public bool Night(double t) => Within(Tod(t) / 3600, R.bed, Wake); static bool Within(double h, double a, double b) => a <= b ? h >= a && h < b : h >= a || h < b;
    /// <summary>起床：07:30 和早饭里较早的那个。早饭设在 07:30 以前，她就为早饭早起，不会天天睡过去。</summary>
    public float Wake { get { float b = Mathf.Round(mealHours[0] * 4) / 4; return Within(b, R.bed, R.wake) ? b : R.wake; } }
    /// <summary>作息和饭点撞上时，面板上提示的那一句；没撞上是空的。说的就是上面这几条规则：早饭在起床前，她早起；睡觉时段里还有一顿，stayUpMin 以内的等吃完再睡，更晚的起来吃。</summary>
    public static string Clash(float[] meals, float wake, float bed, float stayUpMin = 60)
    {
        string C(int i) { int m = Mathf.RoundToInt(meals[i] * 4) * 15; return $"{MealName[i]} {m / 60 % 24:00}:{m % 60:00}，"; }
        if (Within(meals[0], bed, wake)) return C(0) + "她会早起来吃"; for (int i = 1; i < 4; i++) if (Within(meals[i], bed, wake)) return C(i) + (Mathf.Repeat(meals[i] - bed, 24) * 60 <= stayUpMin ? "她吃完才睡" : "她会起来吃"); return "";
    }
    double SinceBed(double t) { double d = Tod(t) - R.bed * 3600; return d < 0 ? d + Day : d; }
    double MealAt(int key) => Math.Floor(key / 4.0) * Day + Math.Round(mealHours[((key % 4) + 4) % 4] * 4) / 4 * 3600;   // 面板 15 分钟步进
    static readonly string[] MealName = { "早饭", "午饭", "晚饭", "夜宵" }; public static string Name(int key) => MealName[((key % 4) + 4) % 4];
    double NextMealIn(double t) { double best = 1e9; int d = (int)Math.Floor(t / Day); for (int k = d * 4; k < d * 4 + 8; k++) { double x = MealAt(k) - t; if (x > 0 && x < best && !eaten.Contains(k)) best = x; } return best; }
    float Rnd() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
    double Rnd(double a, double b) => a + (b - a) * Rnd();
    static float Rnd(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }

    // ---------------- 困意（L-13） ----------------
    /// <summary>困意 0–1：全天有下限 0.28；醒来 0.4；午后 0.6；23 点起每小时 +0.15，1 点后 ≥0.8；饭后、久坐略高。</summary>
    public float Sleepy(double t)
    {
        float h = (float)(Tod(t) / 3600), s = .28f; static float S(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        s = Mathf.Max(s, .4f * (1 - S(Wake, Wake + .5f, h)) * (h >= Wake ? 1 : 0)); s = Mathf.Max(s, Mathf.Lerp(.28f, .6f, S(12.5f, 13.5f, h) * (1 - S(15, 16, h))));
        if (h >= 23) s = Mathf.Max(s, .35f + .15f * (h - 23)); if (h < Wake) s = Mathf.Max(s, h >= 1 ? .82f : .5f + .3f * h);
        s += .12f * Mathf.Clamp01((float)(1 - (t - mealEndAt) / 1800)) * (t > mealEndAt ? 1 : 0); if (engaged) s += Mathf.Min(.2f, .1f * (float)((t - engagedAt) / 3600)); s += droop;
        if (Drowsy(t)) s = Mathf.Max(s, .62f); return Mathf.Clamp01(s);
    }
    double Quiet(double t) => t - Math.Max(Math.Max(lastInput, lastWake), mealEndAt);
    bool Drowsy(double t) => !engaged && Quiet(t) >= R.drowsyIdleMin * 60;

    // ---------------- 每帧 ----------------
    public void Tick(in FishInput i)
    {
        double now = i.now; idle = i.idle;
        if (last < 0) { lastAwake = i.awake; lastBoot = i.boot; Array.Copy(mealHours, hours, 4); Array.Copy(mealHours, said, 4); Start(now); }
        else
        {
            // 真的过了多久看含睡眠的开机时长，它不受对时、改时区影响；墙上时钟多走或少走的那部分就是有人调了时钟 → 整条时间线跟着平移
            double real = double.IsNaN(i.boot) || double.IsNaN(lastBoot) || i.boot < lastBoot ? Math.Max(0, now - last) : i.boot - lastBoot, off = now - last - real;
            if (Math.Abs(off) > 1) Shift(off, now); else if (now < last) now = last;
            if (now - last > R.gapSec) Away(last, now, real - (i.awake - lastAwake) < R.gapSec, real - (i.awake - lastAwake) < R.gapSec ? "页面关了一阵" : "电脑睡了一阵");   // NaN 比较为假 = 当成睡了
        }
        if (now - lastInput > 60 && i.idle < 3 && i.use == FishUse.None && R.feel.on && R.feel.peekEveryMin > 0 && nightSleep && Asleep && Ago("sleep.peek", now) >= R.feel.peekEveryMin * 60 && book.Has("sleep.peek")) peek = true;   // 夜里睡着，你动了键鼠：想睁一只眼看看
        bool back = now - lastInput > 600 && i.idle < 3 && lastInput > 0; lastInput = Math.Max(lastInput, now - i.idle);
        Hours(now); Follow(now, i.use); if (back && !R.feel.on && Meal == null && pose == P.Sit && !engaged) { forced.Enqueue("idle.look"); PatAt = now + 5; Say(now, "你回来了"); }
        Crossing(now); Feel(now, i.world); Decide(now); Cut(now); Advance(now); Glance(now); Lamps(now, i.world); last = now; lastAwake = i.awake; lastBoot = i.boot;
    }
    /// <summary>DeepSeek 在不在用：到前台 2 秒才开工；离开 3 分钟、或在前台但 4 分钟没动键鼠，收工。</summary>
    void Follow(double now, FishUse u)
    {
        on = sync && u != FishUse.None; if (on) { if (onSince < 0) onSince = now; lastOn = now; } else onSince = -1;
        if (use == FishUse.Waiting && u == FishUse.Reading) answerDue = true; if (u == FishUse.Typing) answerDue = false; use = u;
        if (parked && (!on || idle < 3)) parked = false;
        if (!engaged) { if (on && !parked && now - onSince >= R.deepSeekEnterSec && idle < 60) { engaged = true; engagedAt = now; nextGlance = now + Rnd(R.workGlanceMinSec, R.workGlanceMaxSec); Say(now, "开始陪你用 DeepSeek"); } }
        else if (!on && now - lastOn >= R.standbySec) { engaged = false; Say(now, "你切走超过 3 分钟，收工"); }
        else if (on && idle >= R.noInputSec) { engaged = false; parked = true; Say(now, "DeepSeek 开着但很久没输入，收工"); }
        if (engaged) lastEngaged = now;
    }
    /// <summary>面板上改了饭点：拖动停下 3 秒后记一条日志；改到的时刻今天已经过了，就说明从明天开始（错过的不补）。</summary>
    void Hours(double now)
    {
        for (int i = 0; i < 4; i++) if (hours[i] != mealHours[i]) { hours[i] = mealHours[i]; hoursAt = now; } if (hoursAt < 0 || Math.Abs(now - hoursAt) < 3) return; hoursAt = -1;
        for (int i = 0; i < 4; i++) { if (said[i] == hours[i]) continue; said[i] = hours[i]; int k = (int)Math.Floor(now / Day) * 4 + i; Say(now, $"{Name(k)}改到 {Date(MealAt(k)):HH:mm}" + (MealAt(k) > now ? "" : eaten.Contains(k) ? "，今天的已经吃过了" : Waits(k) ? "" : "，今天已经过了这个时刻，从明天开始")); }
    }
    /// <summary>时钟走过饭点：记下来等着去吃。设在睡觉时段的饭点也算：她起来吃，吃完接着睡。</summary>
    void Crossing(double now)
    {
        double late = R.mealWindowMin * 60;
        for (int j = pending.Count - 1; j >= 0; j--) { var p = pending[j]; if (MealAt(p.key) > now || eaten.Contains(p.key)) pending.RemoveAt(j); else if (now - p.at > late) { pending.RemoveAt(j); Eat(p.key); Say(now, Name(p.key) + "：拖得太久，跳过"); } }   // 改晚了就重新等
        for (int k = (int)Math.Floor(scan / Day) * 4; k < (int)Math.Floor(now / Day) * 4 + 4; k++)
        {
            double t = MealAt(k); if (t <= scan || t > now || eaten.Contains(k) || Waits(k)) continue;
            if (now - t > late) { Eat(k); Say(now, Name(k) + "：时钟往前跳过了，算吃过"); } else { pending.Add((k, t)); mealCue = Meal == null; Say(now, Name(k) + "：饭点到"); }   // 正在吃上一顿时过的饭点：回来直接出门，不再演「肚子饿了」
        }
        scan = now;
    }
    bool Waits(int key) { foreach (var p in pending) if (p.key == key) return true; return false; }
    void Eat(int key) { if (eaten.Contains(key)) throw new InvalidOperationException("同一顿饭记了两次 " + key); eaten.Add(key); if (eaten.Count > 24) eaten.RemoveAt(0); }
    void Decide(double now)
    {
        if (Meal != null) { workWant = sleepWant = leaving = false; return; }
        // 出门：没在陪你就走；在陪你，等你停下（离开 15 秒、或 30 秒没动）或她把手上这句写完（最长 2 分钟），哪个先到算哪个
        if (pending.Count > 0 && !leaving)
        {
            if (!engaged) leaving = true;
            else
            {
                if (!waiting) { waiting = true; waitFrom = now; sentence = Math.Min(Rnd(R.sentenceMinSec, R.sentenceMaxSec), R.mealWaitMaxSec); }
                if (!on && now - lastOn >= R.mealLeaveAwaySec) { leaving = true; Say(now, "你停下了，去吃饭"); } else if (idle >= R.mealLeaveIdleSec) { leaving = true; Say(now, "你没在输入，去吃饭"); } else if (now - waitFrom >= sentence) { leaving = true; Say(now, "这句写完了，去吃饭"); }
            }
        }
        if (pending.Count == 0) leaving = waiting = false;
        workWant = engaged && !leaving && !resting; bool night = Night(now); if (night && pose == P.Curl) nightSleep = true;   // 就寝以前就躺下的，过了就寝时间也算夜里睡（偷看、早上拍脸看它）
        if (workWant || pending.Count > 0) sleepWant = false;
        else if (night) sleepWant = pose == P.Curl || NextMealIn(now) > R.stayUpMin * 60 && now - Math.Max(lastEngaged, lastWake) >= 60 && (R.feel.on ? !StayUp(now) : idle >= R.bedIdleMin * 60 || SinceBed(now) >= R.bedGraceMin * 60);   // feel 开着：你还在动键鼠就撑着陪你
        else if (pose == P.Curl || Doze) sleepWant = !nightSleep && !expect && idle >= 3 && now - napStart < R.napMaxMin * 60;   // 白天的小睡：你一动键鼠就醒；夜里睡的到点起。expect：快到你平时来的点，不睡，睡着的就醒（feel 关着时一直是假）
        else sleepWant = !expect && Ago("idle.pat", now) >= 1800 && Quiet(now) >= R.napIdleMin * 60 && NextMealIn(now) > R.napMealGuardMin * 60;   // 刚拍过脸提神，半小时内不打盹
    }
    /// <summary>该换事了：在这一段的下一个安全帧切（最多等到这段自己演完；手里有东西的片段安全帧就是放下之后）。</summary>
    void Cut(double now)
    {
        if (Cur == null || Meal != null) return; if (trip != "") { Yield(now); return; } var s = Cur; bool go = s.kind switch
        {
            "base" => workWant || leaving || sleepWant || forced.Count > 0 || LampDue(now), "insert" => workWant || leaving || poked == s.serial || s.turns > 1 && cue[(int)Q.Back] > 0, "chin" => workWant || Unchin, "sleep" => !sleepWant || peek, "doze" => !sleepWant || leaving,
            "type" or "pause" => !workWant || !on || use != FishUse.Typing, "hold" => !workWant || on || now - lastOn >= R.handsOnSec, "read" => !workWant || !on || use != FishUse.Reading,
            "think" => !workWant || !on || use != FishUse.Waiting, "standby" => !workWant || on, _ => false
        };
        if (!go || s.note == "cut") return; float f = s.Frame(now), best = s.to; bool still = f > s.ringA && f < s.ringB && book.Action(s.action).still; if (still) f = s.ringB; if (s.kind is "base" or "hold" or "read" or "think" or "standby" or "type" or "chin") best = f;   // 手都在键盘上、或者托着腮不动，随时能接
        else { var c = book.Clip(s.clip); if (c != null) foreach (int x in c.safe) if (x >= f && x < best) best = x; }
        if ((s.kind == "doze" || s.action == "idle.hugtail") && f <= s.ringA && best > s.ringB) return;   // 眼睛正要合上（D-18 F67–F96、D-17 F13–F66）：进了圈再跳到圈尾，不然要多睡一整口气。只点名这两条：按 still 放宽，G-08 也会变
        if (s.kind is "type" or "pause") foreach (var e in book.Clip(s.clip).events) if (e.name == "KeyDown" && best >= e.frame - 1 && best < e.frame + 3) best = Mathf.Min(e.frame + 3, s.to);   // 手指正往下按：等它抬起来（按键后 3 帧）再换，最多晚 8 帧
        if (s.turns > 1 || still) { s.from = f; s.t0 = now; s.turns = 1; s.t1 = now + (s.to - f) / 30 / s.speed; }   // 正在转圈：手上这一圈转完就出去
        double wait = (best - f) / 30 / s.speed; if (s.kind == "insert" && !still && wait > 1.5 && s.speed < 1.4f) { s.from = f; s.t0 = now; s.speed = 1.5f; s.loop = false; wait = (best - f) / 45; }   // 先把手上的放下，快一点
        if (s.tail != "") wait = Math.Max(wait, Untuck(s, now));   // 尾巴卷着：先退回原位再换
        s.t1 = Math.Min(s.t1, now + wait); s.note = "cut";
    }
    /// <summary>尾巴层从头放到尾要几秒（停留段停 hold 秒）。</summary>
    static double TailLen(FishClip c, float hold) => (c.hold.Length == 2 ? c.last - (c.hold[1] - c.hold[0]) : c.last) / 30.0 + (c.hold.Length == 2 ? hold : 0);
    /// <summary>叠着尾巴层的那一段要换事了：停留段剪到现在为止（还没卷到位就不停），返回尾巴退回原位还要几秒。</summary>
    double Untuck(FishSeg s, double now)
    {
        var c = book.Clip(book.Action(s.tail).clips[0]); double x = now - s.t0; if (c.hold.Length == 2) s.hold = (float)Math.Max(0, Math.Min(s.hold, x - c.hold[0] / 30.0));
        return Math.Max(0, TailLen(c, s.hold) - x);
    }
    /// <summary>挑到的动作是不是尾巴层（face.json 写了 blend）。</summary>
    FishClip Layer(string action) { var a = book.Action(action); var c = a == null || a.clips.Length == 0 ? null : book.Clip(a.clips[0]); return c != null && c.blend != "" ? c : null; }
    void Advance(double now)
    {
        for (int guard = 0; Cur == null || Cur.t1 <= now; guard++)
        {
            if (guard > 4000) throw new InvalidOperationException("卡死：" + Cur);
            double t = Cur == null ? now : Cur.t1; if (Meal == null && now - t > 2) t = now;
            if (Meal != null) { int k = Meal.segs.IndexOf(Cur) + 1; if (k < Meal.segs.Count) { if (Meal.segs[k].action == "desk.pocket") Grab(k); Cur = Meal.segs[k]; continue; } Done(Meal.end); }
            Cur = Next(t);
        }
    }
    /// <summary>吃完回来走到纸条边，你正开着 DeepSeek：D-50 换成顺手一抓（H-17），后面几段和回到坐垫的时刻一起提前。段号沿用，不然画面会闪。不存档：这几秒里重开，本来就是直接摆好的。</summary>
    void Grab(int k)
    {
        if (!on || Meal.mood == null || !R.feel.on || R.feel.noteGrab <= 0 || !book.Has("desk.grab")) return;
        var o = Meal.segs[k]; var x = One("desk.grab", o.kind, o.t0); serial--; x.serial = o.serial; x.fade = o.fade; double less = (o.to - o.from) / 30.0 / o.speed - (x.t1 - x.t0); x.t1 = o.t1 - less; Meal.segs[k] = x;
        while (++k < Meal.segs.Count) { Meal.segs[k].t0 -= less; Meal.segs[k].t1 -= less; } Meal.end -= less; Meal.noteGone = x.t0 + At(x, "Hide", 52); Say(o.t0, "你在等着，纸条顺手一收");
    }
    /// <summary>省着瞄你：待机 1–2.5 分钟一次，陪工作 5–10 分钟一次。只动眼睛和头，不播片段。</summary>
    void Glance(double now)
    {
        if (now < nextGlance || Meal != null || Cur.kind is not ("base" or "type" or "standby" or "think" or "read" or "chin")) return;
        GlanceFrom = now; GlanceTo = now + Rnd(1.2, 2.5); nextGlance = now + (engaged ? Rnd(R.workGlanceMinSec, R.workGlanceMaxSec) : Rnd(R.glanceMinSec, R.glanceMaxSec)) * GlanceGap();
    }

    // ---------------- 书桌：下一段演什么 ----------------
    FishSeg One(string action, string kind, double t, float from = -1, float to = -1, FishPlace place = FishPlace.Desk, int which = -1)
    {
        var a = book.Action(action); if (a == null || a.clips.Length == 0) throw new InvalidOperationException("actions.json 里没有 " + action);
        int pick = 0; if (which >= 0) pick = which % a.clips.Length; else if (a.clips.Length > 1) { do pick = (int)(Rnd() * a.clips.Length); while (pick == lastType); lastType = pick; }
        var c = book.Clip(a.clips[pick]) ?? throw new InvalidOperationException("FishBook 里没有片段 " + a.clips[pick]);
        var s = new FishSeg { serial = ++serial, action = action, clip = c.id, kind = kind, place = place, t0 = t, fade = a.fade, speed = a.speed, from = from >= 0 ? from : a.from >= 0 ? a.from : 0, to = to >= 0 ? to : a.to >= 0 ? a.to : c.last };
        s.t1 = t + (s.to - s.from) / 30.0 / s.speed; if (a.turns.Length == 2 && c.stay.Length == 2 && s.from == 0 && s.to == c.last) Spin(s, a.turns[0] + Math.Min((int)(Rnd() * (a.turns[1] - a.turns[0] + 1)), a.turns[1] - a.turns[0])); return s;   // 写了 turns 的才动随机数
    }
    /// <summary>中间那一圈（face.json 的 stay）一共转 n 遍。Laps：这个动作一共演 sec 秒（不超过）要转几遍。</summary>
    FishSeg Spin(FishSeg s, int n) { var c = book.Clip(s.clip); s.ringA = c.stay[0]; s.ringB = c.stay[1]; s.turns = n; s.t1 = s.t0 + (s.to - s.from + (s.ringB - s.ringA) * (n - 1)) / 30.0 / s.speed; return s; }
    int Laps(string action, double sec) { var c = book.Clip(book.Action(action).clips[0]); return 1 + Math.Max(0, (int)((sec * 30 - c.last) / (c.stay[1] - c.stay[0]))); }
    FishSeg Loop(string action, string kind, double t, double until = 0, FishPlace place = FishPlace.Desk) { var s = One(action, kind, t, -1, -1, place); s.loop = s.to > s.from; if (until > t) s.t1 = until; else if (s.t1 - t < 2) s.t1 = t + 10; return s; }   // 标准姿势只有两帧，别每帧换一段
    FishSeg Next(double t)
    {
        if (pose == P.Curl)
        {
            if (sleepWant)   // 睡着：整圈整圈地呼吸，隔 25–75 秒抖一下耳鳍或弹一下尾巴
            {
                if (peek) { peek = false; did["sleep.peek"] = t; return One("sleep.peek", "sleep", t); }
                if (nextStir == 0) nextStir = t + Rnd(R.sleepMoveMinSec, R.sleepMoveMaxSec); if (t >= nextStir) { nextStir = t + Rnd(R.sleepMoveMinSec, R.sleepMoveMaxSec); if (book.Has("sleep.ear") && book.Has("sleep.tail")) return One(stirs++ % 2 == 0 ? "sleep.ear" : "sleep.tail", "sleep", t); }
                var z = Loop("sleep.loop", "sleep", t); double one = z.t1 - t; z.t1 = t + one * Math.Max(1, Math.Ceiling((nextStir - t) / one - .01)); return z;
            }
            peek = false; pose = P.Sit; Up(t); return One("sleep.exit", "move", t);
        }
        if (pose == P.Sit)
        {
            bool rush = false; if (trip != "") { var x = Trip(t); if (x != null) return x; rush = home; }   // 挪窝：一段接一段，坐回来才往下走。rush：半路被叫回来的，手也快一点落到键盘上
            if (chinTo > 0) return Chin(t); if (Doze && !sleepWant) Up(t);
            if (resting && forced.Count == 0) { resting = false; workWant = engaged && !leaving; }   // 歇完了，接着陪你
            if (R.feel.on && !rush && R.feel.patEveryMin > 0 && (nightSleep && !Night(t) && Cur != null && Cur.action == "sleep.exit" || workWant && t - engagedAt < 30 && 1 - Sleepy(t) < R.feel.patBelow) && Ago("idle.pat", t) >= R.feel.patEveryMin * 60 && book.Has("idle.pat")) { Did("idle.pat", t); return One("idle.pat", "move", t); }   // 拍拍脸提神（D-21）：早上刚醒，或者没精神时你开了 DeepSeek
            if (leaving)
            {
                if (mealCue) { mealCue = false; string a = Pick(R.mealIdle, t); if (a != "") return One(a, "move", t); }   // 饭点到了、她闲着：从 mealIdle 挑一条（G-18 肚子饿了）演完再起身
                Leave(t); return Meal.segs[0];
            }
            if (sleepWant)
            {
                if (DimDue(t)) return Go("idle.lamp.off", t);
                if (!yawned && !Doze && t - lastYawn > 60 && Fresh("idle.yawn", t)) { yawned = true; lastYawn = t; Did("idle.yawn", t); return One("idle.yawn", "insert", t); }
                if (R.feel.on && R.feel.napSitMin > 0 && !Doze && !Night(t) && book.Has("sleep.sit"))   // 白天先坐着睡着（D-18），再换个姿势躺下。饭点近了就一直坐着，不为几分钟躺下
                {
                    napStart = t; nightSleep = false; Say(t, "坐着睡着了"); double sec = R.feel.napSitMin * 60, meal = NextMealIn(t); if (meal < sec + R.napMealGuardMin * 60) sec = meal + 60; return Spin(One("sleep.sit", "doze", t), Laps("sleep.sit", sec));
                }
                pose = P.Curl; if (!Doze) napStart = t; nextStir = 0; nightSleep = Night(t); Say(t, nightSleep ? "睡觉" : "小睡"); return One("sleep.enter", "move", t);
            }
            if (workWant) { pose = P.Type; typeRun = 0; var x = One("work.enter", "move", t); return rush ? Fast(x) : x; }
            return LampDue(t) ? Go("idle.lamp", t) : Idle(t);
        }
        // 陪你用 DeepSeek。四种样子不靠头顶的光点也分得出：打字 = 手在键盘上敲；等回答 = 托着腮，抬头看看上面、敲敲手指；在看回答 = 手搁在键盘上、身子往小屏凑，眼睛一行行扫；你切走了 = 托腮看你那边
        if (!workWant)
        {
            if (pose == P.Think) return Unthink(t); pose = P.Sit; Timers(t);
            if (leaving && book.Has("work.finish")) { mealCue = false; return One("work.finish", "move", t); }   // 饭点这条路：写完这句（D-38）直接起身，不放 D-36
            return One("work.exit", "move", t);
        }
        if (!on)
        {
            if (t - lastOn < R.handsOnSec && pose == P.Type) return Loop("work.hold", "hold", t, lastOn + R.handsOnSec);   // 15 秒内切回来直接接着打
            if (pose == P.Type) { pose = P.Think; return One("work.tothink", "move", t); } return Loop("work.standby", "standby", t);
        }
        if (use == FishUse.Typing)
        {
            if (pose == P.Think) return Unthink(t);
            if (mealCue && pending.Count > 0) { mealCue = false; string a = Pick(R.mealBusy, t); if (a != "") return One(a, "move", t); }   // 饭点到了、你还在打字：从 mealBusy 挑一条（G-18 边敲边瞄拱门、摸肚子），演完接着打，等这句写完
            if (++typeRun > 4 + (int)(Rnd() * 6))   // 停一下想词：多半手搁着不动，有时从 feel.pause 里挑一条
            {
                typeRun = 0; string a = R.feel.on ? Pick(R.feel.pause, t, true, true) : ""; if (a is "" or "work.hold") return Loop("work.hold", "type", t, t + Rnd(.5, 1.3));
                Did(a, t); return One(a, "pause", t);   // 单独一种 kind：眼睛听片段的，不像 type 那样钉在小屏上
            }
            return One("work.type", "type", t);
        }
        if (use == FishUse.Waiting)
        {
            if (pose == P.Type) { pose = P.Think; ponder = 0; return One("work.tothink", "think", t); }
            int k = ponder++; if (k % 2 == 0) return Loop("work.think", "think", t, t + (k == 0 ? Rnd(1.2, 2.2) : Rnd(3, 6))); return One(k % 8 == 5 ? "work.think.tap" : "work.think.look", "think", t);   // 托着腮，隔几秒抬头看一眼；四次里有一次换成敲手指
        }
        if (pose == P.Think) return Unthink(t);
        if (answerDue) { answerDue = false; if (t - lastAnswer >= R.answerEverySec) { lastAnswer = t; Say(t, "回答出来了"); return One("work.answer", "move", t); } }   // 边写边想时别每停一下就演一次
        return Loop("work.read", "read", t);
    }
    /// <summary>托腮待着：D-05 进 → 现成的 D-29 三条轮着来 → D-05 出。pose 还是 Sit，动作名也不带 work.：小屏不亮、不冒三个点。</summary>
    FishSeg Chin(double t)
    {
        if (workWant) { chinTo = 0; return Unthink(t); }   // 你来打字：不先坐回去，手直接从腮边落到键盘上
        if (t > chinTo - 2 || Unchin) { chinTo = 0; return One("idle.chin.out", "move", t); }   // 剩不到 2 秒就不再起一段：两次淡化不叠在一起
        int k = chinN++; return k % 2 == 0 ? Loop("idle.chin", "chin", t, Math.Min(chinTo, t + Rnd(6, 14))) : One(k % 4 == 3 ? "idle.chin.tap" : "idle.chin.look", "chin", t);
    }
    bool Unchin => leaving || sleepWant || forced.Count > 0 || cue[(int)Q.Back] > 0; static readonly string[] ChinAll = { "idle.chin", "idle.chin.look", "idle.chin.tap", "idle.chin.out" };   // 该坐回去了；少一条就不托腮，不然会从托腮直接跳回坐垫
    double chinTo; int chinN, poked = -1;   // 托腮到几时（0 = 没在托）、托着的第几段；闷着时被点的是哪一段
    FishSeg Unthink(double t) { pose = P.Type; typeRun = 0; return One("work.unthink", "move", t); }
    void Up(double t) { lastWake = t; yawned = false; Say(t, "醒了"); Timers(t); }
    void Timers(double t) { nextSmall = t + Rnd(R.smallMinSec, R.smallMaxSec) * .5; nextBig = t + Rnd(R.bigMinSec, R.bigMaxSec); nextGlance = t + Rnd(R.glanceMinSec, R.glanceMaxSec); }
    FishSeg Idle(double t)
    {
        if (nextSmall == 0) Timers(t);
        if (forced.Count > 0) { string x = forced.Dequeue(); Did(x, t); return Slow(One(x, "insert", t)); }
        if (t >= nextSmall || t >= nextBig)
        {
            bool sleepy = Drowsy(t) || Sleepy(t) > .55f, big = t >= nextBig && !sleepy; if (t >= nextBig) nextBig = t + Rnd(R.bigMinSec, R.bigMaxSec); nextSmall = t + Rnd(R.smallMinSec, R.smallMaxSec) * Gap();
            string a = Pick(sleepy ? Pool(R.feel.drowsy, R.drowsy) : big ? Pool(R.feel.big, R.big) : Pool(R.feel.small, R.small), t); if (a == "idle.chin.in" && !Array.TrueForAll(ChinAll, book.Has)) a = ""; Did(a, t);
            if (a == "tail") { PatAt = t + .6; lastInsert = a; }
            else if (a == "idle.book") return Go(a, t);
            else if (Layer(a) is { } c) { lastInsert = a; var z = Loop("idle", "base", t, Math.Min(nextSmall, nextBig)); z.tail = a; z.hold = c.hold.Length == 2 ? (float)Rnd(R.tailHoldMinSec, R.tailHoldMaxSec) : 0; z.t1 = Math.Max(z.t1, t + TailLen(c, z.hold) + .05); return z; }   // 尾巴层（卷尾）：身子照常待机，尾巴叠在上面
            else if (a == "idle.chin.in") { lastInsert = a; var z = One(a, "move", t); chinTo = z.t1 + Rnd(R.feel.chinMinSec, R.feel.chinMaxSec); chinN = 0; return z; }
            else if (a != "") { lastInsert = a; if (a == "idle.yawn") lastYawn = t; return Slow(One(a, "insert", t)); }
        }
        return Loop("idle", "base", t, Math.Min(nextSmall, nextBig));
    }
    /// <summary>按权重从池子里挑一条（u：0–1 的随机数），只挑 actions.json 里有的，全没有返回 ""。排一顿饭的时间线用它：随机数从种子来，重启以后排回来一模一样。</summary>
    string Choose(FishPick[] pool, float u, Func<FishPick, float> weigh = null)   // weigh：不给就是条目上写的权重
    {
        weigh ??= p => p.weight; float sum = 0; string last = ""; foreach (var p in pool) if (weigh(p) > 0 && book.Has(p.action)) { sum += weigh(p); last = p.action; }
        float r = u * sum; foreach (var p in pool) if (weigh(p) > 0 && book.Has(p.action) && (r -= weigh(p)) <= 0) return p.action; return last;
    }
    string Pick(FishPick[] pool, double t, bool again = false, bool must = false)   // again：可以和上一条一样（事件池：隔多久由 repeatMin 管）；must：repeatMin 也不管
    {
        float sum = 0; bool Ok(FishPick p) => p.weight > 0 && (p.action != "idle.book" || BookOk(t)) && (again || p.action != lastInsert) && (must || Fresh(p.action, t)) && Ago(p.action, t) >= p.everyMin * 60 && !(p.action == "idle.yawn" && t - lastYawn < 60) && t - mealEndAt >= p.afterMealMin * 60 && t - lastWake >= p.afterWakeMin * 60 && (p.afterWorkMin <= 0 || t - engagedAt >= p.afterWorkMin * 60) && (p.action == "tail" || book.Has(p.action));
        foreach (var p in pool) if (Ok(p)) sum += Weight(p, t); if (sum <= 0) return "";   // 没有能挑的（空池子、片段都不在）不动随机数：关掉新动作时，饭的种子和接入前一样
        float r = Rnd() * sum; foreach (var p in pool) if (Ok(p) && (r -= Weight(p, t)) <= 0) return p.action; return "";
    }
    /// <summary>你点了她一下（页面点击或辉叶给的交互点）。40 条里没有「拍一下」「摸头」的专门片段，用看你、小开心、拍尾顶上；不打断正在做的事。</summary>
    public void Poke(double now)
    {
        if (now - lastPoke < R.pokeCooldownSec || Cur == null) return; lastPoke = now; FlickAt = now; pokes++; Say(now, "被点了一下"); Cheer(R.feel.pokeMood);
        if (pose == P.Curl && Meal == null || Doze || Cur.action == "cook.sleep") return;   // 睡着：只抖一下耳鳍
        if (Meal != null || engaged || Cur.kind == "chin" || trip != "") { var c = Cur.clip == "" ? null : book.Clip(Cur.clip); double from = c != null && c.wink ? Math.Max(now, Cur.t1) : now; GlanceFrom = from + .15; GlanceTo = from + 2.2; return; }   // 手上有事：抬眼看看你。正睁一只眼偷看时，等她看完
        bool mope = Cur.action == "idle.mope"; if (Cur.kind != "base" && !(mope && poked != Cur.serial)) return; if (mope) poked = Cur.serial;   // 闷着时被点：早点收尾再理你；同一段里再点只弹耳鳍
        string a = R.feel.on ? Fire(R.feel.poke, now, "理你一下") : ""; if (a == "") forced.Enqueue(a = pokes % 2 == 1 ? "idle.joy" : "idle.look"); if (a == "idle.joy" && !mope) PatAt = now + 2.4;
    }

    /// <summary>一截走路（走位 id 的第 a 帧到第 b 帧）。</summary>
    FishSeg Stride(string id, FishPlace pl, double t, int a, int b, float fade = .12f, string gait = "") { var x = new FishSeg { serial = ++serial, action = "walk", walk = id, kind = "walk", place = pl, t0 = t, from = a, to = b, fade = fade, gait = gait }; x.t1 = t + (x.to - x.from) / 30.0; return x; }

    // ---------------- 一顿饭 ----------------
    void Leave(double t)
    {
        var p = pending[0]; pending.RemoveAt(0); Eat(p.key); leaving = waiting = mealCue = false; forced.Clear(); Meal = Build(t, p.key, (uint)(Rnd() * 16777215) + 1, Packed(t));
        Say(t, $"{Name(p.key)}：写纸条出门（比饭点晚 {(t - p.at) / 60:F1} 分钟），{Date(Meal.end):HH:mm} 回来");
    }
    void Done(double t) { Say(t, Name(Meal.key) + "：吃完回到书桌"); bool rubbed = Meal.segs.Exists(x => x.action == "eat.full"); Meal = null; mealEndAt = t; Cheer(R.feel.mealMood); pose = P.Sit; Timers(t); if (!R.feel.on || engaged || on || rubbed || Fire(R.feel.full, t, "吃饱了", true) == "") forced.Enqueue("idle.look"); }   // rubbed：在厨房歇着揉过肚子了，回来不再揉一遍
    /// <summary>把一整顿饭排成时间线。只和出门时刻、种子、规则、出门时的四个数（mood）有关，所以重启后能一模一样地排回来。</summary>
    public FishMeal Build(double start, int key, uint seed, FishMood? mood = null)
    {
        var m = new FishMeal { key = key, seed = seed, start = start, mood = mood }; bool felt = mood != null && R.feel.on && R.feel.cookWait.Length > 0; double t = start; uint s = seed; bool cut = false; float U(float a, float b) => a + (b - a) * Rnd(ref s);
        const double Lap = .2;   // 换片段时，下一段提前 6 帧淡入：两头都是停住的姿势，接在一起就是走走停停。上一段淡出时接着往前放（FishSeg.Past）。各片段最后 6 帧里道具、坐垫、饭都不动，所以早切不会跳；等饭循环的前后不提前，K-31 的 F0 仍然是倒计时到 0；放纸条（D-41）收尾时手还在快速放下来、没停住，也不提前
        FishSeg Put(FishSeg x)
        {
            if (cut) { x.snap = true; cut = false; } bool spoon = x.kind == "spoon" || m.segs.Count > 0 && m.segs[^1].kind == "spoon"; if (spoon) x.fade = 0;   // 拿着勺插的那几条：首尾和停着的那一帧一模一样，勺子又不参与淡化，所以不提前、不淡入，手和勺才不会错开
            if (m.segs.Count > 0 && m.segs[^1] is var q && !spoon && !x.snap && !x.loop && !q.loop && x.clip != q.clip && q.action != "desk.write" && q.t1 - q.t0 >= 1) { q.t1 -= Lap; x.t0 -= Lap; x.t1 -= Lap; x.fade = Mathf.Max(x.fade, (float)Lap); }
            m.segs.Add(x); t = x.t1; return x;
        }
        FishSeg Add(string action, FishPlace pl, string kind, float from = -1, float to = -1) => Put(One(action, kind, t, from, to, pl));
        void Walk(string id, FishPlace pl, string gait = "", string mid = "")   // 走位表里剪掉的（画面外的）几段不演，剪过的地方直接接上。mid：半路停着不动的那一截（FishWalk.pause）换成演这一条，根钉在停步点
        {
            var w = book.Walk(id) ?? throw new InvalidOperationException("没有走位 " + id);
            FishSeg Part(int a, int b) => Put(Stride(id, pl, t, a, b, .12f, gait));
            for (int i = 0; i < w.keep.Length; i += 2)
            {
                int a = w.keep[i], b = w.keep[i + 1]; if (mid != "" && w.pause.Length == 2 && a < w.pause[0] && b > w.pause[1])
                {
                    var x = Part(a, w.pause[0]); x.lookA = x.to; x.lookB = x.to - 30; x = Add(mid, pl, "leave"); x.pinned = true; x.pin = w.Root(w.pause[0]); x = Part(w.pause[1], b); x.lookA = mid == "door.wave" ? 9999 : x.from; x.lookB = x.lookA + 30;   // 插的这条头尾都朝正前：先花 1 秒把回头收掉，不然头会甩。看完木牌再慢慢回头；挥过手就不再回头了
                }
                else Part(a, b); cut = b < w.last;
            }
        }
        void Gap() { m.segs.Add(new FishSeg { serial = ++serial, action = "gap", kind = "gap", place = FishPlace.Gap, t0 = t, t1 = t + R.stairsSec }); t += R.stairsSec; cut = true; }
        const FishPlace D = FishPlace.Desk, K = FishPlace.Kitchen; int meal = ((key % 4) + 4) % 4;
        bool Fit(FishPick p, double part, int used, string was) => (p.meals.Length == 0 || Array.IndexOf(p.meals, meal) >= 0) && part >= p.fromPart && (p.toPart <= 0 || part <= p.toPart) && (p.perMeal <= 0 || used < p.perMeal) && !(p.action == was && book.Action(p.action).clips.Length < 2);
        uint s2 = seed ^ 0x9E3779B9u; if (s2 == 0) s2 = 1;   // 站着等挑哪条用另一路随机数：原来那一路（等饭快慢、插哪条、几口、停多久）一个数都不变
        void Stand(FishPick[] pool)   // 站着等：接在 Stand_N 收尾的那段后面，从池子里挑一条（G-25 站着待机、G-15 站着伸懒腰）。这些片段没有根位移，根钉在上一段收尾的地方
        {
            var prev = m.segs[^1]; var pc = book.Clip(prev.clip); string a = Choose(pool, Rnd(ref s2)); if (a == "" || pc == null) return; var x = Add(a, prev.place, prev.kind); x.pinned = true; x.pin = pc.Root(prev.to);
        }
        // 出门、回家（第三批 E1）：走到拱门前停一下，朝你挥挥手，或者看看木牌；没精神时出门困着走，吃完回来饱着走。二选一用第三路随机数，别的那两路一个数都不变
        var f = R.feel; bool fed = mood != null && f.on; var her = mood.GetValueOrDefault(); bool tired = fed && her.energy < f.walkSleepyBelow; uint s3 = seed * 2654435761u ^ 0x5BD1E995u; if (s3 == 0) s3 = 1; string Got(bool ok, string a) => ok && book.Has(a) ? a : "";
        string door = Got(fed && f.doorWave > 0, Rnd(ref s3) < (tired ? f.doorWaveTired : f.doorWave) ? "door.wave" : "door.sign"), plump = Got(fed && f.walkFull > 0, "walk.full");
        Add("desk.rise", D, "leave"); Stand(R.deskStand); var pn = Add("desk.write", D, "leave"); m.noteUp = pn.t0 + At(pn, "Show", 182); Walk("DeskOut", D, Got(tired, "walk.sleepy"), door); Gap();
        m.kitchenIn = t; Walk("W01", K); Add("cook.open", K, "cook"); Walk("W02", K); if (felt && Rnd(ref s2) < R.feel.lookUp && book.Has("cook.lookup")) Add("cook.lookup", K, "cook"); Add("cook.rice", K, "cook"); Walk("W03", K); Add("cook.close", K, "cook"); Walk("W04", K);
        var b = Add("cook.start", K, "cook"); m.cookStart = b.t0 + At(b, "Start", 65); m.cookEnd = m.cookStart + R.cookMin * 60; Stand(R.kitchenStand); Add("cook.lean", K, "wait");
        // 等饭：主循环 cook.wait 整条整圈地放，首尾接得上（接缝那一刻是停住的），所以每一圈换一个快慢，不像节拍器。actions.json 里写了 cook.wait.extra（打盹、瞄一眼倒计时）时，每 1–3 分钟插一条。总长凑不成整圈的零头靠整体快慢抹平。
        // 有 K-31（cook.ready）：放到倒计时到 0（cookEnd）正好停住，接 K-31 饭好了，再接 K-17_LeanOut；没有就照接入前，放到 cookEnd + 1.2 秒（慢半拍）才接 K-17_LeanOut
        double left = m.cookEnd + (book.Has("cook.ready") ? 0 : 1.2) - t, sum = 0; float pace = 1; var plan = new List<(string action, int which, float pace, int turns)>(); double Len(string a, int which, int n = 1) { var x = One(a, "", 0, -1, -1, K, which); serial--; return n > 1 ? Spin(x, n).t1 : x.t1; } double main = Len("cook.wait", 0);
        if (felt) Busy(mood.Value);
        else if (book.Has("cook.wait.extra")) for (int k = (int)(U(0, 1) * 7); ; k++) { double gap = U(R.waitExtraMinSec, R.waitExtraMaxSec), more = Len("cook.wait.extra", k); if (sum + gap + main + more > left - main) break; Turns(gap); plan.Add(("cook.wait.extra", k, 1, 1)); sum += more; }
        Turns(left - sum); void Turns(double sec) { double end = sum + sec; do { float was = pace; pace = U(R.waitSlow, R.waitFast); if (Math.Abs(pace / was - 1) < .06f) pace = was < (R.waitSlow + R.waitFast) / 2 ? pace + .12f : pace - .12f; plan.Add(("cook.wait", 0, pace, 1)); sum += main / pace; } while (end - sum > main / 2); }
        // 有自己的状态时：每 cookMinSec–MaxSec 秒从 cookWait 里挑一条，倾向按出门时的四个数算。靠着睡（K-20）和喷汽吓一跳（K-22）不进池子，先定好开煮以后第几秒，到了就插
        void Busy(FishMood her)
        {
            var f = R.feel; double cook = m.cookEnd - m.cookStart, lead = t - m.cookStart; double U2(double a, double b) => a + (b - a) * Rnd(ref s2); var due = new List<(double at, string action)>(); var used = new Dictionary<string, int>(); string was = ""; double first = Math.Max(240, .3 * cook), calm = 0;   // calm：sum 走到这里以前不睡。刚被汽吓到、刚敲过锅，隔满 3 分钟才睡得着（多留 10 秒：等的圈数取整、抹零头会差几秒）
            double nap = (key & 1) == 1 && her.energy < f.cookNapBelow && cook >= 1200 && Rnd(ref s2) < f.cookNap ? U2(Math.Max(600, first + 240), cook - 440) : 0; m.point = U2(.2, .8) * cook;   // 只有午饭、夜宵；煮满十分钟才睡
            due.Add((U2(first, nap > 0 ? nap - 190 : .55 * cook), "cook.startle")); if (nap > 0) due.Add((nap, "cook.sleep")); else if (Rnd(ref s2) < .5f) due.Add((U2(.7, .9) * cook, "cook.startle")); due.RemoveAll(x => !book.Has(x.action));   // 要睡的那顿只在睡以前喷一次
            for (int d = 0, k = (int)(Rnd(ref s2) * 2); ;)
            {
                double gap = U(f.cookMinSec, f.cookMaxSec); string a; int which = 0, n = 1; double at = d < due.Count ? Math.Max(due[d].at - lead, due[d].action == "cook.sleep" ? calm : 0) : 1e9; bool now = at <= sum + gap;
                if (now) { a = due[d++].action; gap = Math.Max(30, at - sum); }
                else { double part = (lead + sum + gap) / cook; a = Choose(f.cookWait, Rnd(ref s2), p => Fit(p, part, used.GetValueOrDefault(p.action), was) ? Lean(p, her) : 0); if (a == "cook.wait.extra") which = k++; if (a == "cook.sway") n = 1 + (int)(Rnd(ref s2) * 2); }
                double more = a == "" ? 0 : Len(a, which, n); if (!now && sum + gap + main + more > left - main) break; Turns(gap); if (a == "") continue;
                if (a == "cook.sleep") more = Len(a, 0, n = Laps(a, Math.Min(U2(71, 371), cook - 66 - lead - sum)));   // 停一到六分钟，饭好前一分钟已经醒了（多留 6 秒：下面抹零头时会差几秒）
                plan.Add((a, which, 1, n)); sum += more; used[a] = used.GetValueOrDefault(a) + 1; was = a; if (a is "cook.startle" or "cook.knock") calm = sum + 190;
            }
        }
        foreach (var (a, which, k, laps) in plan) { var x = One(a, "wait", t, -1, -1, K, which); x.loop = laps < 2; x.speed *= k * (float)(sum / left); x.t1 = t + (x.to - x.from) / 30.0 / x.speed; if (laps > 1) Spin(x, laps); Put(x); }
        if (book.Has("cook.ready")) Add("cook.ready", K, "serve");   // K-31 饭好了：F0 = cookEnd。液晶屏闪三下（FishLcd mode 2）、排气阀喷一团（FishFx ready）都从 cookEnd 算，所以帧和时刻自然对上；F9 竖耳的两侧一弹、F70 拍尾由 FishActor 按片段事件加
        Add("cook.up", K, "serve"); Walk("W05", K); m.serve = Add("cook.steam", K, "serve").t0; Walk("W06", K); Add("cook.bowl", K, "serve"); Walk("W07", K);
        Add("cook.serve", K, "serve"); Walk("W08a", K); Add("cook.close", K, "serve"); Walk("W08b", K); Add("eat.sit", K, "eat"); m.eatStart = t;
        // 吃：10–14 口，每口平均隔 20–25 秒；两口之间嚼一会儿，再看看屏、看看你、拍拍尾、晃一晃
        int n = m.bites = R.bitesMin + Math.Min((int)(U(0, 1) * (R.bitesMax - R.bitesMin + 1)), R.bitesMax - R.bitesMin); float gaps = Math.Max(1, n - 1), hi = Math.Min(R.biteEveryMaxSec, (R.eatMaxMin * 60 - 8) / gaps), lo = Math.Min(hi, Math.Max(R.biteEveryMinSec, (R.eatMinMin * 60 - 8) / gaps)), pause = U(lo, hi) - 163 / 30f;
        var vary = new float[n]; float mean = 0; for (int i = 0; i < n - 1; i++) mean += vary[i] = U(.9f, 1.1f); mean /= gaps;   // 每次停顿长短差一成；先归一，平均间隔才不会被随机数带出 20–25 秒
        float Low(int k) => Mathf.Clamp01((1 - FishMeal.After(k - 1, n)) / .8f);
        // 有自己的状态时再插几条（第三批 G 组）。哪一口后面插、插哪条、停几圈全用 s2，而且都排在等饭后面抽，等饭那段不受影响；心情、精神看出门那一刻的。两口之间插的从停顿里扣，每一口的时刻都不变；刮碗底、吃完那条、回头看锅会让这顿长几秒到四十来秒
        var slip = new string[n]; if (fed) Between();
        void Between()
        {
            int k = 0, c = 0; if (f.eatHot > 0 && book.Has("eat.hot") && (meal == 0 || Rnd(ref s2) < f.eatHot)) { k = meal == 0 ? 1 : 1 + (int)(Rnd(ref s2) * 2); if (k < n) slip[k] = "eat.hot"; c = 1; }   // 烫着了：早饭第一口必演，别的顿看运气，在前两口里
            var used = new Dictionary<string, int>(); string was = ""; for (; f.eatGap.Length > 0; c++)
            {
                int next = k + 3 + (int)(Rnd(ref s2) * 3); if (c < 2) next = Math.Min(next, n - 2); if (next < k + 3 || next > n - 2) break; k = next;   // 每 3–5 口一条，一顿至少两条；最后一口前面不插：后面紧跟着刮碗底
                string a = Choose(f.eatGap, Rnd(ref s2), p => Fit(p, (double)k / n, used.GetValueOrDefault(p.action), was) ? Lean(p, her) : 0); if (a == "") continue; slip[k] = was = a; used[a] = used.GetValueOrDefault(a) + 1;
            }
        }
        // 这段停顿切成「嚼完第一拍（加几拍）+ 插的那条 + 剩下几拍」，总长不变，小节拍让出一个；剩下不到 2 秒就不插。让出的先挑和插的同类的（抱勺晃 → 晃晃，瞅碗 → 看着碗），挨着演像一件事做两遍
        // 烫着了不等嚼完：这一口照片段自己的嚼法咽下去（F183），F194 直接接上，小节拍全放到后面，晃晃排最后；饭已经咽了，后面不再嚼
        void Slip(FishSeg h, string a)
        {
            bool hot = a == "eat.hot"; double till = h.t1, left = till - h.t0 - (hot ? 0 : FishSeg.ChewSec) - Len(a, 0); if (left < 2) { Put(h); return; }
            string b = h.beats.Substring(1); int same = b.IndexOf(a switch { "eat.peek" => 'r', "eat.sway" or "eat.hot" => 's', _ => ' ' }); if (same >= 0) b = b.Remove(same, 1) + b[same];
            int all = Math.Min(hot ? b.Length : Math.Max(b.Length - 1, 0), (int)(left / 2)), first = (int)(Rnd(ref s2) * all); float low = h.mix1;
            if (hot) { first = 0; serial--; m.segs[^1].note = "gulp"; }   // 嚼的那段不要了，段号退回去
            else { h.beats = "c" + b[..first]; h.t1 = h.t0 + FishSeg.ChewSec + (all > 0 ? left / all * first : 0); h.mix1 = h.mix0; Put(h); }
            Add(a, K, "spoon"); var r = One("eat.bite", "chew", t, 194, 194, K); r.t1 = till; r.mix0 = h.mix0; r.mix1 = low; r.beats = b[first..all]; Put(r);
        }
        Add("eat.bite", K, "eat", 0, 31); for (int k = 1; k <= n; k++)
        {
            var x = Add("eat.bite", K, "eat", 31, 194); x.mix0 = x.mix1 = Low(k); if (k == n) break;
            var h = One("eat.bite", "chew", t, 194, 194, K); h.t1 = t + Math.Max(1, pause * vary[k - 1] / mean); h.mix0 = Low(k); h.mix1 = Low(k + 1); h.beats = "c"; var bag = "lypsr".ToCharArray(); int beats = Mathf.Clamp(Mathf.RoundToInt((float)(h.t1 - t - FishSeg.ChewSec) / 3.6f), 0, bag.Length);
            for (int i = 0; i < beats; i++) { int j = i + Math.Min((int)(U(0, 1) * (bag.Length - i)), bag.Length - i - 1); (bag[i], bag[j]) = (bag[j], bag[i]); h.beats += bag[i]; } if (slip[k] == null) Put(h); else Slip(h, slip[k]);
        }
        if (fed && f.eatScrape > 0 && book.Has("eat.scrape") && Rnd(ref s2) < f.eatScrape) Add("eat.scrape", K, "spoon");
        var end = Add("eat.bite", K, "eat", 194, 242); end.mix0 = end.mix1 = Low(n);
        if (fed && f.eatFull.Length > 0 && Choose(f.eatFull, Rnd(ref s2), p => Fit(p, 1, 0, "") ? Lean(p, her) : 0) is var full && full != "") { var x = One(full, "eat", t, -1, -1, K); if (book.Clip(x.clip).stay.Length == 2) Spin(x, Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(8, 2, her.energy) + 2 * Rnd(ref s2) - 1), 2, 8)); Put(x); }   // 吃撑了歇着：2–8 圈，越没精神歇得越久
        Add("eat.rise", K, "eat"); if (fed && f.eatBack > 0 && book.Has("eat.back") && Rnd(ref s2) < f.eatBack) Add("eat.back", K, "eat"); Walk("W09", K); Add("eat.leave", K, "eat"); m.kitchenOut = t; Gap();
        Walk("DeskIn", D, plump); var pk = Add("desk.pocket", D, "home"); m.noteGone = pk.t0 + At(pk, "Hide", 109); Walk("DeskSeat", D, plump); Add("desk.sit", D, "home");
        m.end = t; return m;
    }
    /// <summary>纸条立在桌上时，视角往右最多到 +3°（再往右她和纸条会被屏幕左边切掉）。返回要收回来多少（0 = 不管，1 = 收到 3°）：立起来之前 8 秒开始慢慢带，收走以后 8 秒慢慢还。只和时刻有关，开页、调钟都不跳。</summary>
    public float PaperHold(double t) { const double Ease = 8; if (Meal == null) return 0; float S(double x) => Mathf.SmoothStep(0, 1, (float)x); return S((t - Meal.noteUp + Ease) / Ease) * (1 - S((t - Meal.noteGone) / Ease)); }
    double At(FishSeg s, string ev, int fallback) { var c = book.Clip(s.clip); if (c != null) foreach (var e in c.events) if (e.name == ev) return (e.frame - s.from) / 30.0 / s.speed; return (fallback - s.from) / 30.0 / s.speed; }

    // ---------------- 冷启动、断档、调时间 ----------------
    [Serializable] public sealed partial class Save { public double last, awake, boot; public int[] eaten = { }, waiting = { }; public bool inMeal; public int key; public uint seed; public double start; public float cook, eatMin, eatMax, everyMin, everyMax; public int bitesMin, bitesMax; }
    Save loaded;
    /// <summary>上次退出前的状态（FishLife 从磁盘读）。只有时刻、吃过哪几顿、正等着去吃哪顿，没有任何窗口信息。</summary>
    public void Restore(Save s) => loaded = s;
    static double Zero(double x) => double.IsNaN(x) ? 0 : x;
    public Save Keep() { var w = new int[pending.Count]; for (int i = 0; i < w.Length; i++) w[i] = pending[i].key; return Note(new Save { last = last, awake = Zero(lastAwake), boot = Zero(lastBoot), eaten = eaten.ToArray(), waiting = w, inMeal = Meal != null, key = Meal?.key ?? 0, seed = Meal?.seed ?? 0, start = Meal?.start ?? 0, cook = R.cookMin, eatMin = R.eatMinMin, eatMax = R.eatMaxMin, everyMin = R.biteEveryMinSec, everyMax = R.biteEveryMaxSec, bitesMin = R.bitesMin, bitesMax = R.bitesMax }); }
    /// <summary>用存档时的规则把那顿饭排回来（中途改过设置也和当时一样）。</summary>
    FishMeal Rebuild(Save s)
    {
        var keep = R; R = R.Copy(); R.cookMin = s.cook; R.eatMinMin = s.eatMin; R.eatMaxMin = s.eatMax; if (s.bitesMax > 0) { R.biteEveryMinSec = s.everyMin; R.biteEveryMaxSec = s.everyMax; R.bitesMin = s.bitesMin; R.bitesMax = s.bitesMax; }
        try { return Build(s.start, s.key, s.seed, s.left ? s.leave : (FishMood?)null); } finally { R = keep; }
    }
    void Start(double now)
    {
        lastInput = now - idle; var s = loaded; if (s == null || s.last < now - 40 * Day) { Say(now, "启动（没有上次记录）"); last = scan = now; Settle(now, !Night(now)); return; }
        double wall = now - s.last, real = lastBoot - s.boot;   // 存档以后墙上时钟走了多少、真的过了多少
        // same：同一次开机。重启过的话，开机时长从零数起，墙上时钟至少会比「两次开机时长之差」多走 s.boot 秒；差得比这少，就是没重启、有人在退出期间调了时钟（d 秒）。ran：而且电脑一直醒着
        bool same = s.boot > 0 && real >= 0 && wall - real < s.boot - 5, ran = same && real - (lastAwake - s.awake) < R.gapSec; double d = same ? wall - real : Math.Min(wall, 0); if (Math.Abs(d) < 2) d = 0;
        foreach (int k in s.eaten) if (!eaten.Contains(k)) eaten.Add(k); if (s.inMeal) { s.start += d; Meal = Rebuild(s); } foreach (int k in s.waiting) if (!eaten.Contains(k)) pending.Add((k, MealAt(k))); Recall(s, d);
        Say(now, $"启动（上次 {Date(s.last):MM-dd HH:mm:ss}）"); if (d != 0) { Say(now, $"退出期间时钟{(d < 0 ? "往回" : "往前")}调过 {Math.Abs(d) / 60:F0} 分钟，吃过的照样算"); Remap(now, d); }
        double from = Math.Min(Math.Min(s.last, s.last + d), now);   // 往前调过去的那一截里的饭点也要看
        if (now - from > R.gapSec) { Away(from, now, ran, ran ? "辉叶关了一阵" : "电脑关着或睡了"); return; } last = scan = now; Settle(now, false);
    }
    /// <summary>时钟一下调了半天以上（多半是日期错了又改对）。往回：未来的「吃过」作废，到时候照吃。往前：刚吃过的（半天以内）算到新日期的同一顿头上，同一个中午不吃两次。</summary>
    void Remap(double now, double d)
    {
        if (d < -Day / 2) eaten.RemoveAll(k => MealAt(k) > now); if (d <= Day / 2) return;
        int days = (int)Math.Round(d / Day) * 4; foreach (int k in eaten.ToArray()) { double ago = now - d - MealAt(k); if (ago >= 0 && ago < Day / 2 && !eaten.Contains(k + days)) Eat(k + days); }
    }
    /// <summary>超过 60 秒没推进：两个页面都关着、辉叶退出过，或电脑睡了、关了。两种关法一条规则：电脑醒着（running）→ 饭照钟点吃；电脑没醒着 → 跨过的饭点算吃过。
    /// 已经出门的那顿、正等着去吃的那顿，一律按时钟接着走。跨过凌晨 4 点又不在吃饭，就从睡着醒来（当天第一次）。</summary>
    void Away(double from, double now, bool running, string what)
    {
        if (Meal != null && now >= Meal.end) Done(Meal.end); double busy = Math.Max(from, mealEndAt); int n = 0; var due = new List<(int key, double at, bool go)>();
        foreach (var p in pending) due.Add((p.key, p.at, true)); pending.Clear();
        for (int k = (int)Math.Floor(from / Day) * 4; k < (int)Math.Floor(now / Day) * 4 + 4; k++) { double t = MealAt(k); if (t > from && t <= now && !eaten.Contains(k) && !due.Exists(x => x.key == k)) due.Add((k, t, running)); }
        due.Sort((a, b) => a.at.CompareTo(b.at)); foreach (var (k, at, go) in due)
        {
            if (!go) { Eat(k); n++; continue; }
            if (Meal != null) { pending.Add((k, at)); Say(at, Name(k) + "：饭点到，先把手上这顿吃完"); continue; }
            Eat(k); double go_ = Math.Max(at, busy); var m = Build(go_, k, (uint)(k * 7919 + 13), Packed(go_)); busy = m.end; Say(m.start, $"{Name(k)}：按钟点去吃，{Date(m.end):HH:mm} 吃完"); if (now < m.end) Meal = m; else mealEndAt = m.end;
        }
        if (n > 0) what += $"，跨过 {n} 个饭点，算吃过"; engaged = parked = leaving = waiting = answerDue = mealCue = false; onSince = -1; lastOn = -1e9; forced.Clear(); Lapse(now - from); Say(now, what + $"（{(now - from) / 60:F0} 分钟）"); last = scan = now;
        Settle(now, Meal == null && !Night(now) && Math.Floor((from - 4 * 3600) / Day) != Math.Floor((now - 4 * 3600) / Day));
    }
    /// <summary>不补放错过的过渡，直接摆到这个时刻该在的稳态。morning：当天第一次，从睡着醒来开始。</summary>
    void Settle(double now, bool morning)
    {
        Cur = null; yawned = peek = home = ringOut = false; trip = ""; if (lamp == L.Down) lamp = lampWas = L.Table; stride = -1e9; chinTo = 0; hereAt = now; Timers(now);
        if (Meal != null) { int at = Meal.At(now); for (int i = at; i < Meal.segs.Count; i++) Meal.segs[i].serial = ++serial; Cur = Meal.segs[at]; Cur.snap = true; pose = P.Sit; Say(now, "直接就位：" + Cur); return; }
        bool curl = morning || Night(now) && (pose == P.Curl || !StayUp(now)); pose = curl ? P.Curl : P.Sit; nightSleep = curl; napStart = now; nextStir = 0; yawnIn = NextYawn(now); sleepWant = curl && !morning; lastWake = curl ? lastWake : now;
        Cur = curl ? Loop("sleep.loop", "sleep", now - Rnd(0, 5), now + (morning ? 2.5 : 6)) : Loop("idle", "base", now - Rnd(0, 5), Math.Min(nextSmall, nextBig)); Cur.snap = true; Say(now, "直接就位：" + (morning ? "睡着，马上醒" : Cur.ToString()));
    }
    /// <summary>有人调了时钟（对时、改时区、改日期）：她记着的时刻全部跟着挪，演到一半的接着演。往前跳时 scan 留在原处，跳过的饭点下一步就看得到。</summary>
    void Shift(double d, double now)
    {
        Say(now, $"系统时间{(d < 0 ? "往回" : "往前")}调了 {Math.Abs(d) / 60:F1} 分钟"); Shifted += d; if (Cur != null && (Meal == null || !Meal.segs.Contains(Cur))) { Cur.t0 += d; Cur.t1 += d; }
        if (Meal != null) { foreach (var s in Meal.segs) { s.t0 += d; s.t1 += d; } var m = Meal; m.start += d; m.end += d; m.noteUp += d; m.noteGone += d; m.kitchenIn += d; m.cookStart += d; m.cookEnd += d; m.serve += d; m.eatStart += d; m.kitchenOut += d; }
        last += d; if (d < 0) scan = last; Remap(now, d); lastOn += d; lastEngaged += d; engagedAt += d; if (onSince >= 0) onSince += d; lastAnswer += d; waitFrom += d; mealEndAt += d; napStart += d; lastWake += d; lastInput += d; nextSmall += d; nextBig += d; nextGlance += d; if (nextStir > 0) nextStir += d; if (chinTo > 0) chinTo += d; if (hoursAt >= 0) hoursAt += d; lastYawn += d; lastPoke += d; PatAt += d; GlanceFrom += d; GlanceTo += d; FlickAt += d; stride += d; lampAt += d; Moved(d);
    }
    void Say(double t, string s) => Log?.Invoke(t, s);
    /// <summary>调试、日志用的一行状态（不含任何窗口信息）。</summary>
    public string Describe(double t) => $"{Date(t):MM-dd HH:mm:ss} {Cur} 困 {Sleepy(t):F2}{(engaged ? " 陪你" : "")}{(pending.Count > 0 ? " 等着去吃" : "")}";
    public bool Engaged => engaged && !resting; public bool Asleep => Meal == null && pose == P.Curl && Cur != null && Cur.kind == "sleep"; public FishUse Use => use; public bool On => on; public bool AwayGlance => engaged && !on; public int EatenCount => eaten.Count;
    public bool NoteUp(double t) => Meal != null && t >= Meal.noteUp && t < Meal.noteGone;
}
