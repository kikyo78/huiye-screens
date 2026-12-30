using System;
using UnityEngine;

/// <summary>离开坐垫的三件事（第三批 E2）：傍晚拍亮台灯、睡前拍暗、去电脑另一头看本子。规则见 05_动作/B2_书桌情绪厨房/挪窝_定了.md。</summary>
public sealed partial class FishBrain
{
    // ---------------- 走这一趟 ----------------
    string trip = ""; int step; bool home, patted, ringOut; double stride = -1e9;   // trip：去干什么（动作名，空 = 没离开）；home：半路被叫回来了，后面都快 1.3 倍；patted：灯拍到了；ringOut：从看本子的圈里出来，下一段从圈尾接；stride：走路那几秒（带后面 5 秒）到几时
    /// <summary>离开坐垫了：坐垫弹回来。起身、坐下那两条自己带坐垫轨。</summary>
    public bool Out => trip != "" && Cur.action is not ("desk.rise" or "desk.sit"); public bool Tripping => trip != "";
    /// <summary>画面该不该升到 30 帧。</summary>
    public bool Busy(double t) => Meal != null ? Meal.Busy(t) : t < stride;
    bool CanGo(double t) => R.feel.on && Meal == null && pose == P.Sit && !Doze && !engaged && t - lastEngaged >= 180 && pending.Count == 0 && forced.Count == 0 && NextMealIn(t) >= 480 && book.Has("desk.rise") && book.Has("desk.sit");
    bool Cued() { foreach (float x in cue) if (x > 0) return true; return false; }
    bool LampDue(double t) => R.feel.tripLamp > 0 && Dusk(t) && Cur.kind == "base" && t - Cur.t0 >= R.feel.settleSec && Ago("idle.lamp", t) > 7200 && book.Has("idle.lamp") && CanGo(t) && !Cued();
    // 睡前拍暗：过了就寝，或离就寝一个半小时以内、中间没有饭了（夜宵前打盹不算睡前，不然吃完真要睡时今天已经拍过）
    bool DimDue(double t) => R.feel.tripLampOff > 0 && lampSeen && table >= .5f && (Night(t) || Day - SinceBed(t) <= 5400 && NextMealIn(t) > Day - SinceBed(t) + R.stayUpMin * 60) && Ago("idle.lamp.off", t) > Day / 2 && book.Has("idle.lamp.off") && CanGo(t);
    // 看本子：精神和「困着走出门」用同一条线（walkSleepyBelow）；前后都隔开——离下一顿半小时以上，傍晚拍灯前半小时、拍完半小时不去，免得刚坐下又起身
    bool BookOk(double t) => R.feel.tripBook > 0 && book.Walk("BookOut") != null && book.Walk("BookIn") != null && CanGo(t) && !Cued() && !Night(t) && Ago("idle.lamp", t) > 1800 && Day - SinceBed(t) >= 600 && !Drowsy(t) && Sleepy(t) <= .55f && 1 - Sleepy(t) >= R.feel.walkSleepyBelow && NextMealIn(t) >= 1800 && !(R.feel.tripLamp > 0 && Tod(t) / 3600 is >= DuskFrom - .5 and < DuskFrom);
    FishSeg Go(string what, double t) { trip = what; step = 0; home = patted = false; Did(what, t); Say(t, what switch { "idle.lamp" => "去拍亮台灯", "idle.lamp.off" => "睡前去拍暗台灯", _ => "去看本子" }); return Trip(t); }
    /// <summary>下一段；坐回来了返回 null。</summary>
    FishSeg Trip(double t)
    {
        Pat(Cur, t); if (ringOut) { ringOut = false; var o = One(trip, "trip", t, book.Clip(Cur.clip).stay[1]); o.fade = .2f; return Fast(o); }
        string plan = trip == "idle.book" ? "起去看回坐" : "起拍坐"; if (step >= plan.Length) { trip = ""; nextSmall = Math.Max(nextSmall, t + 20); nextBig = Math.Max(nextBig, t + 20); return null; } char k = plan[step++];
        if (home && k is '去' or '拍') { k = '坐'; step = plan.Length; } else if (home && k == '看') { k = '回'; step++; }   // 没去成的那几步跳过
        var s = k switch { '起' => One("desk.rise", "trip", t), '坐' => One("desk.sit", "trip", t), '去' => Stride("BookOut", FishPlace.Desk, t, 0, book.Walk("BookOut").last, .4f), '回' => Stride("BookIn", FishPlace.Desk, t, 0, book.Walk("BookIn").last), _ => One(trip, "trip", t) };   // 去的那一脚从半步起，和站姿差得多，淡入长一点尾巴才不甩
        if (s.walk != "") stride = s.t1 + 5; return home ? Fast(s) : s;
    }
    static FishSeg Fast(FishSeg s) { s.speed *= 1.3f; s.t1 = s.t0 + (s.t1 - s.t0) / 1.3; return s; }
    /// <summary>让路：你开了 DeepSeek、饭点到了、要睡了，就从这一帧起快 1.3 倍收尾，走回来坐下再说。起身、走路、坐下放完；拍灯、看本子放到下一个安全帧。睡前那趟不看「要睡」：它就是因为要睡才去的。</summary>
    void Yield(double now)
    {
        if (workWant && engagedAt == now) { FlickAt = now; GlanceFrom = now + .15; GlanceTo = now + 2.2; }   // 先弹耳鳍、瞄你一眼：看见了
        if (home || !(workWant || leaving || pending.Count > 0 || sleepWant && trip != "idle.lamp.off")) return; home = true;
        var s = Cur; float f = s.Frame(now), best = s.to; if (s.action == trip) { var c = book.Clip(s.clip); foreach (int x in c.safe) if (x >= f && x < best) best = x; ringOut = Array.IndexOf(c.stayExit, (int)best) >= 0; }
        s.from = f; s.t0 = now; s.turns = 1; s.speed *= 1.3f; s.t1 = now + (best - f) / 30 / s.speed; s.note = "cut";
    }

