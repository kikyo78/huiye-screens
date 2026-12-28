using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Left side: backgrounds, components, templates. Everything can be clicked or pulled onto the screen.</summary>
public partial class Window
{
    /// <summary>Shows a message in the list for ten seconds.</summary>
    public static void Tell(string s) { failed = s; failedUntil = Time.unscaledTime + 10; } static string failed = ""; static float failedUntil; (string part, string name, Action go)? carry; string kind = "全部";
    void Library()
    {
        ChoiceAt(new[] { "背景", "组件", "模板" }, LibX, Top + 21, ref lib, 15, out _); T("点一下或拖", LibX + LibW - 10, Top + 22, 12.5f, Grey, 1); float y = Top + 56, h = Bottom - y; if (lib == 0) Grounds(y, h); else if (lib == 1) PartCards(y, h); else Templates(y, h);
        if (Time.unscaledTime < failedUntil) { Fill(LibX, Bottom - 40, LibW, 36, 10, H("#6A2E22")); T(Cut(failed, 13, LibW - 24), LibX + 12, Bottom - 17, 13, White); }   // a file that could not be added
    }
    /// <summary>How many cards of at least this width stand side by side.</summary>
    int Cols(float least, int min = 1) => Mathf.Max(min, (int)(LibW / (least + 10)));
    void Pull(float x, float y, float w, float h, string name, string part, Action go) { if (pressed && Over(x, y, w, h)) carry = (part, name, go); }
    void Ghost() { if (carry is not { } c || !down || Vector2.Distance(mouse, from) < 6) return; float w = Pen.Width(c.name, text, 14) + 30; Fill(mouse.x + 10, mouse.y - 14, w, 32, 16, Bar); T(c.name, mouse.x + 10 + w / 2, mouse.y + 7.5f, 14, Ink, .5f); }
    void Card(float x, float y, float w, float h, bool on) { Fill(x, y, w, h, 8, Ink); if (on) Edge(x - 3, y - 3, w + 6, h + 6, 10, Bar, 3); else if (Over(x, y, w, h)) Edge(x, y, w, h, 8, Grey); }

    void Grounds(float y, float h)
    {
        bool side = screen == 1, wide = side && S.side.wide; var ks = new[] { "全部", "场景", "视频", "图片" }; int g = Mathf.Max(0, Array.IndexOf(ks, kind)); float tx = LibX;
        for (int i = 0; i < ks.Length; i++) { float cw = Pen.Width(ks[i], text, 13.5f) + 22; if (i == g) Fill(tx, y, cw, 28, 14, Line); T(ks[i], tx + cw / 2, y + 19, 13.5f, i == g ? White : Grey, .5f); if (Click(tx, y, cw, 28)) { kind = ks[i]; scroll["g"] = 0; } tx += cw + 4; } y += 42; h -= 42;
        var l = A.For(O.panel).Where(p => g == 0 || p.Group == kind).ToArray(); int cols = Cols(side && !wide ? 58 : wide ? 190 : 130, wide ? 1 : 2); float gap = 10, w = (LibW - 10 - (cols - 1) * gap) / cols, ih = side ? wide ? w / 4 : w * 4 : w * 1080 / 2240, ch = ih + 28; int n = l.Length + 1;
        Area("g", LibX - 4, y, LibW + 4, h, (n + cols - 1) / cols * ch + 8, y0 =>
        {
            for (int i = 0; i < n; i++)
            {
                float cx = LibX + i % cols * (w + gap), cy = y0 + 4 + i / cols * ch; if (cy > y + h || cy + ch < y) continue;
                if (i == 0) { Fill(cx, cy, w, ih, 8, Field); if (Over(cx, cy, w, ih)) Edge(cx, cy, w, ih, 8, Bar); T("＋", cx + w / 2, cy + ih / 2 + 2, 22, Bar, .5f); T(w < 80 ? "添加" : "添加自己的", cx + w / 2, cy + ih / 2 + 22, 12.5f, Grey, .5f); if (Click(cx, cy, w, ih)) AddFiles(); continue; }
                var p = l[i - 1]; bool on = O.page == p; Card(cx, cy, w, ih, on); var t = Thumb(File.Exists(p.Thumb) ? p.Thumb : ""); if (t) { if (wide && t.height > t.width * 2) Pen.Picture(t, cx + w / 2 - ih / 2, cy + ih / 2 - w / 2, ih, w, -90, ih / 2, w / 2); else Image(t, cx + 2, cy + 2, w - 4, ih - 4); } T(Cut(p.Name, 12, w), cx, cy + ih + 17, 12, on ? Bar : Grey);
                if (O.set.play > 0)
                {
                    bool inList = O.set.list.Contains(p.Name); float dx = cx + w - 24, dy = cy + 6; Fill(dx, dy, 18, 18, 9, inList ? Bar : new Color(0, 0, 0, .55f)); if (inList) Pen.Curve(new[] { new Vector2(dx + 4.5f, dy + 9), new Vector2(dx + 8, dy + 12.5f), new Vector2(dx + 13.5f, dy + 6) }, 0, 2, Ink, Color.clear); else Edge(dx, dy, 18, 18, 9, White, 1.3f);
                    if (Over(dx - 4, dy - 4, 26, 26)) { if (released) { if (!O.set.list.Remove(p.Name)) O.set.list.Add(p.Name); A.Changed(); } continue; }
                }
                Pull(cx, cy, w, ih, p.Name, null, () => A.Show(O, p.Name));
            }
        });
    }

