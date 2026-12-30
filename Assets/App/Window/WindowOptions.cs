using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>Right side: options of what is chosen. Nothing chosen: options of the screen. And the two other pages.</summary>
public partial class Window
{
    static readonly string[] Swatch = { "theme", "#f3e6cc", "#ffffff", "#9aa39a", "#141814", "#ffa64d", "#e8742a", "#e0463a", "#ffd24a", "#a8d45a", "#3fbf7f", "#37c6d0", "#4a9dff", "#a08cff" };
    float InR => InX + InW - 10;   // right edge of the controls
    void BigName(string a, string b) { T(Cut(a, 20, InW - 10), InX, Top + 22, 20, White, 0, true); if (b != "") T(Cut(b, 13.5f, InW), InX, Top + 46, 13.5f, Grey); }
    void Section(string s, float y) { float w = Pen.Width(s, Fonts.Get("Noto Sans SC", true), 13); T(s, InX, y, 13, Bar, 0, true); Pen.Box(InX + w + 10, y - 5, InW - 20 - w, 1, Line); }
    void Word(string s, float y) => T(s, InX, y, 14.5f, White);
    static string Percent(float v) => Mathf.RoundToInt(v * 100) + "%";
    bool Toggle(string s, float y, ref bool v) { Word(s, y); if (!Switch(InR, y - 14, v)) return false; v = !v; A.Changed(); return true; }
    bool Amount(string id, string s, float y, ref float v, float a, float b, Func<float, string> show = null) { Word(s, y); return Slider(id, InX + 88, y - 5, 130, ref v, a, b, show ?? Percent); }
    /// <summary>Colours in two rows; the first is the colour of the theme.</summary>
    float Colours(string now, float y, Action<string> set)
    {
        var key = (now ?? "").Split(':')[0]; for (int i = 0; i < Swatch.Length; i++) { float x = InX + i % 7 * 38, cy = y + i / 7 * 38; Fill(x, cy, 28, 28, 14, i == 0 ? A.LookFor(O).theme : H(Swatch[i])); if (i == 0) T("主", x + 14, cy + 19, 12, Ink, .5f, true); if (Swatch[i] == "#141814") Edge(x, cy, 28, 28, 14, Grey, 1); if (key == Swatch[i]) Edge(x - 4, cy - 4, 36, 36, 18, White, 2); if (Click(x, cy, 28, 28)) { Begin(); set(Swatch[i]); } } return y + 84;
    }

