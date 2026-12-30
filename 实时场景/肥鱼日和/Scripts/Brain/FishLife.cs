using System;
using System.IO;
using UnityEngine;

/// <summary>把行为、演出、液晶屏、特效接到箱子上。静态：页面开关、世界销毁重建都不丢作息。FishView.TickHer 每帧调一次 Tick，别处不要再调。</summary>
public static class FishLife
{
    public static FishBrain Brain { get; private set; } public static FishActor Actor { get; private set; } public static FishLcd Lcd { get; private set; } public static FishFx Fx { get; private set; } public static ForegroundWatch Watch { get; private set; }
    /// <summary>测试用：换成假时钟、假数据源；Persist = false 时不读写磁盘；Seed 不为 0 时每次演得一样。</summary>
    public static Func<double> Clock = Real, Steady = Up; public static IFishProbe Probe; public static bool Persist = true; public static uint Seed; /* 测试用：关掉行为，走没有行为时的老路（两只她、姿势照搭建时的摆） */ public static bool Off; public static Action<double, string> Log;
    static readonly Unity.Profiling.ProfilerMarker BrainMark = new("Fish.Brain"), ActorMark = new("Fish.Actor"), FxMark = new("Fish.Fx");   // 正式包里不花时间
    static FishBook book; static FishView bound; static double saveAt; static bool dirty, shown;
    static double Real() => FishBrain.Seconds(DateTime.Now); static double Up() => Time.unscaledTimeAsDouble;   // Steady：单调时钟，只给「1 秒最多查一次」和存盘间隔用，改系统时间不影响
    static string File_ => Path.Combine(Application.persistentDataPath, "大肥鱼状态.json");   // 只有时刻、吃过哪几顿、正在吃或正等着去吃哪一顿；没有任何窗口信息
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Drop(); Brain = null; Watch = null; Probe = null; book = null; Clock = Real; Steady = Up; Persist = true; Seed = 0; Off = false; Log = null; dirty = false; saveAt = 0; }
    /// <summary>世界要销毁了（FishBox.Destroy 调）：放掉演出，作息留着。</summary>
    public static void Drop() { Save(); Actor?.Dispose(); Lcd?.Dispose(); Fx?.Dispose(); Actor = null; Lcd = null; Fx = null; bound = null; shown = false; heard = null; }
    /// <summary>你点了她一下：页面收到点击、或辉叶给的交互点被点时调。</summary>
    public static void Poke() { if (Brain != null) Brain.Poke(Clock()); }
    static bool Ensure(FishView v)
    {
        if (!book) { book = FishBook.Load(); if (!book) return false; }
        if (Brain == null)
        {
            var r = FishRules.Load(); Brain = new FishBrain(book, r, Seed != 0 ? Seed : (uint)(DateTime.Now.Ticks & 0x7FFFFFFF) | 1) { Log = (t, s) => { dirty = true; Log?.Invoke(t, s); } };
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Probe ??= new FishSystemProbe(r, FishTune.I.browsers, FishTune.I.newChat);
#endif
            Watch = new ForegroundWatch(Probe, r); if (Persist) try { if (File.Exists(File_)) Brain.Restore(JsonUtility.FromJson<FishBrain.Save>(File.ReadAllText(File_))); } catch (Exception e) { Debug.LogWarning("大肥鱼状态读不出来，从头来：" + e.Message); }
        }
        if (bound == v) return true; Drop(); bound = v; var her = v.deskHer ? v.deskHer : v.kitchenHer;
        if (v.kitchenHer && v.kitchenHer != her) { var o = v.kitchenHer.transform.parent.gameObject; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else o.SetActive(false); }   // 两个房间共用一个她
        Actor = new FishActor(book, her, v.desk, v.kitchen); Lcd = new FishLcd(Actor.props.Lcd); Fx = new FishFx(Actor.props, v); return true;
    }
    static void Save() { if (!Persist || Brain == null || !dirty) return; dirty = false; try { string f = File_, n = f + ".new"; File.WriteAllText(n, JsonUtility.ToJson(Brain.Keep())); if (File.Exists(f)) File.Replace(n, f, null); else File.Move(n, f); }   // 先写旁边再换名：写到一半断电，旧的还在
        catch (Exception e) { Debug.LogWarning("大肥鱼状态没写进去：" + e.Message); } }
    /// <summary>灯听她的：干活时小屏全亮，坐着发呆时只留一点，去厨房、睡下时关掉；睡着了台灯慢慢降到夜灯。躺下那一段（sleep.enter）还亮着，真睡着了才开始暗；醒来那一段（sleep.exit）一开始就亮。</summary>
    static void Lights(FishView v, FishBrain b, bool kit, double t, float dt, bool snap)
    {
        var l = v.lighting; if (!l) return; bool asleep = b.Asleep; float screen = asleep || b.Meal != null ? 0 : Actor.Seg != null && Actor.Seg.action.StartsWith("work.", StringComparison.Ordinal) ? Mathf.Max(Actor.ScreenOn, l.T.idleScreen) : l.T.idleScreen;
        bool turning = l.Turning(asleep, screen, kit), lamp = l.lampK < 1; l.Listen(asleep, screen, kit, dt, snap || heard != v); heard = v; l.lampBand = b.LampBand; l.lampK = b.LampK(t); l.lampMix = b.LampMix(t); if (turning) v.Dirty(); else if (lamp || l.lampK < 1) v.Dirty(false);   // 台灯：她拍亮、拍暗的。台灯只照书桌，单是它在变时厨房那块屏不用多画
    }
    static FishView heard; static readonly FishWorld world = new();
    /// <summary>天气、温度、负载：读辉叶的读数表喂给行为。没有数是 NaN。雨：设成跟着外面（Look 0）而天气是空的 = 预报没取到或过期了，那时辉叶把雨收到 0，这里当不知道。</summary>
    static FishWorld Outside(FishView v)
    {
        world.lamp = v.wantDesk && v.lighting ? v.lighting.lampTable : float.NaN;
        world.tempC = Readings.Get("WEATHERTEMP"); world.rain = WeatherReadings.Look == 0 && WeatherReadings.Sky == "" ? float.NaN : WeatherReadings.Rain;
        world.load = Readings.Get("GPULOAD"); world.cpuTemp = Readings.Get("CPUTEMP"); world.gpuTemp = Readings.Get("GPUTEMP"); return world;
    }
    /// <summary>每帧一次。返回 false = 没有动作数据（FishCook 没跑过），调用方走原来的路。</summary>
    public static bool Tick(FishView v, float dt, bool snap = false)
    {
        if (Off || !Ensure(v)) return false; var tune = FishTune.I; var b = Brain; b.mealHours[0] = tune.breakfast; b.mealHours[1] = tune.lunch; b.mealHours[2] = tune.dinner; b.mealHours[3] = tune.supper; b.R.wake = tune.wake; b.R.bed = tune.bed; b.sync = Watch.Enabled = tune.deepSeekSync;
        double t = Clock(), up = Steady(); using (BrainMark.Auto()) { Watch.Tick(up); b.Tick(new FishInput { now = t, awake = Probe.AwakeSeconds(), boot = Probe.BootSeconds(), idle = Watch.Idle, use = Watch.Use, world = Outside(v) }); }
        v.paperHold = b.PaperHold(t); bool desk = b.Cur.place == FishPlace.Desk, kit = b.Cur.place == FishPlace.Kitchen; v.herOnDesk = desk; v.herInKitchen = kit; v.deskHer = desk ? Actor.her : null; v.kitchenHer = kit ? Actor.her : null;
        bool see = desk && v.wantDesk || kit && v.wantKitchen; using (ActorMark.Auto()) if (see) see = Actor.Tick(b, t, dt, desk ? v.eye : v.kitchenCam, snap || !shown); else Actor.props.Tick(b, t, dt, null, 0, false);
        bool first = snap || see && !shown; Actor.Show(see); shown = see; using (FxMark.Auto()) { Fx.Tick(b, Actor, t, dt, see, first, desk ? v.eye : v.kitchenCam); Lcd.Tick(b, t, Readings.Get("WEATHERTEMP"), WeatherReadings.Sky); }
        v.busy = b.Busy(t); if (v.door = Actor.props.DoorMoving) v.Dirty(false); Lights(v, b, kit, t, dt, snap); if (up > saveAt) { saveAt = up + 300; dirty = true; } if (dirty && Persist) Save(); return true;
    }
}
