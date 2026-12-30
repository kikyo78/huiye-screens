using System;
using System.IO;
using UnityEngine;

/// <summary>大肥鱼的设置：辉叶窗口里的面板项和只写在 json 里的项，存在 persistentDataPath/大肥鱼.json（照 XmasTune）。
/// 改动一秒后写盘；缺字段时保留默认值，以后加字段不用迁移。</summary>
[Serializable]
public class FishTune
{
    // ---- 面板（书桌页）----
    public float viewYaw, viewPitch;            // 观看位置：度，绕弯屏中心；上限由 desk_view.json 给（FishView.yawMax 等）
    public bool preview; public float previewHour = 15;   // 预览钟点：只改光线（D12），关掉回实时
    public float exposure;                      // 亮度 EV，−1…+1，只管书桌
    public float warmth;                        // 冷暖 −1（冷）…+1（暖），只管书桌：合成里的白平衡，她和房间一起变，烘好的图不动
    public float leafShade = 1;                 // 叶影浓淡 0…1.5，只管书桌；0 = 没有叶影
    public float wake = 7.5f, bed = .5f;        // 起床、就寝（钟点，15 分钟一档）；和饭点撞上时的规则在 FishBrain.Clash
    public int quality = 1;                     // 画质 0 省电 / 1 均衡 / 2 精细：清晰度、阴影（D18），选的时候连每秒几帧一起定（Fps）
    public int fps = 15;                        // 每秒 15 / 20 / 30 帧（D17）。面板上不单列：以前单独存过的照旧认，动过「画质」以后才跟着档位走。缺省的「均衡 15」在她走路、动手做饭时临时按 30 画（Apply 里的 busyFps），这个数不改
    public float air = 1;                       // 尘埃雾气 0…2（放在书桌页，两块屏一起变；0 = 完全不画）
    public bool deepSeekSync;                   // 和 DeepSeek 同步；缺省关：要看前台窗口，由用户自己打开
    // ---- 面板（厨房页）----
    public float kitchenExposure;               // 厨房自己的亮度：两块屏不一样亮，分开调
    public bool kitchenLive = true;             // 实时画面
    public float breakfast = 8, lunch = 12, dinner = 18.5f, supper = 22.5f;   // 四个饭点（钟点，15 分钟步进）
    // ---- 只在 json 里（书桌恢复默认时一起回去）----
    public float glow = 1;                      // 柔光倍数，0…2
    public bool leafSway = true;                // 叶影摆动
    public bool skirt = true;                   // 裙子的碰撞（FishSkirt）；false = 用回原来的裙骨
    public bool frill = true;                   // 肩花边给手臂让位（FishFrill）；false = 花边不动
    public bool drift = true; public float driftPx = -1, driftDeg = -1, driftHours = 3;   // 防烧屏（D11）：整屏平移 driftPx 像素 + 眼睛转 driftDeg 度，以数小时为周期，画面上每样东西都动 ±6–10 px；−1：用 desk_view.json 里测试台量好的数
    public float sharpnessOverride;             // >0 时盖掉画质档的清晰度
    public string[] browsers = { };             // 自己加的浏览器（exe 名，比如 "mybrowser"）：前台是它们时才会看标题里有没有 DeepSeek；常见的已经在 brain.json 里。改完重启辉叶才生效
    public string[] newChat = { };              // 新对话的窗口标题以哪句开头（加在 brain.json 的 fresh 后面，那里的默认值没在真机上核过）。改完重启辉叶才生效
    public float idleFps = 3, stillFps = 1.5f;  // 她不在这块屏 / 画面里没东西在动时的帧率（D17）

    public static readonly float[] Sharpness = { 1f, 1.25f, 1.5f };   // 省电 / 均衡 / 精细（D18 倾向 1.25，测试台比过再定）
    public static readonly int[] ShadowRes = { 1024, 2048, 2048 }, Fps = { 15, 15, 30 };

