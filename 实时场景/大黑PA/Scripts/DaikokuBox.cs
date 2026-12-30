using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>大黑PA 的素材（Resources/Daikoku）：全部异步读，关页时放掉。和车、光无关的几张一直留着；跟车、跟光走的由页面每秒拿「现在」和「几秒后」两个状态来登记（Want），没人要的放掉。烟四台车共用一套（一套光约 36 MB），没有车在走时不占。
/// 图都是「左上角是第一个像素」存的，进了 Unity 就是 v = 1 −（行 + .5）/ 高；色表的 G 是行，也一样要倒。
/// 某张图没有：报一次错，给一张不碍事的顶上；没有白天就用黄昏，没有黄昏就用夜。车和编排没读完或者没有时是 null，画的一方跳过。</summary>
public sealed class DaikokuBox : IDisposable
{
    class Item { public ResourceRequest load; public Object got; public double used; public bool stay; }
    readonly Dictionary<(string, string, string), Item> items = new(); readonly List<(string, string, string)> old = new();   // 键：哪一种、哪台车、什么光
    readonly Dictionary<string, DaikokuMotion> motions = new(); readonly List<Object> made = new(); readonly Dictionary<string, Texture> spare = new(); DaikokuConst con; static DaikokuBox live;
    static readonly string[] Lights = { "夜", "黄昏", "白天" };
    /// <summary>三档视角：正中的在 Resources/Daikoku 里，高 4°、低 4° 各有一个子文件夹。只有 Seen 里这几样跟着换，别的共用；土层前缘那条线三档一样。</summary>
    static readonly string[] Steps = { "", "高/", "低/" }, Seen = { "几_色", "几_法", "几_位", "深", "胎印", "板_位", "展开表", "常数" };   // 还有 底
    int coming = -1; public int Step { get; private set; }

    /// <summary>四台车共用这一台算出来的烟：编排里后轮走同一条线，烧胎以后差不到 3 厘米。排气口位置不一样，所以别的车烧胎之前的尾气由 DaikokuView 画。</summary>
    public const string Smoked = "FD3S";
    /// <summary>第一批都读完了，可以画了。以后不会再变回 false，后读的车和烟读到才有。</summary>
    public bool Ready { get; private set; }
    /// <summary>每读完一样加一。画面有缓存的话要连它一起比，不然会一直停在缺图时画的那张上。</summary>
    public int Version { get; private set; }

    public Texture Albedo => Pic("几_色", Step); public Texture Normal => Pic("几_法", Step); public Texture Position => Pic("几_位", Step); public Texture Depth => Pic("深", Step); public Texture Marks => Pic("胎印", Step); public Texture BoardUV => Pic("板_位", Step); public Texture Unwrap => Pic("展开表", Step);
    public Texture Plate(string light) => Lit(Steps[Step] + "底", "", light);
    /// <summary>Texture2DArray，第几层 = 位置 × 6 + 粗糙级；位置 a = 1.5、7.5、12、20、32，第 6 级（下标 5）是漫反射。</summary>
    public Texture Probe(string light) => Lit("探", "", light);
    /// <summary>Texture2DArray，每 2 帧一层。RGB 已经是线性（存的时候是 sRGB，采样时显卡解开），预乘。</summary>
    public Texture Smoke(string light) => Lit("烟", Smoked, light);
    /// <summary>Texture2DArray，层和 Smoke 一一对应：R 尾灯照的，G 大灯照的。</summary>
    public Texture SmokeLamp() => Use("烟灯", Smoked).got as Texture ?? Spare("烟灯");
    /// <summary>Texture3D 64³，点采样：(r, 1 − g, b)。</summary>
    public Texture Lut(string light) => Lit("色表", "", light);
    /// <summary>剪影人的画，一格 64×64：R 身体，G 外面一圈边，B 亮着的屏幕，A 边光散开的晕。没有人.json 就没有人。</summary>
    public Texture People => Pic("人");
    /// <summary>出租车的涂装，一种一格，横着排。</summary>
    public Texture Taxi => Pic("出租车");
    /// <summary>高架和下坡道上的普通车：车道表，网格和光。没有就没有车流。</summary>
    DaikokuRoads roads; public DaikokuRoads Roads => roads ??= Fleet != null && Use("车流").got is TextAsset t ? JsonUtility.FromJson<DaikokuRoads>(t.text) : null;
    byte[] fleet; public byte[] Fleet => fleet ??= Use("车流网").got is TextAsset t ? t.bytes : null;
    /// <summary>车里面的小体积，车穿过玻璃时看得见。没有就只看见切开的空壳。</summary>
    DaikokuCores cores; public DaikokuCores Cores => cores ??= CoreCells != null && Use("剖").got is TextAsset t ? JsonUtility.FromJson<DaikokuCores>(t.text) : null;
    byte[] coreCells; public byte[] CoreCells => coreCells ??= Use("剖格").got is TextAsset t ? t.bytes : null;
    /// <summary>雨落到哪、桥底哪里滴水。</summary>
    byte[] rainData; public byte[] RainData => rainData ??= Use("雨").got is TextAsset t ? t.bytes : null;
    DaikokuCast cast; public DaikokuCast Cast => cast ??= Use("人群").got is TextAsset t ? JsonUtility.FromJson<DaikokuCast>(t.text) : null;
    public DaikokuModel Car(string name) => Use("车", name).got as DaikokuModel;
    public DaikokuMotion Motion(string name)
    {
        if (motions.TryGetValue(name, out var m)) return m;
        return Use("排", name).got is TextAsset t ? motions[name] = JsonUtility.FromJson<DaikokuMotion>(t.text) : null;
    }
    /// <summary>Ready 以后才能取。</summary>
    public DaikokuConst Const => con ??= new DaikokuConst(Use(Steps[Step] + "常数").got is TextAsset t ? t.text : "");

