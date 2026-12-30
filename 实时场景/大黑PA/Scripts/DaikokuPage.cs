using System;
using System.IO;
using UnityEngine;

/// <summary>「大黑PA」：水冷屏 2240×1080，672×324 格的像素画，一格 3.33 个屏幕像素。这里只管开关页、把钟点和读数交给 DaikokuShow、提前让 DaikokuBox 备好素材；画在 DaikokuView。</summary>
public class DaikokuPage : Page
{
    const float Ahead = 3, DriftPx = 6;   // 提前几秒读下一台车：闭锁时两台只隔 4 秒，再早就会和前一台的烟一起占着显存；防烧屏最多挪几个屏幕像素
    public static double Shift;           // 把钟拨快多少秒，只给测量和看封锁用（文件夹外的 DaikokuAt.cs），平时是 0
    DaikokuBox box; DaikokuView view; float next; readonly DaikokuCar[] cars = new DaikokuCar[DaikokuShow.Names.Length];

    public override string Name => "大黑离场";   // 给用户看的名字；设置文件和素材还叫 大黑PA，改了用户调过的东西会丢
    public override bool Fits(Panel p) => p == Panel.Cooler;
    public override string Thumb => Resources.Thumb("水冷屏", Name + ".jpg");
    public override int Cell => 3;
    public override bool OwnBurnIn => true;   // 自己慢慢平移（DaikokuView），每小时换页时跳过
    public override bool OwnReadouts => true;   // 情报板上有时间和温度，第一次打开不叠读数
    public override bool ShowsHour => true;     // 设置里出现「光线 · 时间」
    public override bool ShowsRain => true;     // 设置里出现「下雨」
    public override void Open(Panel p) { Close(); box = new DaikokuBox(DaikokuSettings.I.view); next = 0; }
    public override void Draw(RenderTexture screen)
    {
        if (box == null) return; DaikokuSettings.Tick(); var s = Now(cars, out double seconds, out float hour); bool held = s.held; var o = DaikokuSettings.I;
        if (!box.Ready || Time.unscaledTime > next) { next = Time.unscaledTime + 1; box.Want(s); box.Want(DaikokuShow.At(hour, seconds + Ahead, true, 0, o, null, held)); box.Tidy(); }
        if (!box.Ready) return;   // 还在读：留着 App 涂的黑底
        box.Look(o.view);         // 换视角：新的一套读齐了才换，读的时候画的还是旧的
        view ??= new DaikokuView(box); for (int i = 0; i < 4; i++) { var n = o.neon[i]; view.Neon(i, n.on ? Tint(n) : default); }
        view.Draw(screen, s, o.drift ? DriftPx : 0, hour, seconds, true);
    }
    /// <summary>此刻的状态，副屏的中控（DaikokuDashPage）也从这里取，两边才对得上。</summary>
    public static DaikokuState Now(DaikokuCar[] cars, out double seconds, out float hour)
    {
        bool held = ScenePage.Hour >= 0; seconds = DateTime.Now.Ticks / 1e7 + Shift; hour = held ? ScenePage.Hour : Shift == 0 ? Hours.Now : (float)(seconds % 86400 / 3600);
        var o = DaikokuSettings.I; o.cpu = Readings.Get("CPUTEMP"); o.gpu = Readings.Get("GPUTEMP"); return DaikokuShow.At(hour, seconds, true, WeatherReadings.Rain, o, cars, held);
    }
    public static DaikokuState Now(DaikokuCar[] cars, out double seconds) => Now(cars, out seconds, out _);
    public override void Close() { DaikokuSettings.Save(); view?.Dispose(); view = null; box?.Dispose(); box = null; }

    // 车底氛围灯能选的颜色，按色环排。没有青和白：这幅画的颜色表里没有对应的格子，会发脏；蓝紫、品红画出来和紫一样，也不列
    static readonly (string name, int rgb)[] Tints = { ("紫", 0xA030FF), ("蓝", 0x3050FF), ("绿", 0x20FF50), ("黄", 0xFFC020), ("橙", 0xFF7010), ("红", 0xFF2010), ("粉", 0xFF2A9D) };
    static Color Tint(DaikokuNeon n) { int c = Tints[Mathf.Clamp(n.colour, 0, Tints.Length - 1)].rgb; return new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(255 * Mathf.Clamp01(n.power))); }
    static readonly string[] Cars = DaikokuShow.Names[..4], Views = { "正中", "高", "低" }, Paces = { "照大黑的作息", "随时都有车" };
    int lamp;   // 设置里正在调哪台车的氛围灯
    static float Real(float every) => 60 / Mathf.Max(1, Mathf.Round(60 / every));   // 一小时走整数台（DaikokuShow）
    public override void Options(PageOptions o)
    {
        var t = DaikokuSettings.I; bool ch = false;
        o.Section("大黑离场");
        ch |= o.Choice("视角", Views, ref t.view); o.Note("从多高看下去：正中，或者高 4°、低 4°");
        ch |= o.Choice("发车", Paces, ref t.pace); if (t.pace == 0) o.Note("下午四点起车多；周五六日晚上闭锁，十一点重开最热闹"); else { ch |= o.Amount("dk.every", "发车间隔", ref t.every, 1, 15, v => Real(v).ToString("0.#") + " 分钟"); o.Note("隔这么久开走一台，不闭锁"); }
        ch |= o.Toggle("防烧屏", ref t.drift); o.Note("整幅画面几小时里慢慢挪几个像素");
        o.Section("车底氛围灯"); o.Choice("选车", Cars, ref lamp); var n = t.neon[lamp];
        ch |= o.Toggle("开灯", ref n.on); o.Note(cars[lamp].visible ? Cars[lamp] + " 正在场上，改了马上看得见" : Cars[lamp] + " 现在不在场上，轮到它时亮");
        if (n.on)
        {
            float c = n.colour; if (o.Amount("dk.tint", "颜色", ref c, 0, Tints.Length - 1, v => Tints[Mathf.RoundToInt(v)].name)) { n.colour = Mathf.RoundToInt(c); ch = true; }
            ch |= o.Amount("dk.neon", "亮度", ref n.power, .1f, 1);
        }
        if (o.Button("四台都照这台设")) { foreach (var x in t.neon) (x.on, x.colour, x.power) = (n.on, n.colour, n.power); ch = true; }
        o.Note("道路走向 © OpenStreetMap contributors（ODbL，openstreetmap.org/copyright）；制作时参考：国土地理院");
        if (ch) DaikokuSettings.Changed();
    }
}

/// <summary>两页共用的一份设置：大黑PA.json。改了以后等一秒再写盘（拖滑块的时候不用每帧都写），哪一页关掉都会先把没写的写掉。</summary>
public static class DaikokuSettings
{
    static DaikokuOptions now; static float saveAt = -1; static string File => Path.Combine(Application.persistentDataPath, "大黑PA.json");
    public static DaikokuOptions I { get { if (now == null) { now = new DaikokuOptions(); try { if (System.IO.File.Exists(File)) JsonUtility.FromJsonOverwrite(System.IO.File.ReadAllText(File), now); if (now.neon?.Length != 4) now.neon = new DaikokuOptions().neon; } catch (Exception e) { Debug.LogException(e); } } return now; } }
    public static void Changed() => saveAt = Time.unscaledTime + 1;
    public static void Tick() { if (saveAt > 0 && Time.unscaledTime > saveAt) Save(); }
    public static void Save() { if (saveAt <= 0) return; saveAt = -1; try { System.IO.File.WriteAllText(File, JsonUtility.ToJson(now, true)); } catch (Exception e) { Debug.LogException(e); } }
}
