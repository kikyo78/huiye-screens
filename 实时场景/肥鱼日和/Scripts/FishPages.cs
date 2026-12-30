using UnityEngine;

/// <summary>「肥鱼日和 · 书桌」：水冷屏 2240×1080。面板约 6 组，说明每条不超过 21 个字。</summary>
public class DeskPage : Page
{
    bool open, bright = true;
    public override string Name => "肥鱼日和 · 书桌";
    public override bool Fits(Panel p) => p == Panel.Cooler;
    /// <summary>读数的 auto 墨色：亮 = 深字，暗 = 浅字。跟画面里实际的天光走（钟点、天气、预览都算）。书桌读数压在纱帘上：看天光和透过纱帘的太阳，台灯照不到。约 6:10 换深字、19:20 换浅字；大雨早上晚约 20 分钟、傍晚早约一小时。「亮度」拉过就跟着挪坎。加载时底是黑的，一律浅字。</summary>
    public override bool Bright { get { if (Application.isPlaying && !FishBox.Ready) return false; var v = FishBox.View; if (v && v.lighting) { float k = Mathf.Pow(2, -v.exposure); bright = Lit(v.lighting.Desk, 0, .70f * k, .78f * k, bright, 1.5f); } return bright; } }
    /// <summary>底够不够亮：天光亮度 + 灯带 × led + 太阳 × sun（月光不算）。off、on 两道坎隔开，黄昏不来回跳。</summary>
    public static bool Lit(in FishLight.State s, float led, float off, float on, bool was, float sun = 0) => Lum(s.sky) + s.led * led + (s.moon ? 0 : Lum(s.sun) * sun) > (was ? off : on);
    static float Lum(Color c) => c.r * .2126f + c.g * .7152f + c.b * .0722f;
    public override bool OwnBurnIn => true;   // 自己防烧屏（FishView.DriftPhase），每小时换页时跳过（S7）
    public override string Thumb => Resources.Thumb("水冷屏", Name + ".jpg");
    public override void WarmUp() => FishBox.WarmUp();   // 辉叶启动、还没推流时对每个页面调一次（Page.WarmUp，缺省什么都不做）
    public override void Open(Panel p) { Close(); FishBox.Acquire(Panel.Cooler); open = true; }
    public override void Draw(RenderTexture screen) => FishBox.DrawDesk(screen);
    public override void Close() { if (open) FishBox.Release(Panel.Cooler); open = false; }
    static string Tenth(float v) => v.ToString("+0.0;−0.0;0"); static string Percent(float v) => Mathf.RoundToInt(v * 100) + "%";
    static string Deg(float v, string neg, string pos) => (v > .25f ? pos + " " : v < -.25f ? neg + " " : "") + Mathf.Abs(v).ToString("0.#") + "°";
    static string Clock(float h) { int m = Mathf.RoundToInt(h * 4) * 15; return $"{m / 60 % 24:00}:{m % 60:00}"; }
    /// <summary>一个钟点滑块，15 分钟一档；a 到 b 可以过零点（19…28 = 19:00 到次日 04:00）。</summary>
    static bool Oclock(PageOptions o, string id, string name, ref float h, float a, float b) { float x = h < a ? h + 24 : h; if (!o.Amount(id, name, ref x, a, b, Clock)) return false; h = Mathf.Repeat(Mathf.Round(x * 4) / 4, 24); return true; }
    public override void Options(PageOptions o)
    {
        var t = FishTune.I; var v = FishBox.View; bool ch = false;
        float ym = v ? v.yawMax : 8, pmin = v ? v.pitchMin : -8, pmax = v ? v.pitchMax : 4;
        o.Section("观看位置");
        ch |= o.Amount("dfy.yaw", "左右", ref t.viewYaw, -ym, ym, x => Deg(x, "左", "右"));
        ch |= o.Amount("dfy.pitch", "上下", ref t.viewPitch, pmin, pmax, x => Deg(x, "低", "高"));
        o.Note(v && v.paperHold > 0 && t.viewYaw > FishView.PaperYaw ? "她留了纸条，先收一点" : "按你坐的位置挪视点，房间仍贴着屏");   // 面板上的数不变，只是画面先收着
        if ((t.viewYaw != 0 || t.viewPitch != 0) && o.Button("回到正中")) { t.viewYaw = t.viewPitch = 0; ch = true; }
        o.Section("时间");
        int pv = t.preview ? 1 : 0; if (o.Choice("光线", new[] { "实时", "预览" }, ref pv)) { t.preview = pv == 1; ch = true; }
        if (t.preview) { float h = t.previewHour; if (o.Amount("dfy.hour", "钟点", ref h, 0, 23.75f, Clock)) { t.previewHour = Mathf.Round(h * 4) / 4; ch = true; } o.Note("只改光线，她的作息仍跟真实时间"); }
        o.Section("画面");
        ch |= o.Amount("dfy.ev", "亮度", ref t.exposure, -1, 1, Tenth);
        ch |= o.Amount("dfy.warm", "冷暖", ref t.warmth, -1, 1, x => x > .04f ? "暖 " + x.ToString("0.0") : x < -.04f ? "冷 " + (-x).ToString("0.0") : "0");
        ch |= o.Amount("dfy.leaf", "叶影浓淡", ref t.leafShade, 0, 1.5f, Percent);
        ch |= o.Amount("dfy.air", "尘埃雾气", ref t.air, 0, 2, Percent); o.Note("两块屏一起变，0 就是不要");
        int q = t.quality; if (o.Choice("画质", new[] { "省电", "均衡", "精细" }, ref q)) { t.quality = q; t.fps = FishTune.Fps[q]; ch = true; }
        o.Note("越精细越顺越清楚，显卡占用也越高");
        o.Section("大肥鱼");
        ch |= Oclock(o, "dfy.wake", "起床", ref t.wake, 5, 14); ch |= Oclock(o, "dfy.bed", "就寝", ref t.bed, 19, 28);   // 两段不重叠，怎么拖都不会拖成整天睡
        string clash = KitchenPage.Clash(t); o.Note(clash != "" ? clash : "你还在用 DeepSeek 时她先不睡");
        ch |= o.Toggle("和 DeepSeek 同步", ref t.deepSeekSync); o.Note("她跟着打字；要看前台窗口，不存不传");
        if (o.Button("叫她一下")) FishLife.Poke(); o.Note("她会看看你，或者高兴一下");
        if (o.Button("书桌恢复默认")) { FishTune.Reset(); ch = true; } o.Note("厨房的亮度和饭点不动");
        if (ch) FishBox.Changed(Panel.Cooler);
    }
}