    public DaikokuBox(int view = 0)
    {
        live = this; Step = Mathf.Clamp(view, 0, Steps.Length - 1); Hold(Step, true);
        foreach (var n in new[] { "引用", "人", "人群", "车流", "车流网", "出租车", "剖", "剖格", "雨" }) Use(n).stay = true;
    }
    void Hold(int step, bool stay) { foreach (var n in Seen) if (stay || items.ContainsKey((Steps[step] + n, "", ""))) Use(Steps[step] + n).stay = stay; }
    /// <summary>换视角，每帧都调也行。先把新的那一套读进来，齐了才一次换过去，没齐之前画的还是旧的；旧的那一套一秒以后放掉。返回 true = 正在读。</summary>
    public bool Look(int view)
    {
        view = Mathf.Clamp(view, 0, Steps.Length - 1); if (!Ready) return false;
        if (coming >= 0 && coming != view) { Hold(coming, false); coming = -1; }
        if (view == Step) return false; if (coming < 0) Hold(coming = view, true);
        bool busy = false; foreach (var n in Seen) busy |= Use(Steps[view] + n).load != null; foreach (var l in Lights) if (items.ContainsKey((Steps[Step] + "底", "", l))) busy |= Use(Steps[view] + "底", "", l).load != null;   // 现在手上有哪几套光，新的也要哪几套
        if (busy) return true; if (!Use(Steps[view] + "常数").got) return false;   // 没有这一档的素材：留在原来那一档（读的时候已经报过错）
        Hold(Step, false); Step = view; coming = -1; con = null; Version++; return false;
    }
    /// <summary>这个状态要用的东西：没读的开始读，读好的留着。编排只给正在动的车，烟只在发车时要。</summary>
    public void Want(in DaikokuState s)
    {
        bool two = s.lightB != s.lightA; Sky(s.lightA); if (two) Sky(s.lightB);   // 看名字，不看 mix：刚开始换光的一两分钟 mix 还是 0，画面已经在取 B 了
        foreach (var c in s.cars) if (c.visible) { Car(c.name); if (c.frame < 0) continue; Motion(c.play); if (c.play != c.name) continue; SmokeLamp(); Smoke(s.lightA); if (two) Smoke(s.lightB); }
    }
    void Sky(string light) { Plate(light); Probe(light); Lut(light); }
    /// <summary>隔一会儿调一次，在 Want 后面：收下读完的，放掉一秒没人要的。wait = 等到全部读完（命令行出图用，正式页面别用，会卡）。</summary>
    public void Tidy(bool wait = false)
    {
        double now = Time.realtimeSinceStartupAsDouble; bool busy = false; old.Clear();
        foreach (var (k, i) in items) { Take(k, i, wait); busy |= i.load != null; if (!i.stay && i.got && now - i.used > 1) old.Add(k); }
        foreach (var k in old) { Drop(items[k].got); items.Remove(k); }
        Ready |= !busy;
    }
    public void Dispose()
    {
        if (live == this) live = null;
        foreach (var (k, i) in items) if (i.load != null) i.load.completed += r => { if (live == null || !live.items.ContainsKey(k)) Drop(((ResourceRequest)r).asset); }; else Drop(i.got);   // 还在读的停不下来，读完再放；那时页面又开了、新的也要这一样，就留给它
        foreach (var o in made) Object.DestroyImmediate(o); items.Clear(); made.Clear(); spare.Clear();
    }

