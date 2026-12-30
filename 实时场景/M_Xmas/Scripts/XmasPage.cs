using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>The music box in the scene while any of its pages is shown (the cooler's M_Xmas, the side screen's upright one): one box, one frame of letters a frame,
/// taken away when the last page closes (its memory freed, the sky's light put back).</summary>
public static class XmasBox
{
    static GameObject box; static int users, onCooler, onSide; static AmbientMode ambMode; static Color amb; static SphericalHarmonicsL2 probe; static DefaultReflectionMode refMode; static Texture refTex; static bool fog;
    public static XmasView View { get; private set; }
    public static XmasMotion Motion { get; private set; }
    public static void Acquire(Panel p) { if (p == Panel.Side) onSide++; else onCooler++; Acquire(); }
    public static void Release(Panel p) { if (p == Panel.Side) onSide = Mathf.Max(0, onSide - 1); else onCooler = Mathf.Max(0, onCooler - 1); Want(); Release(); }
    /// <summary>Which eyes the open pages need: the cooler's for its page (and for a lying side screen, which keeps the old crop), camera C for the upright side page; its targets freed when not wanted.</summary>
    static void Want() { if (!View) return; bool wide = PageList.SideWide; View.wantMain = onCooler > 0 || (onSide > 0 && wide); View.wantSide = onSide > 0 && !wide; if (!View.wantSide) View.FreeSide(); }
    static void Acquire()
    {
        if (users++ > 0 && box) { Want(); return; }
        var pf = Resources.Load<GameObject>("XmasBox"); if (!pf) { Debug.LogError("XmasBox: Resources/XmasBox.prefab is missing (XmasSetup.Build makes it)"); return; }
        // the box's light from the sky (the Blender file's world), as XmasSetup.Build set it for its own scene; put back when the last page closes
        ambMode = RenderSettings.ambientMode; amb = RenderSettings.ambientLight; probe = RenderSettings.ambientProbe; refMode = RenderSettings.defaultReflectionMode; refTex = RenderSettings.customReflectionTexture; fog = RenderSettings.fog;
        box = Object.Instantiate(pf); box.name = pf.name; View = box.GetComponentInChildren<XmasView>(true); Motion = box.GetComponentInChildren<XmasMotion>(true); XmasTune.I.Apply(View, Motion);
        Want();
        if (View && View.eye)
        {
            var c = View.eye.backgroundColor; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = c; var sh = new SphericalHarmonicsL2(); sh.AddAmbientLight(c); RenderSettings.ambientProbe = sh; RenderSettings.fog = false;
            if (View.sky) { RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = View.sky; }
            View.Draw();   // opened from App.LateUpdate the box would skip its own LateUpdate this frame: the first frame is drawn here
        }
    }
    static void Release()
    {
        if (users <= 0 || --users > 0) return;
        if (box) { box.SetActive(false); Object.Destroy(box); Resources.UnloadUnusedAssets(); }   // inactive at once: its targets freed, lights off, motion at rest
        box = null; View = null; Motion = null; XmasTune.Tick(true);
        RenderSettings.ambientMode = ambMode; RenderSettings.ambientLight = amb; RenderSettings.ambientProbe = probe; RenderSettings.defaultReflectionMode = refMode; RenderSettings.customReflectionTexture = refTex; RenderSettings.fog = fog;
    }
    /// <summary>A part of the letters (x0, width in the cooler's 2240 x 1080 pixels; all of its height) onto a page, the bytes as they are.</summary>
    public static void Blit(RenderTexture screen, float x0 = 0, float w = 2240)
    {
        XmasTune.Tick();
        if (View && View.Screen) { bool s = GL.sRGBWrite; GL.sRGBWrite = false; Graphics.Blit(View.Screen, screen, new Vector2(w / 2240f, 1), new Vector2(x0 / 2240f, 0)); GL.sRGBWrite = s; }   // Screen holds the final bytes; screen is sRGB in this linear project
        else { var a = RenderTexture.active; RenderTexture.active = screen; GL.Clear(false, true, Color.black); RenderTexture.active = a; }
    }
}