    // ---------- the screen ----------
    float optionsHeight = 900;
    /// <summary>Page.Options draws through this, in the column's rhythm (y: the last row's base line; gap: room before the next row).</summary>
    class PageRows : PageOptions
    {
        readonly Window w; public float y, gap; public PageRows(Window w) { this.w = w; }
        float Next(float g) { y += gap; gap = g; return y; }
        public void Section(string s) { y += 42; gap = 34; w.Section(s, y); }
        public void Note(string s) { y += Mathf.Min(gap, 28) - 18; gap = 38; foreach (var l in Fold(s)) w.T(l, w.InX, y += 18, 12.5f, Grey); }   // close under the row it explains, in as many lines as it needs
        readonly Dictionary<string, List<string>> folded = new();
        List<string> Fold(string s)
        {
            if (folded.TryGetValue(s, out var r)) return r; r = folded[s] = new();
            while (s != "") { int n = s.Length; while (n > 1 && (Pen.Width(s[..n], w.text, 12.5f) > InW - 10 || n < s.Length && Together(s[n - 1], s[n]))) n--; r.Add(s[..n]); s = s[n..].TrimStart(); }
            return r;
        }
        static bool Together(char a, char b) => a > ' ' && a < 128 && b > ' ' && b < 128 || "，。；：、！？）」".Contains(b) || "（「".Contains(a);   // no break inside a word, none before a comma
        public bool Toggle(string s, ref bool on) => w.Toggle(s, Next(38), ref on);
        public bool Amount(string id, string s, ref float v, float a, float b, Func<float, string> show = null) => w.Amount("page." + id, s, Next(36), ref v, a, b, show);
        public bool Choice(string s, string[] n, ref int v) { float yy = Next(40); w.Word(s, yy); return w.Choice(n, w.InR, yy, ref v); }
        public bool Button(string s) { float yy = Next(44); return w.Small(s, w.InX, yy - 21, InW - 10, true); }
    }
    PageRows pageRows;
    void ScreenOptions()
    {
        var o = O; var s = o.set; BigName(screen == 0 ? "水冷屏" : "副屏", o.page != null ? o.page.Name : s.hud);
        Area("opt" + screen, InX - 4, Top + 62, InW + 4, Bottom - Top - 62, optionsHeight, y0 =>
        {
            float y = y0 + 18; Section("文字风格", y); y += 34; Word("字体", y); T(Cut(s.font == "" ? "跟随背景" : s.font, 13.5f, 110), InR - 64, y, 13.5f, Grey, 1); if (Small("换", InR - 54, y - 21, 54, true)) PickFont(n => { s.font = n; A.Changed(); }); y += 26; Colours(s.colour == "" ? "theme" : s.colour, y, c => { candidate = null; s.colour = c == "theme" ? "" : c; A.Changed(); }); y += 104; Word("所有文字大小", y); if (H_ != null) { if (Hold("A－", InR - 108, y - 22, 52, 32)) AllText(1 / 1.05f); if (Hold("A＋", InR - 52, y - 22, 52, 32)) AllText(1.05f); } y += 42; Amount("glow", "辉光", y, ref s.glow, 0, 2); y += 36; Amount("hz", "整体缩放", y, ref s.hudZoom, .5f, 1.5f);
            y += 42; Section("显示的组件", y); y += 14;
            if (o.hud != null)
            {
                var gs = Items.Where(i => i.type is not ("GraphAnimation" or "GraphImage")).GroupBy(Key).Where(g => g.Any(i => i.type != "Box")).ToList(); for (int i = 0; i < gs.Count; i++, y += 32) { var first = gs[i].First(); bool shown = gs[i].Any(q => !q.hide); if (Over(InX, y, InW - 10, 30)) Fill(InX, y, InW - 10, 30, 8, Field); T(Cut(NameOf(first), 14, 190), InX + 10, y + 20, 14, shown ? White : Grey); if (Switch(InR - 6, y + 6, shown)) { Begin(); foreach (var q in gs[i]) q.hide = shown; Touch(); } else if (Click(InX, y, 210, 30)) Select(first); }
                y += 8; if (s.edited) { if (Small("还原模板", InX, y, InW - 10, true)) { Select(null); undo.Clear(); redo.Clear(); A.ShowHud(o, s.hud); } y += 40; }
            }
            else { T("从左边拖组件进来，", InX, y + 20, 13, Grey); T("或者选一个模板。", InX, y + 40, 13, Grey); y += 54; }
            var scene = o.page as ScenePage; if (o.page != null && o.page.ShowsHour)
            {
                y += 24; Section("光线", y); y += 34; Word("时间", y); float hour = S.hourLoop ? Hours.Loop(S.loopMinutes) : S.hour < 0 ? Hours.Now : S.hour; int real = S.hourLoop ? 2 : S.hour < 0 ? 0 : 1; if (Choice(new[] { "实时", "固定", "循环" }, InR, y, ref real)) { S.hourLoop = real == 2; S.hour = real == 0 ? -1 : hour; } y += 40; const float hw = InW - 66;
                for (int i = 0; i < 48; i++) { var l = Hours.At(i / 2f); var c = l.skyHigh * 1.6f + l.glow * .12f; Pen.Box(InX + i * hw / 48f, y + 6, hw / 48f + .5f, 6, new Color(1 - Mathf.Exp(-c.x * 1.6f), 1 - Mathf.Exp(-c.y * 1.6f), 1 - Mathf.Exp(-c.z * 1.6f)).gamma); } if (Slider("hour", InX, y - 5, hw, ref hour, 0, 23.99f, v => $"{(int)v:00}:{(int)(v % 1 * 60):00}")) { S.hour = hour; S.hourLoop = false; }   // dragging the hour fixes it
                y += 46; if (S.hourLoop) { if (Amount("loop", "一圈", y, ref S.loopMinutes, 1, 120, v => Mathf.RoundToInt(v) + " 分")) S.loopMinutes = Mathf.Round(S.loopMinutes); y += 36; } if (scene is { WallLamp: true }) { Word("墙灯", y); T(Wall.Colours[S.wallColour].name, InR, y, 13.5f, Grey, 1); y += 14; for (int i = 0; i < Wall.Colours.Length; i++) { float x = InX + i * 33; var (_, a, b) = Wall.Colours[i]; Color C(int v) => new((v >> 16) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f); Pen.Box(x, y, 26, 26, i == 0 ? H("#5E7F92") : C(a), i == 0 ? H("#C9A36A") : C(b), true); if (i == S.wallColour) Edge(x - 3, y - 3, 32, 32, 5, White, 2); if (Click(x, y, 26, 26)) { S.wallColour = i; A.Changed(); } } y += 58; Amount("wb", "墙灯亮度", y, ref S.wallBright, .2f, 1.8f); y += 36; } y += 6;
            }
            if (o.page is { ShowsRain: true } || scene != null)
            {
                Section(scene != null ? "风、雨和雾气" : "雨", y); y += 34; if (scene != null) { Amount("wind", "屋里叶子", y, ref S.wind, 0, 2); y += 36; Amount("wsw", "墙里植物", y, ref S.wallSway, 0, 2); y += 38; Toggle("墙里植物跟着天气的风", y, ref S.swayWeather); } if (o.page.ShowsRain) { if (scene != null) y += 40; Word("下雨", y); int rl = S.rainLook; if (Choice(new[] { "跟着天气", "一直下雨", "不下雨" }, InR, y, ref rl)) S.rainLook = rl; if (S.rainLook == 1) { y += 40; Amount("rain", "雨的大小", y, ref S.rainAmount, .1f, 1); } else if (S.rainLook == 0 && !S.weather) { y += 28; T("先在“设置”里打开天气", InX, y, 12.5f, Grey); } } if (scene is { ShowsHaze: true }) { y += 40; Amount("haze", "尘埃雾气", y, ref S.haze, 0, 2); }
            }
            if (o.page != null) { pageRows ??= new PageRows(this); pageRows.y = y; pageRows.gap = 0; o.page.Options(pageRows); y = pageRows.y; }   // the page's own options
            y += 42; Section("自动切换背景", y); y += 36; Choice(new[] { "不切换", "按顺序", "随机" }, InR, y, ref s.play); if (s.play > 0) { y += 40; Amount("min", "每隔", y, ref s.minutes, 1, 120, v => Mathf.RoundToInt(v) + " 分"); y += 28; T(s.list.Count == 0 ? "在左边打勾，只在打勾的背景里换" : "在打勾的 " + s.list.Count + " 个背景里切换", InX, y, 12.5f, Grey); if (lib != 0 && Small("去打勾", InR - 70, y + 10, 70, true)) lib = 0; if (lib != 0) y += 36; }
            y += 42; Section("画面", y); y += 34; Amount("br", "亮度", y, ref s.bright, .1f, 1); y += 42; Word("滤镜", y); Choice(new[] { "无", "雨水", "烟雾" }, InR, y, ref s.filter); if (s.filter > 0) { y += 40; Amount("fs", "滤镜强度", y, ref s.filterStrength, .05f, 1); } y += 42; Toggle("左右镜像", y, ref s.mirror); y += 38; Toggle("上下颠倒", y, ref s.turn);
            if (screen == 0)
            {
                y += 38; if (Toggle("左右两面放不同内容", y, ref s.split) && s.split && o.right == null) A.ShowRight(o, A.For(o.panel).Where(p => p is FilePage && p != o.page).Select(p => p.Name).FirstOrDefault());
                if (s.split) { y += 36; T(o.page is FilePage ? "右面：" + Cut(o.right?.Name ?? "", 13, 130) : "只支持视频或图片背景", InX, y, 13, Grey); if (o.page is FilePage && Small("换", InR - 54, y - 20, 54, true)) { var l = A.For(o.panel).Where(p => p is FilePage).Select(p => p.Name).ToArray(); Choose("右面放什么", l.Select(q => (q, "", false)), i => A.ShowRight(o, l[i])); } }
            }
            optionsHeight = y + 30 - y0;
        });
    }