    Item Use(string kind, string car = "", string light = "")
    {
        var k = (kind, car, light); if (!items.TryGetValue(k, out var i)) items[k] = i = new Item { load = Resources.LoadAsync("Daikoku/" + Name(k)) };
        i.used = Time.realtimeSinceStartupAsDouble; Take(k, i, false); return i;
    }
    static string Name((string kind, string car, string light) k) => k.kind + (k.car != "" ? "_" + k.car : "") + (k.light != "" ? "_" + k.light : "");
    void Take((string, string, string) k, Item i, bool wait)
    {
        if (i.load == null || !wait && !i.load.isDone) return;
        i.got = i.load.asset; i.load = null; Version++; if (!i.got) Debug.LogError("大黑PA：没有 Resources/Daikoku/" + Name(k));   // 没有的一直记在表里，不会再读、再报
    }
    static void Drop(Object o)
    {
        if (!o) return; if (o is DaikokuModel c) { foreach (var x in new Object[] { c.body, c.glass, c.popL, c.popR, c.lampBase, c.lampCover, c.armA, c.armB, c.色, c.法, c.质, c.灯, c.警灯 }) if (x) Resources.UnloadAsset(x); foreach (var m in c.wheel) if (m) Resources.UnloadAsset(m); foreach (var t in c.涂) if (t) Resources.UnloadAsset(t); }
        Resources.UnloadAsset(o);
    }
    Texture Pic(string name, int step = 0) => Use(Steps[step] + name).got as Texture ?? Spare(name);
    Texture Lit(string kind, string car, string light)
    {
        for (var l = light; l != null; l = l == "白天" ? "黄昏" : l == "黄昏" ? "夜" : null) { var i = Use(kind, car, l); if (i.got) return (Texture)i.got; if (i.load != null) break; }
        foreach (var l in Lights) if (items.TryGetValue((kind, car, l), out var i) && i.got) { i.used = Time.realtimeSinceStartupAsDouble; return (Texture)i.got; }   // 要的还在读：先用手上有的那套光
        return Spare(kind[(kind.IndexOf('/') + 1)..]);
    }
    /// <summary>顶上的图，和真图一样大（着色器按格子 Load，小了会读出界）：板、印、位置、反照率全 0（没有字、没有印、当天幕、不反光），法线朝上，深度很远（什么都不挡），烟和探针是空的，色表原样输出。</summary>
    Texture Spare(string kind)
    {
        if (spare.TryGetValue(kind, out var t) && t) return t;
        if (kind == "探" || kind.StartsWith("烟")) { var a = new Texture2DArray(1, 1, 1, TextureFormat.RGBA32, false, true); a.SetPixels32(new Color32[1], 0); a.Apply(); t = a; }
        else if (kind == "色表")
        {
            var c = new Color32[64 * 64 * 64]; for (int i = 0; i < c.Length; i++) c[i] = new Color32((byte)(i % 64 * 255 / 63), (byte)((63 - i / 64 % 64) * 255 / 63), (byte)(i / 4096 * 255 / 63), 255);
            var v = new Texture3D(64, 64, 64, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp }; v.SetPixels32(c); v.Apply(); t = v;
        }
        else if (kind == "深") { var p = new Texture2D(1344, 648, TextureFormat.RHalf, false, true) { filterMode = FilterMode.Point }; var d = p.GetPixelData<ushort>(0); for (int i = 0; i < d.Length; i++) d[i] = Mathf.FloatToHalf(60000); p.Apply(); t = p; }
        else { var c = new Color32[672 * 324]; Array.Fill(c, kind == "几_法" ? new Color32(128, 128, 255, 255) : kind == "底" ? new Color32(0, 0, 0, 255) : default); var p = new Texture2D(672, 324, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point }; p.SetPixels32(c); p.Apply(); t = p; }
        t.hideFlags = HideFlags.DontSave; made.Add(t); return spare[kind] = t;
    }
}

/// <summary>常数.json：只有一层，键 → 一个数或一排数（嵌套的数组摊平成一排）。白天的键没有就用黄昏的，和图一致；别的键缺了报一次错，给 4 个 0。</summary>
public sealed class DaikokuConst
{
    readonly Dictionary<string, float[]> all = new();
    public DaikokuConst(string json)
    {
        foreach (Match m in Regex.Matches(json, "\"([^\"]+)\"\\s*:\\s*([-+0-9.eE,\\s\\[\\]]+)"))
        {
            var n = Regex.Matches(m.Groups[2].Value, "[-+0-9.eE]+"); if (n.Count == 0) continue;
            var v = new float[n.Count]; for (int i = 0; i < v.Length; i++) v[i] = float.Parse(n[i].Value, CultureInfo.InvariantCulture); all[m.Groups[1].Value] = v;
        }
    }
    /// <summary>可以没有的键：没有就给 other。</summary>
    public float[] Or(string key, params float[] other) => all.TryGetValue(key, out var v) ? v : other;
    public float[] this[string key] { get { if (all.TryGetValue(key, out var v)) return v; if (key.Contains("白天")) return all[key] = this[key.Replace("白天", "黄昏")]; Debug.LogError("大黑PA：常数.json 里没有 " + key); return all[key] = new float[4]; } }
}

/// <summary>排_<车>.json（07_发车/编排.py 出的，字段名原样）：每个数组一帧一个数。a、b 米，偏、仰、倾、舵 度，前转、后转 弧度，烟、气、雾 每秒冒多少，屑 每秒几颗。</summary>
[Serializable]
public class DaikokuMotion
{
    [Serializable] public struct Times { public float 起步, 停稳, 点一, 烧, 收, 点二, 射, 完; }
    [Serializable] public struct Size { public float 前轴, 后轴, 轮R; }
    public string 车; public int 帧率, 帧数; public Times 时间表; public Size 尺;
    public float[] a, b, 偏, 仰, 倾, 升, 舵, 前转, 后转, 速, 油, 刹, 滑, 烟左, 烟右, 火, 气, 雾, 屑;
}