    // ---------------- 台灯 ----------------
    // 灯平时照光照表（FishLight）。她动过的只有三种：17:30 她闲着、马上去得了，先压灭等她来拍；拍亮了，至少 tripLamp，表追上来就等于照表；睡前拍暗，最多 tripLampOff
    enum L { Table, Down, On, Off } L lamp, lampWas; double lampAt = -1; float lampSec, table, slept; bool lampSeen;   // slept：躺着睡熟多少秒了，断档不算
    const double DuskFrom = 17.5, DuskTo = 18.75;
    bool Dusk(double t) => lampSeen && !(raining && table >= .16f) && Tod(t) / 3600 is >= DuskFrom and < DuskTo;   // 雨天灯早就亮着：不压也不拍
    float Low(L x) => x == L.On ? R.feel.tripLamp : 0; float High(L x) => x switch { L.Down => 0, L.Off => R.feel.tripLampOff, _ => 9 };
    /// <summary>台灯 = 表里的数先夹在 x–y（从哪来）、再夹在 z–w（到哪去），按 LampK 从前一个走到后一个。平时是 0–9、0–9：照表。</summary>
    public Vector4 LampBand => new(Low(lampWas), High(lampWas), Low(lamp), High(lamp));
    public float LampK(double t) => lampSec <= 0 ? 1 : Mathf.Clamp01((float)((t - lampAt) / lampSec));
    /// <summary>要重混的那几样（反射、环境光）用的进度：拍的那一下一步到位，慢慢变的分 8 档，免得每帧都混一遍。</summary>
    public float LampMix(double t) => lampSec < 1 ? 1 : -Mathf.Floor(-LampK(t) * 8) / 8;
    void Light(L to, double t, float sec) { if (to == L.Table && t < lampAt + lampSec) return; lampWas = lamp; lamp = to; lampAt = t; lampSec = sec; }   // 上一下还没走完就等它走完再放开，亮度不跳
    /// <summary>拍到了：灯从 Lamp 事件（F86）前一帧起变，F86 那一帧已经看得出亮了。</summary>
    void Pat(FishSeg s, double t)
    {
        if (trip is "" or "idle.book" || patted || s.action != trip) return; double at = s.t0 + At(s, "Lamp", 86) - 1 / 30.0; if (Math.Min(t, s.t1) < at) return;
        patted = true; bool on = trip == "idle.lamp"; if (on) did["lamp.on"] = at; Light(on ? L.On : L.Off, at, on ? .2f : .3f); Say(t, on ? "台灯拍亮了" : "台灯拍暗了");   // did 跟着存档：重开以后灯还亮着
    }
    /// <summary>每帧一次，排在换段后面：灯和她的手在同一帧。</summary>
    void Lamps(double now, FishWorld w)
    {
        var f = R.feel; if (!f.on) { lamp = lampWas = L.Table; return; } lampSeen = w != null && !float.IsNaN(w.lamp); if (lampSeen) table = w.lamp; slept = Asleep ? slept + (float)Math.Min(now - last, 1) : 0; Pat(Cur, now);
        double h = Tod(now) / 3600, five = Math.Floor(now / Day) * Day + DuskFrom * 3600; bool lit = f.tripLamp > 0 && h is >= 16 and < 19.5 && Ago("lamp.on", now) < 10800;
        bool todo = trip == "idle.lamp" ? !patted && (!home || Cur.action == trip) : f.tripLamp > 0 && Dusk(now) && Ago("idle.lamp", now) > 7200 && book.Has("idle.lamp") && Meal == null && pose == P.Sit && !Doze && !engaged && pending.Count == 0;
        if (lamp == L.Table && todo && last < five && now >= five && CanGo(now) && (trip == "idle.lamp" || Cur.kind == "base") && table < .16f) Light(L.Down, now, 3);   // 去不了（刚停 DeepSeek 不到 3 分钟），或者手上正演着一条（喝茶、托腮）就不压，灯照表，等她来拍，免得灯黑着没人动；表里已经亮着（面板预览夜里）也不压。只在走过 17:30 那一刻压：重开、断档、调钟都不压，亮着的灯不会自己灭
        else if (lamp == L.Down && !todo) Light(L.Table, now, 20);
        else if (lamp == L.Table && lit) Light(L.On, now, lampAt < 0 ? 0 : 20);
        else if (lamp == L.On && !lit) Light(L.Table, now, table >= f.tripLamp ? 0 : 20);
        else if (lamp == L.Off) { if (!sleepWant && pose != P.Curl && (trip != "idle.lamp.off" || home)) Light(L.Table, now, 2); else if (slept > 60) Light(L.Table, now, 0); }   // 又不睡了就亮回来；睡熟了灯归夜灯管（FishLight.Heed），这里悄悄放开，两边一样亮
    }
}