    static FishTune now; static float saveAt = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { now = null; saveAt = -1; }   // 辉叶关了域重载（S5）
    public static FishTune I { get { if (now == null) Load(); return now; } }
    static string FilePath => Path.Combine(Application.persistentDataPath, "大肥鱼.json");
    static void Load() { try { now = File.Exists(FilePath) ? JsonUtility.FromJson<FishTune>(File.ReadAllText(FilePath)) : null; } catch (Exception e) { Debug.LogWarning("大肥鱼.json: " + e.Message); } now ??= new FishTune(); }
    public static void Reset() { var k = I; now = new FishTune { browsers = k.browsers, newChat = k.newChat, kitchenExposure = k.kitchenExposure, breakfast = k.breakfast, lunch = k.lunch, dinner = k.dinner, supper = k.supper, kitchenLive = k.kitchenLive }; Changed(); }
    public static void ResetKitchen() { var d = new FishTune(); var t = I; t.kitchenLive = d.kitchenLive; t.kitchenExposure = d.kitchenExposure; t.breakfast = d.breakfast; t.lunch = d.lunch; t.dinner = d.dinner; t.supper = d.supper; Changed(); }
    public static void Changed() => saveAt = Time.unscaledTime + 1;
    public static void Tick(bool force = false)
    {
        if (saveAt < 0 || (!force && Time.unscaledTime < saveAt)) return; saveAt = -1;
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(now, true)); } catch (Exception e) { Debug.LogWarning("大肥鱼.json: " + e.Message); }
    }
    /// <summary>推给正在运行的世界，同时限范围。</summary>
    public void Apply(FishView v)
    {
        if (!v) return;
        viewYaw = Snap(Mathf.Clamp(viewYaw, -v.yawMax, v.yawMax)); viewPitch = Snap(Mathf.Clamp(viewPitch, v.pitchMin, v.pitchMax));
        v.viewYaw = viewYaw; v.viewPitch = viewPitch;
        v.maxFps = fps == 20 || fps == 30 ? fps : 15; v.idleFps = Mathf.Clamp(idleFps, .5f, 5); v.stillFps = Mathf.Clamp(stillFps, .5f, 5);
        int q = Mathf.Clamp(quality, 0, 2); v.sharpness = sharpnessOverride > 0 ? Mathf.Clamp(sharpnessOverride, 1, 2) : Sharpness[q]; v.shadowRes = ShadowRes[q]; v.busyFps = q == 1 && fps == 15 ? 30 : 0;   // 只有「均衡 15」升；省电的、单独存过 20 或 30 的，照他选的
        v.exposure = exposure = Tenth(exposure); v.kitchenEv = (kitchenExposure = Tenth(kitchenExposure)) - exposure; v.warm = warmth = Tenth(warmth); leafShade = Mathf.Round(Mathf.Clamp(leafShade, 0, 1.5f) * 20) / 20; if (v.lighting) v.lighting.leafShade = leafShade;
        v.glow = Mathf.Clamp(glow, 0, 2); v.air = Mathf.Clamp(air, 0, 2);
        v.driftPx = !drift ? 0 : driftPx >= 0 ? Mathf.Clamp(driftPx, 0, 10) : v.driftDesign.x; v.driftDeg = !drift ? 0 : driftDeg >= 0 ? Mathf.Clamp(driftDeg, 0, .5f) : v.driftDesign.y; v.driftHours = Mathf.Max(driftHours, .5f);
        v.hourOverride = preview ? Mathf.Repeat(previewHour, 24) : -1;
        v.kitchenLive = kitchenLive; if (v.lighting) v.lighting.sway = leafSway; if (v.deskHer && v.deskHer.skirt) v.deskHer.skirt.on = skirt; if (v.deskHer && v.deskHer.frill) v.deskHer.frill.on = frill;
    }
    static float Tenth(float a) => Mathf.Round(Mathf.Clamp(a, -1, 1) * 10) / 10;   // 0.1 一档：手拖得回正中
    static float Snap(float a) { a = Mathf.Round(a * 2) / 2; return Mathf.Abs(a) < .25f ? 0 : a; }   // 0.5° 步进，|a|<0.25 当 0（A 5.2）
}