    readonly Dictionary<string, List<Hud.Item>> cards = new();
    static string First(string id) => id is "圆环" or "刻度" or "曲线" ? "CPULOAD" : "CPUTEMP";
    void PartCards(float y, float h)
    {
        const float gap = 10; int cols = Cols(120, 2); float w = (LibW - 10 - (cols - 1) * gap) / cols, ch = 108; var look = A.LookFor(O); var l = Parts.Kinds;
        Area("p", LibX - 4, y, LibW + 4, h, (l.Length + cols - 1) / cols * (ch + 34) + 8, y0 =>
        {
            for (int i = 0; i < l.Length; i++)
            {
                var (id, name) = l[i]; float cx = LibX + i % cols * (w + gap), cy = y0 + 4 + i / cols * (ch + 34); if (cy > y + h || cy + ch < y) continue; Card(cx, cy, w, ch, false); if (!cards.TryGetValue(id, out var items)) cards[id] = items = Parts.Make(id, First(id));
                float q = (id is "时间" or "日期" ? .44f : id == "天气" ? .3f : .52f) * Mathf.Min(1, (w - 14) / 145); float dy = id switch { "时间" => 34, "日期" or "文字" => 42, "线条" => 52, "并排" => 46, "曲线" => 28, "圆环" => 14, "天气" => 6, _ => 20 }, dx = id == "圆环" ? 28 : 14; GL.PushMatrix(); GL.MultMatrix(Matrix4x4.TRS(new Vector3(cx + dx, cy + dy), Quaternion.identity, new Vector3(q, q, 1))); Hud.Paint(items, look); GL.PopMatrix(); T(name, cx, cy + ch + 20, 13, Grey); Pull(cx, cy, w, ch, name, id, null);
            }
        });
    }
    void AddPart(string id, Vector2? at)
    {
        if (H_ == null) { A.ShowHud(O, A.HudsFor(O.panel).FirstOrDefault(q => q.own)?.name ?? ""); if (H_ == null) return; Begin(); Items.Clear(); } else Begin();
        var items = Parts.Make(id, First(id)); float s = O.panel == Panel.Cooler ? H_.t.width / 2240f * 1.8f : 1; var p = at ?? new Vector2(H_.t.width / 2f - 100 * s, H_.t.height / 2f - 50 * s); inner = null; sel.Clear(); sel.AddRange(Parts.Put(H_, items, Mathf.Round(p.x), Mathf.Round(p.y), s)); Touch(); if (Parts.HasData(id)) PickData(n => SetData(sel.ToList(), n));   // what should it show?
    }
    void SetData(List<Hud.Item> l, string n)
    {
        Begin(); var old = l.FirstOrDefault(i => i.m_data.DataName is not ("" or "StaticText"))?.m_data.DataName; string was = old == null ? "" : Readings.Name(old), now = Readings.Name(n);
        // 名字按字符比：Unity 按语言比中文会误判相同，把用户自己写的名字盖掉
        foreach (var i in l) { if (i.role == "name") { if (was != "" && was.EndsWith(i.m_data.ValueWithUnit, StringComparison.Ordinal)) i.m_data.Value = i.m_data.ValueWithUnit = now; } else if (i.role == "unit") i.m_data.Value = i.m_data.ValueWithUnit = Parts.Unit(n); else if (i.m_data.DataName is not ("" or "StaticText")) { i.m_data.DataName = n; if (n == "TIME") i.DisplayName = "数据_h:m"; i.past = null; } }
        var g = l.FirstOrDefault()?.group ?? ""; if (g != "" && was != "" && g.StartsWith(was, StringComparison.Ordinal)) { var m = now; int c = 2; while (Items.Any(i => i.group == m && !l.Contains(i))) m = now + " " + c++; foreach (var i in l) i.group = m; } Touch();
    }

