using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The work place: left what one can take, in the middle the screen itself, right the options of what is chosen.</summary>
public partial class Window
{
    // the options keep their width; of what is left a quarter goes to the lists, the rest to the picture
    const float LibX = 112, InW = 280, Top = 90; float InX => W - 24 - InW; float LibW => Mathf.Clamp((InX - 48 - LibX) * .26f, 250, 520); float MidX => LibX + LibW + 24; float MidW => InX - 24 - MidX; float Bottom => HH - 24;
    int screen, lib, swaps; App.Output O => A.outputs[screen]; Hud H_ => O.hud; List<Hud.Item> Items => H_?.t.items;
    void Desk()
    {
        if (swaps != A.Swaps) { swaps = A.Swaps; Select(null); undo.Clear(); redo.Clear(); candidate = null; }   // the page brought other writing
        // bar on top: which screen, how it stands, undo
        if (ChoiceAt(new[] { "水冷屏", "副屏" }, LibX, 46, ref screen, 16, out var end)) { Select(null); undo.Clear(); redo.Clear(); pick = null; shownFor = ""; }
        // a green dot: this screen shows our picture at the moment
        float d0 = LibX + 3 + Pen.Width("水冷屏", text, 16) + 26, d1 = d0 + Pen.Width("副屏", text, 16) + 26; void Dot(Sender q, float x) { if (q.stage != Sender.Stage.Showing) return; Fill(x - 14, 25, 13, 13, 6.5f, Ground); Fill(x - 11, 28, 7, 7, 3.5f, Green); } Dot(A.ToCooler, d0); Dot(A.ToSide, d1);
        if (screen == 1) { int v = S.side.wide ? 1 : 0; if (ChoiceAt(new[] { "竖放", "横放" }, end + 16, 46, ref v, 14, out _)) { Select(null); undo.Clear(); redo.Clear(); A.Turn(v == 1); shownFor = ""; } }
        float ux = MidX + MidW; if (Small("重做", ux - 64, 28, 64, redo.Count > 0)) Undo(redo, undo); if (Small("撤销", ux - 136, 28, 64, undo.Count > 0)) Undo(undo, redo); T(O.set.edited ? "已自动保存" : "", ux - 150, 50, 13, Grey, 1); Rule(72, LibX, R); Apply(InX - 4, 12, InW + 4, 48);
        Library(); Middle(); if (pick != null) Picking(InX, Top, InW, Bottom - Top); else if (sel.Count == 0) ScreenOptions(); else if (Groups(sel).Count > 1) ManyOptions(); else PartOptions();
    }
    static readonly Color Green = H("#7BC45A");
    Sender Real => screen == 0 ? A.ToCooler : A.ToSide; string RealName => screen == 0 ? "水冷屏" : "副屏";
    void Show(bool on) { if (screen == 0) S.send = on; else S.sendSide = on; Real.Set(on); A.Changed(); }
    /// <summary>The most important button: puts the picture onto the real screen.</summary>
    void Apply(float x, float y, float w, float h)
    {
        var s = Real; if (!s.On) { Fill(x, y, w, h, h / 2, Over(x, y, w, h) ? H("#FFB25C") : Bar); T("应用到" + RealName, x + w / 2, y + h / 2 + 6.5f, 18.5f, Ink, .5f, true); if (Click(x, y, w, h)) Show(true); return; }
        bool live = s.stage == Sender.Stage.Showing; var c = live ? Green : Bar; Fill(x, y, w, h, h / 2, Ink); Edge(x, y, w, h, h / 2, c, 2); float pulse = live ? 1 : .45f + .55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3)); Fill(x + 20, y + h / 2 - 6, 12, 12, 6, new Color(c.r, c.g, c.b, pulse));
        T(live ? "正在" + RealName + "上显示" : s.stage == Sender.Stage.Waiting ? RealName + "还没连上" : "正在连接" + RealName, x + 44, y + h / 2 + 5.5f, 16, White, 0, true); if (Small("停止", x + w - 70, y + 8, 60, true)) Show(false);
    }
    /// <summary>One line above the picture: is this only a preview, or what the real screen shows?</summary>
    void State(float x, float y, float w)
    {
        var s = Real; bool live = s.stage == Sender.Stage.Showing, stuck = s.On && s.stage == Sender.Stage.Waiting; var c = live ? Green : s.On ? Bar : Grey; Fill(x, y, w, 34, 10, s.On && !live ? new Color(Bar.r, Bar.g, Bar.b, .16f) : Field); Fill(x + 14, y + 13, 8, 8, 4, c);
        T(Cut(live ? "实时同步到" + RealName : !s.On ? s.Missing is var m && m != "" ? m + "。照样可以布置，连上再应用" : "只是预览，点右上角“应用到" + RealName + "”才会上屏" : stuck ? s.note + "。连上后自动显示" : "正在连接", 14, w - (live ? 220 : 46)), x + 32, y + 22.5f, 14, s.On ? White : Grey); if (live) T($"每秒 {s.perSecond:F0} 帧，延迟 {s.delayMs / 1000:F1} 秒", x + w - 14, y + 22.5f, 13, Grey, 1);
    }
    /// <summary>A button that goes on while it is held down.</summary>
    bool Hold(string s, float x, float y, float w, float h) { bool o = Over(x, y, w, h); Fill(x, y, w, h, 8, o ? Line : Field); T(s, x + w / 2, y + h / 2 + 6, 17, White, .5f); if (!o) return false; if (pressed) { held = Time.unscaledTime + .4f; return true; } if (down && from.x >= x && from.x < x + w && from.y >= y && from.y < y + h && Time.unscaledTime > held) { held = Time.unscaledTime + .06f; return true; } if (down) dirty = true; return false; }
    float held;
    bool Small(string s, float x, float y, float w, bool can) { bool o = can && Over(x, y, w, 32); Fill(x, y, w, 32, 16, o ? Line : Field); T(s, x + w / 2, y + 21.5f, 13.5f, can ? White : Grey * .6f, .5f); return can && Click(x, y, w, 32); }

    // ---------- what is chosen: whole components; after a double click single items of one ----------
    readonly List<Hud.Item> sel = new(); string inner; readonly List<string> undo = new(), redo = new(); string candidate;
    static string Key(Hud.Item i) => i.group != "" ? i.group : "#" + i.GetHashCode();
    static List<string> Groups(IEnumerable<Hud.Item> l) => l.Select(Key).Distinct().ToList();
    IEnumerable<Hud.Item> Whole(Hud.Item i) => i.group == "" || inner == i.group ? new[] { i } : Items.Where(q => q.group == i.group);
    void Select(Hud.Item i, bool add = false)
    {
        if (!add) sel.Clear(); field = null; if (i == null) { sel.Clear(); inner = null; return; } if (inner != null && i.group != inner) inner = null;
        var w = Whole(i).ToList(); if (add && w.All(sel.Contains)) sel.RemoveAll(w.Contains); else foreach (var q in w) if (!sel.Contains(q)) sel.Add(q);
    }
    static string NameOf(Hud.Item i) => i.group != "" ? i.group : i.type switch { "GraphItem" => i.m_data.DataName == "StaticText" ? i.m_data.ValueWithUnit : Readings.Name(i.m_data.DataName), "GraphImage" => "图片", "GraphAnimation" => "主题背景", "GraphClock" => Readings.Name(i.m_data.DataName) + " 指针", "Box" => "线条", "GraphLine" => Readings.Name(i.m_data.DataName) + " 曲线", "GraphArchBar" => Readings.Name(i.m_data.DataName) + " 圆环", _ => Readings.Name(i.m_data.DataName) + " 进度条" };
    /// <summary>Begin before a change, Touch after it: that makes one step of undo, and it is saved by itself.</summary>
    void Begin() { if (H_ != null) candidate = H_.Text; }
    void Touch()
    {
        if (candidate != null) { undo.Add(candidate); redo.Clear(); if (undo.Count > 60) undo.RemoveAt(0); candidate = null; } A.Edited(O); H_.version++; dirty = true;
    }
    void Undo(List<string> a, List<string> b) { if (a.Count == 0 || H_ == null) return; b.Add(H_.Text); Select(null); H_.Text = a[^1]; a.RemoveAt(a.Count - 1); candidate = null; A.Edited(O); dirty = true; }
    void Delete() { if (sel.Count == 0) return; Begin(); var l = sel.ToList(); Items.RemoveAll(l.Contains); Select(null); Touch(); }
    void Double(IEnumerable<Hud.Item> from, float by = 24)
    {
        var l = from.Select(i => i.Copy()).ToList(); if (l.Count == 0 || H_ == null) return; Begin();
        foreach (var g in l.GroupBy(i => i.group).ToList()) { var n = g.Key; int c = 2; if (n != "") while (Items.Any(i => i.group == n)) n = g.Key + " " + c++; foreach (var i in g) { i.group = n; i.posX += by; i.posY += by; i.centerX += by; i.centerY += by; Items.Add(i); } } sel.Clear(); inner = null; sel.AddRange(l); Touch();
    }

    // ---------- the screen in the middle ----------
    struct View { public Rect at, part; }
    View view; float zoom = 1; Vector2 eye, grab; string shownFor = ""; bool moving, sizing; Rect whole; Rect? lasso; float guideX = float.NaN, guideY = float.NaN; readonly Dictionary<Hud.Item, Hud.Item> start = new();
    void Middle()
    {
        var o = O; float PW = o.picture.width, PH = o.picture.height; var f = new Rect(MidX, Top + 44, MidW, Bottom - Top - 92); State(MidX, Top, MidW); string now = screen + "/" + PW; if (now != shownFor) { shownFor = now; zoom = 1; eye = new Vector2(PW, PH) / 2; }
        float fit = Mathf.Min((f.width - 24) / PW, (f.height - 24) / PH), z = fit * zoom; bool inside = Over(f.x, f.y, f.width, f.height);
        if (inside && wheel != 0) { var at = eye + (mouse - f.center) / z; zoom = Mathf.Clamp(zoom * Mathf.Pow(.9f, wheel), 1, 10); z = fit * zoom; eye = at - (mouse - f.center) / z; wheel = 0; } if (panning) { eye -= (mouse - panAt) / z; panAt = mouse; }
        Vector2 see = new(Mathf.Min(PW, f.width / z), Mathf.Min(PH, f.height / z)); eye = new(Mathf.Clamp(eye.x, see.x / 2, PW - see.x / 2), Mathf.Clamp(eye.y, see.y / 2, PH - see.y / 2)); var part = new Rect(eye - see / 2, see); var size = see * z; view = new View { at = new Rect(f.center - size / 2, size), part = part };
        Pen.Part(o.picture, view.at, new Rect(part.x / PW, part.y / PH, part.width / PW, part.height / PH)); if (o.asleep) T("电脑空闲，已熄屏", f.center.x, f.center.y, 16, Grey, .5f); if (H_ != null) Work(inside);
        if (carry is { } c && !down) { carry = null; bool here = view.at.Contains(mouse), click = Vector2.Distance(mouse, from) < 6; if (c.part != null) { if (here || click) AddPart(c.part, here && H_ != null ? In(mouse) : null); } else if (here || click) c.go(); }
        float y = Bottom - 34; if (Small("适合窗口", MidX, y, 84, zoom > 1)) zoom = 1; if (Small("－", MidX + 92, y, 40, zoom > 1)) zoom = Mathf.Max(1, zoom / 1.3f); if (Small("＋", MidX + 140, y, 40, true)) zoom = Mathf.Min(10, zoom * 1.3f);
        T(inner != null ? "点空白处退出" : H_ == null ? "从左边拖组件进来" : MidW < 560 ? "双击改字，滚轮缩放" : "拖动摆位置，拖圆点改大小，双击改字，滚轮缩放", MidX + MidW, y + 21, 13, Grey, 1);
    }
    Vector2 In(Vector2 p) => H_.place.inverse.MultiplyPoint(view.part.min + (p - view.at.min) / view.at.width * view.part.width);   // window -> layout
    Rect Out(Rect b)
    {
        var p = H_.place.MultiplyPoint(b.min); var q = H_.place.MultiplyPoint(b.max); float f = view.at.width / view.part.width; Vector2 a = view.at.min + (new Vector2(Mathf.Min(p.x, q.x), Mathf.Min(p.y, q.y)) - view.part.min) * f, c = view.at.min + (new Vector2(Mathf.Max(p.x, q.x), Mathf.Max(p.y, q.y)) - view.part.min) * f; return Rect.MinMaxRect(a.x, a.y, c.x, c.y);
    }
    static Rect Join(IEnumerable<Rect> r) { float a = 1e9f, b = 1e9f, c = -1e9f, d = -1e9f; foreach (var q in r) { a = Mathf.Min(a, q.xMin); b = Mathf.Min(b, q.yMin); c = Mathf.Max(c, q.xMax); d = Mathf.Max(d, q.yMax); } return a > c ? default : Rect.MinMaxRect(a, b, c, d); }
    static Rect Bound(IEnumerable<Hud.Item> l) => Join(l.Where(i => !i.hide && i.box.width > 0).Select(i => i.box));
    void Outline(Rect b, Color c, float l, float pad = 6) { var r = Out(b); r = Rect.MinMaxRect(Mathf.Max(view.at.xMin, r.xMin - pad), Mathf.Max(view.at.yMin, r.yMin - pad), Mathf.Min(view.at.xMax, r.xMax + pad), Mathf.Min(view.at.yMax, r.yMax + pad)); if (r.width > 0 && r.height > 0) Edge(r.x, r.y, r.width, r.height, 3, c, l); }
    void Work(bool inside)
    {
        sel.RemoveAll(i => !Items.Contains(i)); var at = In(mouse); float near = 8 / (view.at.width / view.part.width) / new Vector2(H_.place.m00, H_.place.m10).magnitude; bool on = inside && view.at.Contains(mouse) && carry == null;
        bool Real(Hud.Item i) => !i.hide && i.box.width > 0 && !(i.type == "GraphImage" && i.box.width > H_.t.width * .9f); Rect Grown(Rect b) => new(b.x - near, b.y - near, b.width + 2 * near, b.height + 2 * near);
        Hud.Item under = null; if (on) { under = Items.Where(i => Real(i) && Grown(i.box).Contains(at)).OrderBy(i => i.box.width * i.box.height).FirstOrDefault(); if (under == null && inner == null) under = Items.Where(Real).GroupBy(Key).Where(g => Grown(Bound(g)).Contains(at)).OrderBy(g => Bound(g).width * Bound(g).height).FirstOrDefault()?.First(); }   // the space between name and number also belongs to the component
        Rect grip = default; if (sel.Any(Real)) { var b = Out(Bound(sel)); grip = new Rect(b.xMax - 1, b.yMax - 1, 14, 14); }
        if (pressed && on)
        {
            Begin(); if (sel.Count > 0 && new Rect(grip.x - 5, grip.y - 5, 24, 24).Contains(mouse)) { sizing = true; whole = Bound(sel); Remember(); }
            else if (twice && under != null)
            {
                if (under.group != "" && inner == null) { inner = under.group; Select(Items.Where(i => i.group == inner && Real(i) && Grown(i.box).Contains(at)).OrderBy(i => i.box.width * i.box.height).FirstOrDefault() ?? under); } else Select(under);
                var i0 = sel.FirstOrDefault(); if (i0 is { type: "GraphItem" } && i0.m_data.DataName == "StaticText") Type("word", i0.m_data.ValueWithUnit, s => SetText(i0, s));
            }
            else if (under == null) { if (!shift) Select(null); lasso = new Rect(at, Vector2.zero); } else { if (shift) Select(under, true); else if (!sel.Contains(under)) Select(under); moving = sel.Count > 0; grab = at; whole = Bound(sel); Remember(); }
        }
        if (lasso is { } l0) { var r = Rect.MinMaxRect(Mathf.Min(l0.x, at.x), Mathf.Min(l0.y, at.y), Mathf.Max(l0.x, at.x), Mathf.Max(l0.y, at.y)); Outline(r, White, 1, 0); if (!down) { if (r.width > near && r.height > near) foreach (var g in Items.Where(Real).GroupBy(Key).ToList()) if (r.Overlaps(Bound(g))) foreach (var i in Items.Where(i => Key(i) == g.Key)) if (!sel.Contains(i)) sel.Add(i); lasso = null; } }
        guideX = guideY = float.NaN; if (!down) moving = sizing = false;
        if (sizing && start.Count > 0)
        {
            bool flat = whole.height < 8; float q = flat ? Mathf.Clamp((at.x - whole.xMin) / whole.width, .05f, 30) : Mathf.Clamp(Mathf.Max((at.x - whole.xMin) / whole.width, (at.y - whole.yMin) / whole.height), .1f, 12); foreach (var (i, s) in start) { CopySize(s, i); if (flat && i.type == "Box") i.width = s.width * q; else Parts.Scale(i, whole.xMin, whole.yMin, q); } Touch();
        }
        else if (moving && (at - grab).magnitude > near * .3f)
        {
            var d = at - grab; if (!free)
            {   // catches on the edges of the others; with Alt it does not
                float bx = near, by = near, ax = 0, ay = 0; void X(float mine, float to) { float e = to - mine - d.x; if (Mathf.Abs(e) < bx) { bx = Mathf.Abs(e); ax = e; guideX = to; } } void Y(float mine, float to) { float e = to - mine - d.y; if (Mathf.Abs(e) < by) { by = Mathf.Abs(e); ay = e; guideY = to; } }
                foreach (var i in Items) if (Real(i) && !sel.Contains(i)) { X(whole.xMin, i.box.xMin); X(whole.xMax, i.box.xMax); Y(whole.yMax, i.box.yMax); Y(whole.yMin, i.box.yMin); } X(whole.center.x, H_.t.width / 2f); d += new Vector2(ax, ay);
            }
            foreach (var (i, s) in start) { i.posX = Mathf.Round(s.posX + d.x); i.posY = Mathf.Round(s.posY + d.y); i.centerX = s.centerX + d.x; i.centerY = s.centerY + d.y; } Touch();
        }
        var help = new Color(.25f, .9f, 1); if (!float.IsNaN(guideX)) Outline(new Rect(guideX, 0, 0, H_.t.height), help, 1, .7f); if (!float.IsNaN(guideY)) Outline(new Rect(0, guideY, H_.t.width, 0), help, 1, .7f); if (inner != null) Outline(Bound(Items.Where(i => i.group == inner)), Grey, 1);
        if (under != null && !sel.Contains(under) && !down) Outline(Bound(Whole(under)), White, 1); foreach (var g in sel.Where(Real).GroupBy(Key)) Outline(Bound(g), Bar, 2); if (grip.width > 0 && view.at.Overlaps(grip)) { Fill(grip.x, grip.y, 14, 14, 7, White); Edge(grip.x, grip.y, 14, 14, 7, Bar, 2.5f); }
    }
    void Remember() { start.Clear(); foreach (var i in sel) start[i] = i.Copy(); }
    static void CopySize(Hud.Item s, Hud.Item i) { i.posX = s.posX; i.posY = s.posY; i.width = s.width; i.height = s.height; i.fontConfig.size = s.fontConfig.size; i.fontConfig.interval = s.fontConfig.interval; i.diameter = s.diameter; i.archWidth = s.archWidth; i.lineWidth = s.lineWidth; i.radius = s.radius; i.centerX = s.centerX; i.centerY = s.centerY; }

    // ---------- typing and keys ----------
    (string id, Action<string> set)? field; void Type(string id, string now, Action<string> set) { typed = now; field = (id, set); }
    void SetText(Hud.Item i, string s) { i.m_data.Value = i.m_data.ValueWithUnit = s; Touch(); }
    void TextBox(string id, string now, float x, float y, float w, Action<string> set, bool undo = true) { bool on = field?.id == id; Fill(x, y, w, 34, 8, Field); if (on) Edge(x, y, w, 34, 8, Bar); T(Cut(on ? typed + "|" : now, 14.5f, w - 20), x + 12, y + 23, 14.5f, White); if (Click(x, y, w, 34)) { if (undo) Begin(); Type(id, now, set); } }
    List<Hud.Item> clip = new();
    void Key(Event e)
    {
        if (field is { } t)
        {
            if (e.control && e.keyCode == KeyCode.V) typed += GUIUtility.systemCopyBuffer.Split('\n')[0]; else if (e.keyCode == KeyCode.Backspace) { if (typed.Length > 0) typed = typed[..^1]; } else if (e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape) { field = null; return; } else if (e.character >= ' ') typed += e.character; else return; t.set(typed); return;
        }
        if (page != "屏幕" || H_ == null) return;
        if (e.control) switch (e.keyCode)
            {
                case KeyCode.Z: if (e.shift) Undo(redo, undo); else Undo(undo, redo); return; case KeyCode.Y: Undo(redo, undo); return; case KeyCode.A: inner = null; sel.Clear(); sel.AddRange(Items.Where(i => !i.hide && i.box.width > 0 && i.type != "GraphImage")); return;
                case KeyCode.C: clip = sel.Select(i => i.Copy()).ToList(); return; case KeyCode.X: clip = sel.Select(i => i.Copy()).ToList(); Delete(); return; case KeyCode.V: Double(clip); return; case KeyCode.D: Double(sel.ToList()); return;
            }
        if (e.keyCode == KeyCode.Escape) { Select(null); pick = null; } else if (e.keyCode is KeyCode.Delete or KeyCode.Backspace) Delete();
        else if (sel.Count > 0) { float s = e.shift ? 10 : 1; var d = e.keyCode switch { KeyCode.LeftArrow => new Vector2(-s, 0), KeyCode.RightArrow => new Vector2(s, 0), KeyCode.UpArrow => new Vector2(0, -s), KeyCode.DownArrow => new Vector2(0, s), _ => Vector2.zero }; if (d != Vector2.zero) { Begin(); foreach (var i in sel) { i.posX += d.x; i.posY += d.y; i.centerX += d.x; i.centerY += d.y; } Touch(); } }
    }

    // ---------- a list to choose from, in place of the options ----------
    class Pick { public string title; public (string name, string right, bool head)[] rows; public Action<int> done; public bool fonts; }
    Pick pick;
    void Choose(string title, IEnumerable<(string, string, bool)> rows, Action<int> done, bool fonts = false) { pick = new Pick { title = title, rows = rows.ToArray(), done = done, fonts = fonts }; scroll["pick"] = 0; released = false; }
    void Picking(float x, float y, float w, float h)
    {
        var p = pick; if (Small("‹ 返回", x, y, 72, true)) { pick = null; return; } T(p.title, x + 86, y + 22, 16, White, 0, true); float row = p.fonts ? 62 : 36; int hit = -1;
        Area("pick", x, y + 46, w, h - 46, p.rows.Length * row, y0 =>
        {
            for (int i = 0; i < p.rows.Length; i++)
            {
                float yy = y0 + i * row; if (yy < y - row || yy > y + h) continue; var (n, r, head) = p.rows[i]; if (head) { T(n, x, yy + 26, 13, Grey, 0, true); Rule(yy + 34, x, x + w - 10); continue; } if (Over(x, yy, w - 10, row - 2)) Fill(x, yy, w - 10, row - 2, 8, Field);
                if (p.fonts) { T(Cut(n, 12.5f, w - 30), x + 12, yy + 20, 12.5f, Grey); Pen.Text("62°C  13:07", Fonts.Get(i == 0 ? PageStyle.For(O.page?.Name).font : n), 25, x + 12, yy + 48, White); } else { T(Cut(n, 14.5f, w - 110), x + 12, yy + 23, 14.5f, White); T(r, x + w - 22, yy + 23, 13.5f, Grey, 1); } if (Click(x, yy, w - 10, row - 2)) hit = i;
            }
        });
        if (hit >= 0) { pick = null; p.done(hit); A.Changed(); }
    }
    void PickFont(Action<string> done) { var n = Fonts.Names.Prepend("跟随主题").ToArray(); Choose("字体", n.Select(q => (q, "", false)), i => done(i == 0 ? "" : n[i]), true); }
    void PickData(Action<string> done) { var rows = new List<(string, string, bool)>(); var names = new List<string>(); foreach (var (g, l) in Readings.Choice) { rows.Add((g, "", true)); names.Add(""); foreach (var n in l) { rows.Add((Readings.Name(n), Readings.Show(n), false)); names.Add(n); } } Choose("显示哪个数据", rows, i => done(names[i])); }
}