    /// <summary>All letters larger or smaller, each where it stands.</summary>
    void AllText(float q)
    {
        if (pressed) Begin(); foreach (var g in Items.Where(i => i.type == "GraphItem").GroupBy(Key).ToList()) { var n = g.Where(i => i.role == "value").ToList(); if (n.Count > 0) Grow(n, g.FirstOrDefault(i => i.role == "name"), q); foreach (var i in g) if (!n.Contains(i)) i.fontConfig.size *= q; } Touch();
    }
    /// <summary>Size of some letters: minus, number (click to type), plus. Returns true when it was changed.</summary>
    bool Size(string id, string label, float y, List<Hud.Item> l, Action<float> set)
    {
        float now = l.Max(i => i.fontConfig.size), x = InR - 148, to = now; Word(label, y); if (Hold("－", x, y - 22, 40, 32)) to = now - Mathf.Max(1, Mathf.Round(now * .03f)); if (Hold("＋", x + 108, y - 22, 40, 32)) to = now + Mathf.Max(1, Mathf.Round(now * .03f));
        bool on = field?.id == id; Fill(x + 44, y - 22, 60, 32, 8, Field); if (on) Edge(x + 44, y - 22, 60, 32, 8, Bar); T(on ? typed + "|" : Mathf.RoundToInt(now).ToString(), x + 74, y, 15, White, .5f, true); if (Click(x + 44, y - 22, 60, 32)) { Begin(); Type(id, "", t => { if (float.TryParse(t, out var v) && v >= 5 && v <= 2000) set(v); }); }
        if (to == now) return false; if (pressed) Begin(); set(Mathf.Clamp(to, 5, 2000)); return true;
    }
    /// <summary>New size for the number of a component. A number under its name keeps its upper edge, one beside its name keeps its base line; several numbers (the digits of the time) grow together.</summary>
    static void Grow(List<Hud.Item> l, Hud.Item name, float q)
    {
        if (l.Count > 1 && l.All(i => Mathf.Abs(i.posY - l[0].posY) < 1)) { var b = Bound(l); if (b.width <= 0) b = new Rect(l.Min(i => i.posX), l.Min(i => i.posY), 0, 0); foreach (var i in l) Parts.Scale(i, b.xMin, b.yMin, q); } else foreach (var i in l) { bool under = l.Count == 1 && name != null && !name.hide && name.box.yMax < i.box.center.y; if (under && i.fontConfig.plain) i.posY += i.fontConfig.size * (q - 1) * .74f; i.fontConfig.size *= q; }   // numbers in rows (weather): each grows where it is
    }