/// <summary>「肥鱼日和 · 厨房」：副屏竖放 480×1920，纯正交正视（D3、D16）。副屏横放时不出现。</summary>
public class KitchenPage : Page
{
    bool open, bright = true;
    public override string Name => "肥鱼日和 · 厨房";
    public override bool Fits(Panel p) => p == Panel.Side && !PageList.SideWide;
    public override bool Bright { get { if (Application.isPlaying && !FishBox.Ready) return false; var v = FishBox.View; if (v && v.lighting) { float k = Mathf.Pow(2, Mathf.Max(0, -(v.exposure + v.kitchenEv))); bright = DeskPage.Lit(v.lighting.Kitchen, .47f, .26f * k, .31f * k, bright); } return bright; } }   // 晚上开着灯带时墙是亮的，照旧深字；熄灯以后到天亮前换浅字。只有压暗时才挪坎：调亮挪坎会让天亮前错选深字
    public override string Thumb => Resources.Thumb("侧屏", Name + ".jpg");
    public override void Open(Panel p) { Close(); FishBox.Acquire(Panel.Side); open = true; }
    public override void Draw(RenderTexture screen) => FishBox.DrawKitchen(screen);
    public override void Close() { if (open) FishBox.Release(Panel.Side); open = false; }
    static string Clock(float h) { int m = Mathf.RoundToInt(h * 4) * 15; return $"{m / 60 % 24:00}:{m % 60:00}"; }
    /// <summary>作息和饭点撞上时的那一句提示，两页共用；规则在 FishBrain.Clash。</summary>
    public static string Clash(FishTune t) => FishBrain.Clash(new[] { t.breakfast, t.lunch, t.dinner, t.supper }, t.wake, t.bed);
    bool Meal(PageOptions o, string id, string name, ref float h) { float x = h; if (!o.Amount(id, name, ref x, 0, 23.75f, Clock)) return false; h = Mathf.Round(x * 4) / 4; return true; }
    public override void Options(PageOptions o)
    {
        var t = FishTune.I; bool ch = false;
        o.Section("画面");
        ch |= o.Toggle("实时画面", ref t.kitchenLive); o.Note(t.kitchenLive ? "她不在厨房时，会自动省着画" : "关掉：只在有变化时画一张");
        ch |= o.Amount("dfy.kev", "亮度", ref t.kitchenExposure, -1, 1, x => x.ToString("+0.0;−0.0;0"));
        o.Section("饭点");
        ch |= Meal(o, "dfy.m1", "早饭", ref t.breakfast); ch |= Meal(o, "dfy.m2", "午饭", ref t.lunch);
        ch |= Meal(o, "dfy.m3", "晚饭", ref t.dinner); ch |= Meal(o, "dfy.m4", "夜宵", ref t.supper);
        string clash = Clash(t); o.Note(clash != "" ? clash : "错过的饭点算吃过，不补");
        o.Section("大肥鱼"); if (o.Button("叫她一下")) FishLife.Poke(); o.Note("她在吃饭时只抬眼看你");
        if (o.Button("厨房恢复默认")) { FishTune.ResetKitchen(); ch = true; } o.Note("只恢复这一页，书桌的不动");
        if (ch) FishBox.Changed(Panel.Side);
    }
}