/// <summary>The Christmas music box as a live page of the cooler: the letters of XmasBox (XmasView.Screen, 2240 x 1080) are the page.
/// It lives in Assets/Xmas3D; 辉叶 finds the page by itself (PageList), nothing else changes.</summary>
public class XmasPage : Page
{
    bool open;
    XmasView view => XmasBox.View; XmasMotion motion => XmasBox.Motion;
    public override string Name => "M_Xmas";
    public override bool Fits(Panel p) => p == Panel.Cooler;
    public override string Thumb => Resources.Thumb("水冷屏", "M_Xmas.jpg");   // a frame of the live page
    public override void Open(Panel p) { Close(); XmasBox.Acquire(Panel.Cooler); open = true; }
    public override void Draw(RenderTexture screen) => XmasBox.Blit(screen);
    static string Pct(float v) => Mathf.RoundToInt(v * 100) + "%";
    /// <summary>Its options in 辉叶's window (under the cooler's options while this page is shown).</summary>
    public override void Options(PageOptions o)
    {
        var t = XmasTune.I; bool ch = false;
        o.Section("M_Xmas · 星");
        int m = t.starMode; if (o.Choice("星", new[] { "竖转", "平转", "不转" }, ref m)) { t.starMode = m; ch = true; }
        o.Note(t.starMode == 0 ? "竖转：绕竖轴整圈转，侧面会变成一条线" : t.starMode == 1 ? "平转：正面朝外，像风车一样打转" : "不转：星停住，只有星光慢慢呼吸");
        if (t.starMode < 2) { ch |= o.Amount("xm.spin", "转速", ref t.starSpin, 10, 120, v => Mathf.RoundToInt(v) + "°/秒"); o.Note("每秒转过的角度，360° 是一整圈"); }
        ch |= o.Amount("xm.glow", "星光", ref t.starGlow, .5f, 2.5f, v => "×" + v.ToString("0.0")); o.Note("星周围辉光的强弱");
        ch |= o.Toggle("小光点", ref t.sparkOn);
        o.Note(!t.sparkOn ? "关掉：星旁边不冒小点" : t.starMode == 0 ? "星转到正面闪一下时，旁边冒出几个金色小点（. + *）" : "星旁边不时冒出几个金色小点（. + *），跟着星光的明暗走");
        if (t.sparkOn) { ch |= o.Amount("xm.spark", "数量", ref t.sparkCount, 2, 12, v => Mathf.RoundToInt(v) + " 个"); o.Note("每次最多冒几个小点"); }
        o.Section("观看位置");
        ch |= o.Amount("xm.yaw", "左右", ref t.viewYaw, -8, 8, v => (v > .5f ? "右 " : v < -.5f ? "左 " : "") + Mathf.Abs(Mathf.RoundToInt(v)) + "°");
        ch |= o.Amount("xm.pitch", "上下", ref t.viewPitch, -8, 4, v => (v > .5f ? "高 " : v < -.5f ? "低 " : "") + Mathf.Abs(Mathf.RoundToInt(v)) + "°");
        o.Note("按你坐的位置把视点挪一点，透视跟着变，盒子仍贴着屏；偏得越多，屏幕边上的字越会被拉长；抬高超过 4° 星星会被屏顶切掉");
        if ((t.viewYaw != 0 || t.viewPitch != 0) && o.Button("回到正中")) { t.viewYaw = t.viewPitch = 0; ch = true; }
        o.Section("场景转盘");
        float lim = Mathf.Min(10, 15 - Mathf.Abs(t.viewYaw)); t.turn = Mathf.Clamp(t.turn, -lim, lim);
        ch |= o.Amount("xm.turn", "转角", ref t.turn, -lim, lim, v => (v > .5f ? "往左 " : v < -.5f ? "往右 " : "") + Mathf.Abs(Mathf.RoundToInt(v)) + "°");
        o.Note("整座塔连同房间和星绕中轴转一点，换个面朝你；冷杉、冰湖、小人不动。和左右视角加起来不超过 15°，再多塔背后的隔墙会露出来");
        o.Section("雪");
        ch |= o.Amount("xm.snow", "雪量", ref t.snow, 0, 800, v => Mathf.RoundToInt(v) + " 片"); o.Note("水晶盒里同时飘着多少片雪，0 是不下雪");
        ch |= o.Amount("xm.fall", "下落", ref t.fall, .1f, .6f, v => v.ToString("0.00")); o.Note("雪往下落的快慢（米/秒）");
        o.Section("旁边冷杉的彩灯");
        ch |= o.Toggle("闪烁", ref t.firOn); o.Note(t.firOn ? "每盏灯各闪各的，亮的时候变成 o 和 @" : "关掉：灯一直亮着，不闪");
        if (t.firOn) { ch |= o.Amount("xm.fir", "暗到", ref t.firDim, .1f, .95f, Pct); o.Note("灯不亮时的亮度，越小闪得越明显"); ch |= o.Amount("xm.firp", "节奏", ref t.firPeriod, 1, 20, v => v.ToString("0.0") + " 秒"); o.Note("每盏灯多久亮一下，最长 20 秒"); }
        o.Section("塔上的灯带");
        ch |= o.Toggle("往上爬", ref t.garOn); o.Note(t.garOn ? "一串亮点顺着螺旋灯带往上爬" : "关掉：灯带一直亮着，不动");
        if (t.garOn) { ch |= o.Amount("xm.gar", "暗到", ref t.garDim, .1f, .95f, Pct); o.Note("没被亮点扫到的灯有多暗"); ch |= o.Amount("xm.garp", "节奏", ref t.garPeriod, 1, 6, v => v.ToString("0.0") + " 秒"); o.Note("亮点爬得快慢，越小越快"); }
        o.Section("圣诞老人");
        ch |= o.Toggle("飞过月亮", ref t.santa); o.Note("麋鹿拉着雪橇，不定时从月亮前飞过");
        if (t.santa) { ch |= o.Amount("xm.gap", "间隔", ref t.gap, 30, 300, v => Mathf.RoundToInt(v) + " 秒"); o.Note("两次起飞之间大约隔多久"); if (o.Button("现在飞一趟") && motion) motion.SantaNow(); }
        o.Section("流星");
        ch |= o.Toggle("流星", ref t.meteorOn); o.Note(t.meteorOn ? "偶尔有一颗流星划过塔右边的夜空，被塔和冷杉挡住的那段不画" : "关掉：不出流星");
        if (t.meteorOn)
        {
            ch |= o.Amount("xm.mgap", "间隔", ref t.meteorGap, 5, 120, v => "约 " + Mathf.RoundToInt(v) + " 秒"); o.Note("平均多久来一颗；圣诞老人在飞的时候不出");
            ch |= o.Amount("xm.mtail", "尾巴", ref t.meteorTail, 3, 14, v => Mathf.RoundToInt(v) + " 格"); o.Note("头是 *，尾巴顺着飞的方向画成 / 或 \\，越往后越暗");
            if (o.Button("现在来一颗") && motion) motion.MeteorNow();
            o.Note("圣诞老人正在飞的话，等他飞完再来");
        }
        o.Section("冰湖反光");
        ch |= o.Toggle("闪光点", ref t.glintOn); o.Note(t.glintOn ? "冰面上不时有一格闪一下，很快就灭；溜冰的人身上不闪，塔脚前那圈暗冰很少闪" : "关掉：冰面不闪");
        if (t.glintOn) { ch |= o.Amount("xm.glint", "多少", ref t.glintCount, 1, 12, v => "同时约 " + Mathf.RoundToInt(v) + " 个"); o.Note("同一时间冰面上大约有几处在闪"); }
        ch |= o.Toggle("光带", ref t.sheenOn); o.Note(t.sheenOn ? "一道很淡的月光从冰湖后面慢慢移到前面，约 18 秒一趟" : "关掉：冰面上没有移动的光带");
        if (t.sheenOn) { ch |= o.Amount("xm.sheen", "强弱", ref t.sheenGain, .1f, 1, Pct); o.Note("调太亮冰面上的字会变密"); }
        o.Section("房间里的人");
        ch |= o.Toggle("走动", ref t.walkOn); o.Note(t.walkOn ? "二楼主妇在餐桌和屋子另一头之间来回走，一楼厨师在灶台和备餐台之间来回走；厨师的白衣会画得亮一些" : "关掉：人都站在原地");
        if (t.walkOn) { ch |= o.Amount("xm.walkp", "停留", ref t.walkPause, 1, 15, v => Mathf.RoundToInt(v) + " 秒"); o.Note("走到一头停几秒再往回走"); }
        o.Section("餐桌上的热气");
        ch |= o.Toggle("冒热气", ref t.steamOn); o.Note(t.steamOn ? "一楼灶台上的汤锅和二楼餐桌上的烤肉各冒一缕白汽，用 ~ : . 往上飘，越往上越淡" : "关掉：没有白汽");
        if (t.steamOn) { ch |= o.Amount("xm.steam", "浓淡", ref t.steam, .3f, 3, v => "×" + v.ToString("0.0")); o.Note("白汽多少，越大字越密、越亮"); }
        o.Section("湖雾和火光");
        ch |= o.Amount("xm.mist", "湖雾流速", ref t.mist, 0, 3, v => "×" + v.ToString("0.0")); o.Note("冰湖上雾气飘动的快慢，0 是不动");
        ch |= o.Amount("xm.fire", "火光闪烁", ref t.fire, 0, 1, Pct); o.Note("壁炉、灶台和烛光跳动的幅度");
        o.Section("画面刷新");
        int fi = t.fps == 30 ? 2 : t.fps == 20 ? 1 : 0; if (o.Choice("每秒", new[] { "15 帧", "20 帧", "30 帧" }, ref fi)) { t.fps = fi == 2 ? 30 : fi == 1 ? 20 : 15; ch = true; }
        o.Note("帧数越高动得越顺，显卡占用也越高：30 帧大约是 15 帧的两倍");
        if (o.Button("M_Xmas 恢复默认")) { XmasTune.Reset(); t = XmasTune.I; ch = true; }
        if (ch) { XmasTune.Changed(); t.Apply(view, motion); }
    }
    public override void Close() { if (open) XmasBox.Release(Panel.Cooler); open = false; }
}