    // ---------- one component ----------
    void PartOptions()
    {
        var l = sel; var f = l[0]; BigName(inner != null ? inner + " · " + (f.role switch { "name" => "名称", "value" => "数字", "unit" => "单位", "bar" => "图形", _ => "内容" }) : NameOf(f), ""); Area("part", InX - 4, Top + 36, InW + 4, Bottom - 130 - Top - 36, partHeight, y0 => partHeight = PartFields(l, y0 + 14) - y0 + 16); Buttons(l);
    }
    float partHeight;
    float PartFields(List<Hud.Item> l, float y)
    {
        static bool Live(Hud.Item i) => i.m_data.DataName is not ("" or "StaticText"); var value = l.FirstOrDefault(Live); bool several = l.Where(Live).Select(i => i.m_data.DataName).Distinct().Count() > 1; var words = l.FirstOrDefault(i => i.type == "GraphItem" && i.m_data.DataName == "StaticText" && (i.role != "unit" || l.Count == 1)); var unit = l.Where(i => i.role == "unit").ToList();
        if (value != null && !several) { T("显示什么", InX, y, 13, Grey); y += 10; Fill(InX, y, InW - 10, 40, 8, Field); if (Over(InX, y, InW - 10, 40)) Edge(InX, y, InW - 10, 40, 8, Bar); T(Cut(Readings.Name(value.m_data.DataName), 15, 130), InX + 12, y + 26, 15, White, 0, true); T(Readings.Show(value.m_data.DataName) + "  ›", InR - 12, y + 26, 14, Grey, 1); if (Click(InX, y, InW - 10, 40)) { var c = l.ToList(); PickData(n => SetData(c, n)); } y += 66; }
        if (words != null) { bool isName = words.role == "name" && value != null; T(isName ? "名称" : "文字", InX, y, 13, Grey); if (isName && Switch(InR, y - 14, !words.hide)) { Begin(); words.hide = !words.hide; Touch(); } y += 10; if (!words.hide) { var w0 = words; TextBox("word", words.m_data.ValueWithUnit, InX, y, InW - 10, s => SetText(w0, s)); y += 44; } y += 18; }
        var num0 = l.FirstOrDefault(i => i.role == "value" && i.type == "GraphItem"); if (num0 != null && (unit.Count > 0 || Parts.Unit(num0.m_data.DataName) != "")) { Word("显示单位", y); bool shown = unit.Count > 0 ? !unit[0].hide : num0.m_data.ShowUnit; if (Switch(InR, y - 14, shown)) { Begin(); if (unit.Count > 0) foreach (var u in unit) u.hide = shown; else num0.m_data.ShowUnit = !shown; Touch(); } y += 36; }
        // colour and font go to the number and its drawing; the name keeps its own
        bool core(Hud.Item i) => i.role is "value" or "bar"; var main = l.Any(core) ? l.Where(core).ToList() : l.ToList(); var c0 = main[0];
        var letters = l.Where(i => i.type == "GraphItem").ToList(); if (letters.Count > 0) { Section("字体和大小", y); y += 34; var ft = (num0 ?? letters[0]).fontConfig; T(Cut(ft.name is "theme" or "" ? "跟随主题" : ft.name, 14.5f, 180), InX, y, 14.5f, White); if (Small("换", InR - 54, y - 21, 54, true)) { var t = num0 != null ? letters.Where(i => i.role == "value").ToList() : letters; PickFont(n => { Begin(); foreach (var i in t) i.fontConfig.name = n == "" ? "theme" : n; Touch(); }); }
            // sizes: the number and its name on their own
            var named = letters.Where(i => i.role == "name").ToList(); var numbers = letters.Where(i => i.role == "value").ToList(); var title = named.FirstOrDefault(); if (numbers.Count > 0) { y += 44; Size("s1", "数字大小", y, numbers, n => { Grow(numbers, title, n / numbers.Max(i => i.fontConfig.size)); Touch(); }); if (named.Count > 0 && !title.hide) { y += 42; Size("s2", "名称大小", y, named, n => { foreach (var i in named) i.fontConfig.size = n; Touch(); }); } } else { y += 44; Size("s3", "字号", y, letters, n => { float q = n / letters.Max(i => i.fontConfig.size); foreach (var i in letters) i.fontConfig.size *= q; Touch(); }); }
            y += 42; }
        Section("颜色", y); y = Colours(c0.type == "GraphItem" ? c0.fontConfig.color : c0.type == "GraphLine" ? c0.LineColor : c0.FrontColor, y + 16, c => { Paint_(main, c); Touch(); });
        var bar = l.FirstOrDefault(i => i.type is "Box" or "GraphStatuBar" or "GraphLine"); if (bar != null && (inner != null || l.Count == 1)) { y += 24; Section("尺寸", y); float w1 = bar.width, h1 = bar.height; if (pressed && Over(InX, y, InW, 90)) Begin(); bool a = Amount("lw", "长", y + 36, ref w1, 4, H_.t.width, v => Mathf.RoundToInt(v).ToString()), b = Amount("lh", "粗", y + 72, ref h1, 1, bar.type == "GraphLine" ? 300 : 40, v => v.ToString("0.#")); if (a || b) { bar.width = Mathf.Round(w1); bar.height = h1; Touch(); } y += 84; }
        return y;
    }
    static void Paint_(List<Hud.Item> l, string c) { foreach (var i in l) if (i.type == "GraphItem") i.fontConfig.color = c; else if (i.type == "GraphLine") { i.LineColor = c; i.FillColor = c == "theme" ? "theme:0.2" : c + "33"; } else i.FrontColor = c; }
    void Buttons(List<Hud.Item> l)
    {
        float w = (InW - 18) / 2, y = Bottom - 110; Rule(y - 16, InX, InR); if (Small("复制一个", InX, y, w, true)) { Double(l.ToList()); return; } if (Small("删除", InX + w + 8, y, w, true)) { Delete(); return; } y += 40;
        if (Small("放到最上面", InX, y, w, true)) { Begin(); var c = Items.Where(l.Contains).ToList(); Items.RemoveAll(c.Contains); Items.AddRange(c); Touch(); } if (Small("放到最下面", InX + w + 8, y, w, true)) { Begin(); var c = Items.Where(l.Contains).ToList(); Items.RemoveAll(c.Contains); Items.InsertRange(Items.TakeWhile(i => i.type is "GraphAnimation" or "GraphImage").Count(), c); Touch(); } if (inner == null && l[0].group != "") T("双击可单独改里面的字", InX, y + 58, 12.5f, Grey);
    }
    void ManyOptions()
    {
        var g = sel.GroupBy(Key).Select(q => q.ToList()).ToList(); BigName("选中了 " + g.Count + " 个组件", ""); float y = Top + 62, w = (InW - 18) / 2; Section("对齐", y); y += 16; string[] n = { "左边对齐", "右边对齐", "上边对齐", "下边对齐", "左右居中", "竖向等距" };
        for (int i = 0; i < 6; i++) if (Small(n[i], InX + i % 2 * (w + 8), y + i / 2 * 40, w, true))
            {
                Begin(); var all = Bound(sel); var s = g.OrderBy(q => Bound(q).yMin).ToList(); float space = (all.height - s.Sum(q => Bound(q).height)) / Mathf.Max(1, s.Count - 1), run = all.yMin;
                foreach (var q in s) { var b = Bound(q); Vector2 d = i switch { 0 => new(all.xMin - b.xMin, 0), 1 => new(all.xMax - b.xMax, 0), 2 => new(0, all.yMin - b.yMin), 3 => new(0, all.yMax - b.yMax), 4 => new(all.center.x - b.center.x, 0), _ => new(0, run - b.yMin) }; run += b.height + space; foreach (var it in q) { it.posX += d.x; it.posY += d.y; it.centerX += d.x; it.centerY += d.y; } } Touch(); break;
            }
        y += 140; Section("颜色", y); Colours("", y + 16, c => { Paint_(sel.Where(i => i.role is not ("name" or "unit")).ToList(), c); Touch(); }); Buttons(sel);
    }