    readonly Dictionary<string, RenderTexture> small = new();
    Texture Miniature(Hud q)
    {
        if (small.TryGetValue(q.dir, out var t) && t) return t; if (loaded++ > 0) { dirty = true; return null; } float w0 = q.Load().width, h0 = q.t.height, s = 560 / Mathf.Max(w0, h0); t = new RenderTexture((int)(w0 * s), (int)(h0 * s), 0); var big = RenderTexture.GetTemporary((int)w0, (int)h0, 0);
        Keep(() => { Graphics.SetRenderTarget(big); GL.Clear(false, true, new Color(.006f, .009f, .006f)); bool open = q == H_; if (!open) q.Open(false); q.Draw(big, A.LookFor(O)); if (!open) q.Close(); Graphics.Blit(big, t); }); RenderTexture.ReleaseTemporary(big); return small[q.dir] = t;
    }
    void Templates(float y, float h)
    {
        bool side = screen == 1, wide = side && S.side.wide; if (Small("存为模板", LibX, y, LibW - 10, H_ != null)) SaveTemplate(); y += 46; h -= 46; var l = A.HudsFor(O.panel).OrderBy(q => !q.own).ToArray(); int cols = Cols(side && !wide ? 76 : wide ? 190 : 130, wide ? 1 : 2); float gap = 10, w = (LibW - 10 - (cols - 1) * gap) / cols, ih = side ? wide ? w / 4 : w * 4 : w * 1080 / 2240, ch = ih + 28; int n = l.Length + 1;
        Area("t", LibX - 4, y, LibW + 4, h, (n + cols - 1) / cols * ch + 8, y0 =>
        {
            for (int i = 0; i < n; i++)
            {
                float cx = LibX + i % cols * (w + gap), cy = y0 + 4 + i / cols * ch; if (cy > y + h || cy + ch < y) continue; if (i == 0) { Card(cx, cy, w, ih, H_ == null); T("无文字", cx + w / 2, cy + ih / 2 + 5, 13, Grey, .5f); Pull(cx, cy, w, ih, "无文字", null, () => { Select(null); undo.Clear(); redo.Clear(); A.ShowHud(O, ""); }); continue; }
                var q = l[i - 1]; bool on = O.set.hud == q.name; Card(cx, cy, w, ih, on); var t = q.own ? Miniature(q) : Thumb(q.Preview); if (t) { float s = Mathf.Min((w - 4) / t.width, (ih - 4) / t.height), tw = t.width * s, th = t.height * s; Image(t, cx + (w - tw) / 2, cy + (ih - th) / 2, tw, th); } T(Cut(q.name, 12, w), cx, cy + ih + 17, 12, on ? Bar : Grey);
                Pull(cx, cy, w, ih, q.name, null, () => { Select(null); undo.Clear(); redo.Clear(); if (!q.own) A.Show(O, App.Output.OwnGround); else if (O.page == null) A.Show(O, ""); A.ShowHud(O, q.name); });   // a theme of TURZX brings its own background; the page first, because it brings its own writing
            }
        });
    }
    void SaveTemplate() { var d = Path.Combine(PageList.Content, "HUD", O.panel == Panel.Side ? "侧屏" : "水冷屏"); int i = 1; while (Directory.Exists(Path.Combine(d, "我的模板 " + i))) i++; bool f = H_.t.foreign; H_.t.foreign = false; H_.Save(Path.Combine(d, "我的模板 " + i)); H_.t.foreign = f; A.Refresh(); lib = 2; scroll["t"] = 0; }

    // ---------- own films and pictures ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Dialog { public int size; public IntPtr owner, inst; public string filter, custom; public int maxCustom, index; public IntPtr file; public int maxFile; public string title; public int maxTitle; public string dir, caption; public int flags; public short off, ext; public string defExt; public IntPtr data, hook; public string template; public IntPtr r; public int r2, flagsEx; }
    [DllImport("comdlg32", CharSet = CharSet.Unicode)] static extern bool GetOpenFileNameW(ref Dialog d);
    void AddFiles()
    {
        down = false; var buf = Marshal.AllocHGlobal(65536); Marshal.Copy(new byte[65536], 0, buf, 65536); var d = new Dialog { size = Marshal.SizeOf<Dialog>(), owner = GetActiveWindow(), filter = "视频、图片和场景包\0*.mp4;*.webm;*.mov;*.png;*.jpg;*.jpeg;*.huiye\0\0", file = buf, maxFile = 32768, caption = "添加到" + (screen == 0 ? "水冷屏" : "副屏"), flags = 0x81A08 };
        if (GetOpenFileNameW(ref d))
        {
            var s = Marshal.PtrToStringUni(buf, 32768).Split('\0').TakeWhile(q => q != "").ToArray(); foreach (var f in s.Length == 1 ? s : s.Skip(1).Select(q => Path.Combine(s[0], q))) try
                {
                    if (Path.GetExtension(f).ToLower() == ".huiye") { ScenePacks.Unpack(f); continue; } var to = Path.Combine(PageList.Content, screen == 0 ? "水冷屏" : "侧屏", Path.GetExtension(f).ToLower() is ".png" or ".jpg" or ".jpeg" ? "图片" : "视频"); Directory.CreateDirectory(to); to = Path.Combine(to, Path.GetFileName(f)); if (!File.Exists(to)) File.Copy(f, to);
                } catch (Exception e) { Debug.LogError(f + ": " + e.Message); Tell(Path.GetFileName(f) + "：" + e.Message); }
            A.Refresh(); foreach (var t in thumbs.Values.Concat(small.Values)) if (t) { t.Release(); Destroy(t); } thumbs.Clear(); small.Clear();   // a newer scene brings new previews
        }
        Marshal.FreeHGlobal(buf);
    }
}