/// <summary>M_Xmas upright on the side screen (480 x 1920): camera C's own letters (XmasView.SideScreen, 1:1), the same box and moment as the cooler.
/// Lying side screen or no camera C (prefab not rebuilt): the old column of the cooler's letters round the tower, scaled up (DrawCrop).</summary>
public class XmasSidePage : Page
{
    bool open;
    public static float CentreX = 1170;   // the column's centre in the cooler's pixels (the tower's axis and its star)
    public override string Name => "M_Xmas · 竖版";
    public override bool Fits(Panel p) => p == Panel.Side && !PageList.SideWide;
    public override string Thumb => Resources.Thumb("侧屏", "M_Xmas · 竖版.jpg");
    public override void Open(Panel p) { Close(); XmasBox.Acquire(Panel.Side); open = true; if (XmasBox.View && XmasBox.View.Screen) XmasBox.View.Screen.filterMode = FilterMode.Bilinear; }   // scaled up: smooth (the cooler's own copy is 1:1, unchanged)
    public static int TopSky = 300;   // the crop: a band of plain night sky on top for the readings
    public override void Draw(RenderTexture screen)
    {
        var v = XmasBox.View;
        if (v && v.SideScreen && !PageList.SideWide)
        {
            XmasTune.Tick(); var t = XmasTune.I;
            v.noSnow = t.skySnow && t.hudNoSnow ? NoSnow() : null;
            bool s = GL.sRGBWrite; GL.sRGBWrite = false; Graphics.Blit(v.SideScreen, screen); GL.sRGBWrite = s;   // camera C, 1:1: the final bytes (screen is sRGB in this linear project)
            return;
        }
        DrawCrop(screen);   // side screen lying, or no camera C
    }
    readonly List<Rect> keepOut = new(); Hud keepFor; int keepVer = -1; Matrix4x4 keepAt; float keepUntil;
    /// <summary>per HUD group the GraphItem boxes joined, +24 px left and right, +18 px up and down, in screen px by Hud.place (last frame's boxes; looked at once a second).</summary>
    List<Rect> NoSnow()
    {
        var h = App.I ? App.I.outputs[1].hud : null; if (h?.t == null) { keepOut.Clear(); return keepOut; }
        if (h == keepFor && h.version == keepVer && h.place == keepAt && Time.unscaledTime < keepUntil) return keepOut;
        keepFor = h; keepVer = h.version; keepAt = h.place; keepUntil = Time.unscaledTime + 1; keepOut.Clear(); var g = new Dictionary<string, Rect>(); int i = 0;
        foreach (var it in h.t.items)
        {
            i++; if (it.hide || it.type != "GraphItem" || it.box.width <= 0) continue;
            Vector3 a = h.place.MultiplyPoint(it.box.min), b = h.place.MultiplyPoint(it.box.max); var q = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            string k = it.group != "" ? it.group : "#" + i; g[k] = g.TryGetValue(k, out var r0) ? Rect.MinMaxRect(Mathf.Min(r0.xMin, q.xMin), Mathf.Min(r0.yMin, q.yMin), Mathf.Max(r0.xMax, q.xMax), Mathf.Max(r0.yMax, q.yMax)) : q;
        }
        foreach (var r in g.Values) keepOut.Add(Rect.MinMaxRect(r.xMin - 24, r.yMin - 18, r.xMax + 24, r.yMax + 18));
        return keepOut;
    }
    /// <summary>The fallback: the column of the cooler's letters round the tower (its width a quarter of its height), scaled up, and snow letters in the sky band.</summary>
    void DrawCrop(RenderTexture screen)
    {
        XmasTune.Tick(); var v = XmasBox.View; var a = RenderTexture.active; RenderTexture.active = screen;
        GL.Clear(false, true, new Color(22 / 255f, 37 / 255f, 35 / 255f).linear);   // the night as the letters' sky reads near the band (#142121 plus their faint glow), stored as those bytes in the sRGB page
        if (v && v.Screen)
        {
            int top = Mathf.Clamp(TopSky, 0, screen.height - 1); float h = screen.height - top, w = Mathf.Min(1080f * screen.width / h, 2240), x0 = Mathf.Clamp(CentreX - w / 2, 0, 2240 - w);   // the column keeps the shape of what is left of the screen
            bool s = GL.sRGBWrite; GL.sRGBWrite = false; GL.PushMatrix(); GL.LoadPixelMatrix(0, screen.width, screen.height, 0);
            Graphics.DrawTexture(new Rect(0, top, screen.width, h), v.Screen, new Rect(x0 / 2240f, 0, w / 2240f, 1), 0, 0, 0, 0);
            if (top > 0 && v.Glyphs) Snow(screen.width, top, screen.width / w);   // the sky band snows too
            GL.PopMatrix(); GL.sRGBWrite = s;
        }
        RenderTexture.active = a;
    }
    // falling snow letters (* + .) in the sky band, on the letters' own grid (cells 8 x 18 scaled like the column), as many as the sky's snow (about 3 % of the cells)
    static Material glyphAdd; static Vector4[] flakes; static System.Random rnd = new(7);
    void Snow(int width, int top, float scale)
    {
        if (!glyphAdd) { var sh = XmasBox.View.glyphAdd ? XmasBox.View.glyphAdd : Resources.Shader("Xmas3D/GlyphAdd"); if (!sh) return; glyphAdd = new Material(sh) { hideFlags = HideFlags.DontSave }; }
        float cw = 8 * scale, ch = 18 * scale; int cols = Mathf.Max(1, (int)(width / cw)), rows = Mathf.Max(1, (int)(top / ch)); int n = Mathf.Max(1, Mathf.RoundToInt(cols * rows * .03f * Mathf.Clamp(XmasTune.I.snow / 380f, 0, 2.5f)));
        if (flakes == null || flakes.Length != n) { flakes = new Vector4[n]; for (int i = 0; i < n; i++) flakes[i] = NewFlake(cols, rows, true); }
        float fall = 2.2f * XmasTune.I.fall / .28f * Time.deltaTime;   // rows a second, like the box's snow on the cooler
        for (int i = 0; i < n; i++)
        {
            var f = flakes[i]; f.y += fall * (.8f + .4f * (f.w % 1)); if (f.y >= rows) f = NewFlake(cols, rows, false); flakes[i] = f;
            int g = f.z < .35f ? 9 : f.z < .60f ? 7 : 1; float bri = (.62f + .38f * (f.w % 1)) * .78f * (g == 1 ? .9f : 1);
            Graphics.DrawTexture(new Rect(Mathf.Floor(f.x) * cw, Mathf.Floor(f.y) * ch, cw, ch), XmasBox.View.Glyphs, new Rect(g * 8 / 160f, 0, 8 / 160f, 1), 0, 0, 0, 0, new Color(205 / 255f * bri, 252 / 255f * bri, 232 / 255f * bri, 1), glyphAdd);
        }
    }
    static Vector4 NewFlake(int cols, int rows, bool anywhere) => new((float)rnd.NextDouble() * cols, anywhere ? (float)rnd.NextDouble() * rows : -(float)rnd.NextDouble() * 2, (float)rnd.NextDouble(), (float)rnd.NextDouble());   // column, row, which letter, brightness and speed
    /// <summary>Its options in 辉叶's window (under the side screen's options while this page is shown).</summary>
    public override void Options(PageOptions o)
    {
        var t = XmasTune.I; bool ch = false;
        o.Section("M_Xmas · 竖版");
        ch |= o.Toggle("实时画面", ref t.sideLive); o.Note(t.sideLive ? "副屏用自己的相机实时画这座塔，和水冷屏同一个场景、一起动" : "关掉：副屏停在现在这一帧，几乎不占显卡");
        if (t.sideLive)
        {
            int r = Mathf.Clamp(t.sideRate, 0, 1); if (o.Choice("帧率", new[] { "跟水冷屏一样", "减半" }, ref r)) { t.sideRate = r; ch = true; }
            o.Note(r == 0 ? "和水冷屏同样的帧数（M_Xmas 页「画面刷新」里设的），每画一帧显卡多花约 2 毫秒" : "隔一帧画一次，显卡少花一半，星转起来会有点顿");   // 2 ms: the plan's estimate (1.8-2.6) until XmasSetup.Cost() "side only" is measured
        }
        ch |= o.Toggle("夜空下雪", ref t.skySnow); o.Note(t.skySnow ? "读数那块夜空也下雪，到星附近和盒子里的雪接上" : "关掉：读数那块夜空不下雪，盒子里的雪照旧");
        if (t.skySnow)
        {
            ch |= o.Amount("xs.sky", "夜空雪量", ref t.skyAmount, .5f, 2, v => "×" + v.ToString("0.0")); o.Note("×1.0 和盒子里的雪一样密；总雪量在水冷屏 M_Xmas 页的「雪量」里调");
            ch |= o.Toggle("读数旁不落雪", ref t.hudNoSnow); o.Note(t.hudNoSnow ? "雪落到读数跟前就不画，免得被看成标点或笔画" : "关掉：雪照样从读数上落过去");
        }
        ch |= o.Toggle("冰面倒影", ref t.sideIce); o.Note(t.sideIce ? "最底下三行冰面映出塔基的倒影，显卡每帧多花约 1 毫秒" : "关掉：冰面是暗色，不映倒影");   // 1 ms: estimate (0.3-1.6) until measured
        ch |= o.Amount("xs.star", "星光", ref t.sideStar, .3f, 1.5f, v => "×" + v.ToString("0.0")); o.Note("副屏上的星比水冷屏大，辉光显得更亮；刺眼就调低，水冷屏不受影响");
        if (o.Button("副屏恢复默认")) { XmasTune.ResetSide(); t = XmasTune.I; ch = true; }
        o.Note("只恢复上面这几项，水冷屏的设置不动");
        if (ch) { XmasTune.Changed(); t.Apply(XmasBox.View, XmasBox.Motion); }
    }
    public override void Close() { if (open) XmasBox.Release(Panel.Side); open = false; }
}