    // ---------- state of the computer ----------
    void Status()
    {
        Head("状态"); (string t, string big, string[] rest)[] g = { ("CPU", "CPUTEMP", new[] { "CPULOAD", "CPUCLOCK", "CPUPWR", "CPUVOLTAGE" }), ("显卡", "GPUTEMP", new[] { "GPULOAD", "GPUCLOCK", "GPUPWR", "GPURAMLOAD", "GPUFAN" }), ("内存", "RAMLOAD", new[] { "RAMCLOCK", "MBTEMP", "HDDTEMP", "HDDUSED" }), ("散热", "WATERPUMP", new[] { "CPUFAN", "COOLERFAN" }), ("网络", "DOWNDSPEED", new[] { "UPSPEED" }) }; float w = Mathf.Min(360, (R - L - 4 * 28) / 5), big = Mathf.Clamp(w / 238, .8f, 1.3f);
        for (int i = 0; i < g.Length; i++) { float x = L + i * (w + 28), y = 120; Pen.Box(x, y, w, 3, Bar); T(g[i].t, x, y + 34, 18, White, 0, true); T(Readings.Name(g[i].big), x + w, y + 34, 13, Grey, 1); Pen.Text(Readings.Show(g[i].big), num, (i > 2 ? 46 : 78) * big, x - 2, y + 112, White); for (int j = 0; j < g[i].rest.Length; j++) { float yy = y + 164 + j * 40; Rule(yy - 26, x, x + w); T(Readings.Name(g[i].rest[j]), x, yy, 15, Grey); T(Readings.Show(g[i].rest[j]), x + w, yy, 15, White, 1); } }
        bool live = !float.IsNaN(Readings.Get("CPUTEMP")); Fill(L, HH - 60, 10, 10, 5, live ? H("#7BC45A") : H("#E0463A")); T(live ? "水冷屏已连接，温度和转速每秒更新" : "读不到温度：插好水冷屏，打开 KANALI", L + 20, HH - 50, 14, Grey);
    }

    // ---------- settings ----------
    static string Startup => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Title + ".url");
    void SettingsPage()
    {
        Head("设置"); float y = 138; float r = Mathf.Min(R, 900); if (pick != null) { Picking(L, 116, r - L, HH - 150); return; } void Next(bool rule = false) { if (rule) { Rule(y + 24, L, r); y += 60; } else y += 46; } bool Flip(bool v) => Switch(r, y - 14, v);
        Row("温度单位", y); int f = S.fahrenheit ? 1 : 0; if (Choice(new[] { "°C", "°F" }, r, y, ref f)) S.fahrenheit = f == 1; Next(); Row("开机启动", y); bool a = File.Exists(Startup); if (Flip(a)) { if (!a) File.WriteAllText(Startup, "[InternetShortcut]\r\nURL=file:///" + Environment.GetCommandLineArgs()[0].Replace('\\', '/') + "\r\n", System.Text.Encoding.Unicode); else File.Delete(Startup); } Next(); Row("崩溃后重新打开", y); T("自己关掉的不会再打开", r - 50, y, 14, Grey, 1); if (Flip(S.reopen)) { S.reopen = !S.reopen; Guard.Set(S.reopen); A.Changed(); } Next(); Row("关闭窗口时", y); int m = S.minimise ? 0 : 1; if (Choice(new[] { "留在右下角", "退出程序" }, r, y, ref m)) S.minimise = m == 0; Next(true);
        Row("空闲后熄屏", y); int[] mins = { 0, 5, 10, 30, 60 }; int q = Mathf.Max(0, Array.IndexOf(mins, S.sleepMinutes)); if (Choice(new[] { "从不", "5 分钟", "10 分钟", "30 分钟", "1 小时" }, r, y, ref q)) S.sleepMinutes = mins[q]; Next(); Row("防烧屏", y); T("每小时轮换最近用过的两个背景", r - 50, y, 14, Grey, 1); if (Flip(S.burnIn)) { S.burnIn = !S.burnIn; A.Changed(); } Next(true);
        Row("网速看哪块网卡", y); T(S.network == "" ? "自动" : S.network, r - 66, y, 14.5f, Grey, 1); if (Small("换", r - 54, y - 21, 54, true)) { var c = WindowsReadings.Cards.Prepend("自动").ToArray(); Choose("网速看哪块网卡", c.Select(n => (n, "", false)), i => S.network = i == 0 ? "" : c[i]); } Next(); Row("素材文件夹", y); T("自己的视频、图片、字体放这里", r - 80, y, 14, Grey, 1); if (Small("打开", r - 66, y - 21, 66, true)) Application.OpenURL("file:///" + PageList.Content); Next(true);
        Input.imeCompositionMode = field?.id == "city" ? IMECompositionMode.On : IMECompositionMode.Auto;   // so that a Chinese input method can type into the box
        Row("天气", y); T("联网查天气，关掉就不联网", r - 50, y, 14, Grey, 1); if (Flip(S.weather)) { S.weather = !S.weather; A.Changed(); }
        if (S.weather) { Next(); Row("城市", y); TextBox("city", S.city, r - 230, y - 22, 230, s => { S.city = s; A.Changed(); }, false); if (S.city == "" && field?.id != "city") T("空着：按 IP 定位", r - 218, y, 14, Grey); Next(); Row("位置", y); T((WeatherReadings.Place == "" ? "正在找" : WeatherReadings.Place) + "   天气数据：Open-Meteo.com", r, y, 14, Grey, 1); }
        Next(true);
        Row("版本", y); T(Title + " " + Version, r - 126, y, 14.5f, Grey, 1); if (Small("退出程序", r - 110, y - 21, 110, true)) Leave();
    }
}
