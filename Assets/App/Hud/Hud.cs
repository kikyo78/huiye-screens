using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// What is written over a background: a list of items, each with its place, font, colour and number. The file format is the one of the TURZX themes (theme.json),
/// so its 59 themes and our own layouts are the same thing. Every field can be changed in the window; own layouts are in Content/HUD/(水冷屏|侧屏)/(name)/theme.json.
/// Colours may also be a word: auto = ink that fits the ground (dark on bright, light on dark), paper = its opposite, accent = our orange, theme = the colour of the background's own style; "auto:0.6" = with 60 % cover. Font "theme" = the font of the background's style.
/// </summary>
public class Hud
{
    [Serializable] public class Theme { public string name = ""; public int width, height; public string video = "", themePic = "", films = ""; public bool foreign; public float glow; public List<Item> items = new(); }
    [Serializable] public class Data { public string DataName = "", Value = "", ValueWithUnit = "", DisplayName = ""; public bool ShowUnit = true, Long; public float Rate; public int queueLen; }   // Long: unit in full ("4310 MHz"), otherwise as TURZX writes it ("4310M")
    [Serializable] public class Align { public int index; }
    [Serializable] public class FontConfig { public string name = "", color = ""; public float size, interval; public bool isBold, plain; public Align alignment = new(); }   // plain: size in pixels and y = base line; otherwise as Windows measures it (points, y = top)
    /// <summary>group: what belongs together, such as the name, number and unit of "CPU 温度"; it is chosen and moved as one. role: name, value, unit, or empty.</summary>
    [Serializable] public class Item
    {
        public string type = "GraphItem", group = "", role = "", DisplayName = "", bitmap = "", FrontColor = "", BackColor = "", GradientColor = "", LineColor = "", FillColor = "", BorderColor = ""; public bool hide, useGradient, fillBack, trBack, useSubsection, useBlock, rollDirection; public Data m_data = new(); public FontConfig fontConfig = new();
        public float posX, posY, width, height, lineWidth, radius, direction, SplitBlockWidth, SplitBlankWidth, archWidth, diameter, startPer, totalAngel, maxValue, borderWidth, centerX, centerY, angle, endAngle, zoom_rate = 1;
        [NonSerialized] public string shown = ""; [NonSerialized] public float rate; [NonSerialized] public Texture2D pic; [NonSerialized] public Queue<float> past; [NonSerialized] public Rect box;
        public string Variant => DisplayName.Contains("_") ? DisplayName[(DisplayName.IndexOf('_') + 1)..] : "";
        public Item Copy() { var c = JsonUtility.FromJson<Item>(JsonUtility.ToJson(this)); c.pic = pic; return c; }
    }
    /// <summary>The look the background asks for.</summary>
    public struct Look { public Color ink, paper, accent, theme; public string font; public float glow, shade; public int cell; }

    public readonly string dir, name; public readonly Panel panel; public readonly bool own; public Theme t { get; private set; } public int version; public Matrix4x4 place = Matrix4x4.identity; public static bool Saved;   // own: made here, can be changed. Saved: show the numbers stored in the theme (to compare with TURZX's own preview)
    readonly string films; VideoPlayer film; float next; readonly TextLayer layer = new(); bool ground; string numbers = "";
    public Hud(Panel p, string d, string label, bool mine, string filmFolder = "") { panel = p; dir = d; name = label; own = mine; films = filmFolder; }
    public Theme Load() { if (t != null) return t; t = JsonUtility.FromJson<Theme>(File.ReadAllText(Path.Combine(dir, "theme.json"))); if (!own) { t.foreign = true; if (t.films == "") t.films = films; } return t; }
    /// <summary>The copy the user changes; templates stay as they are.</summary>
    public static string WorkDir(Panel p, string owner = null) { owner ??= Owner[(int)p] ?? ""; return Path.Combine(Settings.Folder, "正在用", (p == Panel.Cooler ? "水冷屏" : PageList.SideWide ? "副屏横放" : "副屏竖放") + (owner == "" ? "" : " · " + string.Join("_", owner.Split(Path.GetInvalidFileNameChars())))); }
    public static readonly string[] Owner = new string[2];   // for each screen: the page whose writing is shown (see Settings.Readout); null: none yet
    public Hud WorkCopy() { var d = WorkDir(panel); if (d == dir) return this; Load(); if (Directory.Exists(d)) Directory.Delete(d, true); Save(d); var w = new Hud(panel, d, name, !t.foreign, t.films) { t = t, place = place }; Close(); t = null; return w; }   // the copy takes over the items; the template is read again when it is needed
    public bool Wide => panel == Panel.Side && Load().width > t.height; public bool Turned => panel == Panel.Side && Wide != PageList.SideWide;   // Wide: made for a screen on its side. Turned: does not fit the way the screen stands, so it is shown turned by 90 degrees
   public string Preview => Path.Combine(dir, string.IsNullOrEmpty(Load().themePic) ? "-" : t.themePic); public bool HasGround => !own;
    public void Save(string folder) { Directory.CreateDirectory(folder); if (folder != dir) foreach (var i in t.items) if (i.bitmap != "" && File.Exists(Path.Combine(dir, i.bitmap))) File.Copy(Path.Combine(dir, i.bitmap), Path.Combine(folder, i.bitmap), true); File.WriteAllText(Path.Combine(folder, "theme.json"), JsonUtility.ToJson(t, true)); }
    public string Text { get => JsonUtility.ToJson(t); set { bool g = ground; Close(); t = JsonUtility.FromJson<Theme>(value); Open(g); } }   // for undo

    /// <summary>withGround: also its own film or picture; false: only the writing, over another background.</summary>
    public void Open(bool withGround)
    {
        Load(); ground = withGround && HasGround; next = 0; version++; foreach (var i in t.items) Picture(i);
        if (ground && Application.isPlaying && !string.IsNullOrEmpty(t.video)) { var f = Path.Combine(PageList.Content, t.films, t.video); if (File.Exists(f)) { film = new GameObject("主题 " + name).AddComponent<VideoPlayer>(); film.source = VideoSource.Url; film.url = f; film.isLooping = true; film.renderMode = VideoRenderMode.APIOnly; film.audioOutputMode = VideoAudioOutputMode.None; film.Play(); } }
    }
    public void Picture(Item i)
    {
        if (i.pic) Destroy(i.pic); i.pic = null; if (i.bitmap == "" || i.type == "GraphItem" || (i.type == "GraphAnimation" && !ground)) return; var f = Path.Combine(dir, i.bitmap); if (!File.Exists(f)) return;
        i.pic = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; i.pic.LoadImage(File.ReadAllBytes(f)); i.pic.Apply(false, !(i.type == "GraphImage" && !ground));
        if (i.type == "GraphImage" && !ground && i.pic.width >= t.width * .9f && i.pic.height >= t.height * .9f) { var p = i.pic.GetPixels32(); int full = 0; for (int k = 0; k < p.Length; k += 97) if (p[k].a > 250) full++; if (full > p.Length / 97 * .8f) { Destroy(i.pic); i.pic = null; } else i.pic.Apply(false, true); }   // a full picture is a background: not over ours
    }
    static float Share(string n, float v) => Mathf.Clamp01(v / (n.EndsWith("CLOCK") ? 6000 : n.EndsWith("PWR") ? 300 : n.EndsWith("FAN") && n != "COOLERFAN" || n == "WATERPUMP" ? 3600 : n.EndsWith("SPEED") ? 10240 : 100));   // how full a bar is
    int seen = -1;
    /// <summary>Fills in the numbers; tick: a second has passed, curves get their next point.</summary>
    static string Numbers(List<Item> items, bool tick)
    {
        var b = new System.Text.StringBuilder(); foreach (var i in items)
        {
            var d = i.m_data; i.shown = ""; if (d == null || d.DataName == "") continue;
            if (Saved) { i.shown = d.ShowUnit ? d.ValueWithUnit : d.Value; i.rate = d.Rate; continue; }
            i.shown = d.DataName == "StaticText" ? d.ValueWithUnit : d.Long ? Readings.Show(d.DataName) : Readings.Text(d.DataName, i.Variant, d.ShowUnit); var v = Readings.Get(d.DataName); i.rate = float.IsNaN(v) ? 0 : Share(d.DataName, v); b.Append(i.shown).Append('|'); if (i.type != "GraphItem") b.Append((int)(i.rate * 200)).Append('|');
            if (i.type == "GraphLine") { i.past ??= new(); if (tick) { i.past.Enqueue(float.IsNaN(v) ? 0 : v); while (i.past.Count > Mathf.Max(d.queueLen, 10)) i.past.Dequeue(); b.Append(Time.frameCount); } }
        }
        return b.ToString();
    }
    /// <summary>Draws some items at the place set with GL; for small pictures of components.</summary>
    public static Rect Paint(List<Item> items, Look look) { Numbers(items, Time.frameCount % 10 == 0); Rect r = default; bool any = false; foreach (var i in items) if (!i.hide) { One(i, 0, 0, look); if (i.box.width <= 0) continue; r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, i.box.xMin), Mathf.Min(r.yMin, i.box.yMin), Mathf.Max(r.xMax, i.box.xMax), Mathf.Max(r.yMax, i.box.yMax)) : i.box; any = true; } return r; }
    static Color C(string s, Look k) { if (string.IsNullOrEmpty(s)) return Color.clear; float a = 1; int q = s.IndexOf(':'); if (q > 0) { float.TryParse(s[(q + 1)..], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a); s = s[..q]; } Color c; switch (s) { case "auto": c = k.ink; break; case "paper": c = k.paper; break; case "accent": c = k.accent; break; case "theme": c = k.theme; break; default: if (!ColorUtility.TryParseHtmlString(s, out c)) return Color.clear; break; } c.a *= a; return c; }
    static FontFile F(FontConfig c, Look k) => Fonts.Get(c.name == "theme" || c.name == "" ? k.font : c.name, c.isBold);

    /// <summary>x, y: moved by so many pixels; zoom: size of the whole layout.</summary>
    public void Draw(RenderTexture screen, Look look, float x = 0, float y = 0, float zoom = 1)
    {
        if (Time.realtimeSinceStartup >= next || !Application.isPlaying) { next = Time.realtimeSinceStartup + 1; numbers = Numbers(t.items, true); seen = version; } else if (seen != version) { numbers = Numbers(t.items, false); seen = version; }
        float w = t.width, h = t.height, W = screen.width, H = screen.height, k = (Turned ? Mathf.Min(H / w, W / h) : Mathf.Min(W / w, H / h)) * zoom;
        var m = Turned ? Matrix4x4.TRS(new Vector3((W + h * k) / 2 + x, (H - w * k) / 2 + y), Quaternion.Euler(0, 0, 90), new Vector3(k, k, 1)) : Matrix4x4.TRS(new Vector3((W - w * k) / 2 + x, (H - h * k) / 2 + y), Quaternion.identity, new Vector3(k, k, 1));   
        place = m; if (ground) { Pen.Begin(screen, W, H); GL.Clear(false, true, Color.black); GL.MultMatrix(m); if (film && film.texture) { var v = film.texture; if (Wide && v.height > v.width) Pen.Picture(v, (w - h) / 2, (h - w) / 2, h, w, -90, h / 2, w / 2); else Pen.Picture(v, 0, 0, w, h); } else { var s = t.items.FirstOrDefault(i => i.type == "GraphAnimation"); if (s != null) Pen.Picture(s.pic, 0, 0, w, h); } Pen.End(); }
        float glow = look.glow * (own ? t.glow : 0); if (layer.Fresh(numbers + version + look.ink + look.theme + look.accent + look.font + k + "," + x + "," + y + "," + look.cell + glow)) layer.Write(screen.width, screen.height, own ? Mathf.Max(1, look.cell) : 1, glow > 0 || look.shade > 0 ? (panel == Panel.Side ? 22 : 34) * k : 0, () =>
        {
            GL.MultMatrix(m); var r = new Rect(0, 0, 0, 0); bool any = false; foreach (var i in t.items) if (!i.hide) { One(i, w, h, look); if (i.box.width <= 0) continue; var a = m.MultiplyPoint(i.box.min); var b = m.MultiplyPoint(i.box.max); var q = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)); r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, q.xMin), Mathf.Min(r.yMin, q.yMin), Mathf.Max(r.xMax, q.xMax), Mathf.Max(r.yMax, q.yMax)) : q; any = true; } return r;
        });
        layer.Draw(screen, glow, own ? look.shade : 0);
    }
    static void Frame(float x, float y, float w, float h, float l, Color c) { Pen.Box(x, y, w, l, c); Pen.Box(x, y + h - l, w, l, c); Pen.Box(x, y, l, h, c); Pen.Box(x + w - l, y, l, h, c); }
    static void One(Item i, float W, float H, Look look)
    {
        i.box = new Rect(i.posX, i.posY, i.width, i.height); Color front = C(i.FrontColor, look), back = C(i.BackColor, look), grad = C(i.GradientColor, look);
        switch (i.type)
        {
            case "GraphAnimation": i.box = default; break;
            case "GraphImage": if (i.pic) { Pen.Picture(i.pic, i.posX, i.posY, i.pic.width, i.pic.height); i.box = new Rect(i.posX, i.posY, i.pic.width, i.pic.height); } break;
            case "GraphClock": if (i.pic) { Pen.Picture(i.pic, i.centerX + i.posX, i.centerY + i.posY, i.pic.width * i.zoom_rate, i.pic.height * i.zoom_rate, i.angle + (i.endAngle - i.angle) * i.rate, -i.posX, -i.posY); i.box = new Rect(i.centerX - 220, i.centerY - 220, 440, 440); } break;   // a hand: turns about the centre
            case "GraphItem":
            {
                var c = i.fontConfig; var f = F(c, look); int al = c.alignment.index; if (c.plain) { float w = Pen.Text(i.shown, f, c.size, i.posX, i.posY, C(c.color, look), al * .5f, c.interval); i.box = new Rect(i.posX - w * al * .5f, i.posY - c.size * .74f, w, c.size * .78f); }
                else { float px = c.size * 96 / 72f, pad = px / 6, x = al == 0 ? i.posX + pad : al == 1 ? i.posX : i.posX - pad, y = i.posY + f.ascent * px, w = Pen.Text(i.shown, f, px, x, y, C(c.color, look), al * .5f, c.interval); i.box = new Rect(x - w * al * .5f, y - px * .74f, w, px * .78f); } break;
            }
            case "Box": if (i.radius > 0) Pen.Round(i.posX, i.posY, i.width, i.height, i.radius, i.lineWidth, front); else if (i.lineWidth > 0) Frame(i.posX, i.posY, i.width, i.height, i.lineWidth, front); else Pen.Box(i.posX, i.posY, i.width, i.height, front); break;   // rule, filled field, pill or frame
            case "GraphStatuBar":
            {
                bool up = i.direction >= 2; float len = i.width, thick = i.height, BW = up ? thick : len, BH = up ? len : thick, on = len * i.rate; i.box = new Rect(i.posX, i.posY, BW, BH); if (i.fillBack) Pen.Box(i.posX, i.posY, BW, BH, back); var end = i.useGradient ? grad : front;
                void Part(float s, float e) { var p = Color.Lerp(front, end, s / len); var q = Color.Lerp(front, end, e / len); if (i.direction == 0) Pen.Box(i.posX + s, i.posY, e - s, thick, p, q); else if (i.direction == 1) Pen.Box(i.posX + len - e, i.posY, e - s, thick, q, p); else if (i.direction == 2) Pen.Box(i.posX, i.posY + len - e, thick, e - s, q, p, true); else Pen.Box(i.posX, i.posY + s, thick, e - s, p, q, true); }
                float a = i.SplitBlockWidth, b = a + i.SplitBlankWidth; if (i.useSubsection && a > 0 && b > 0) for (float s = 0; s < on; s += b) Part(s, Mathf.Min(s + a, on)); else if (on > 0) Part(0, on); if (i.lineWidth > 0) Frame(i.posX, i.posY, BW, BH, i.lineWidth, front); break;
            }
            case "GraphArchBar":
            {
                float r = i.diameter / 2, r0 = Mathf.Max(0, r - i.archWidth), x = i.posX + r, y = i.posY + r, from = i.startPer * 3.6f - 90, all = i.totalAngel, on = all * i.rate; i.box = new Rect(i.posX, i.posY, i.diameter, i.diameter); if (!i.trBack) Pen.Ring(x, y, r0, r, from, all, back, back); var end = i.useGradient ? grad : front; float a = i.SplitBlockWidth / r * Mathf.Rad2Deg, b = a + i.SplitBlankWidth / r * Mathf.Rad2Deg;
                if (i.useBlock && a > 0) for (float s = 0; s < on; s += b) { var c = Color.Lerp(front, end, s / all); Pen.Ring(x, y, r0, r, from + s, Mathf.Min(a, on - s), c, c); } else if (on > 0) Pen.Ring(x, y, r0, r, from, on, front, Color.Lerp(front, end, i.rate)); break;
            }
            case "GraphLine":
            {
                if (i.borderWidth > 0) Frame(i.posX, i.posY, i.width, i.height, i.borderWidth, C(i.BorderColor, look)); var v = i.past?.ToArray() ?? Array.Empty<float>(); float top = Mathf.Max(i.maxValue, v.DefaultIfEmpty(1).Max(), 1), step = i.width / Mathf.Max(Mathf.Max(i.m_data.queueLen, 10) - 1, 1);
                Pen.Curve(v.Select((q, n) => new Vector2(i.rollDirection ? i.posX + (v.Length - 1 - n) * step : i.posX + i.width - (v.Length - 1 - n) * step, i.posY + i.height * (1 - q / top))).ToArray(), i.posY + i.height, i.lineWidth, C(i.LineColor, look), C(i.FillColor, look)); break;
            }
        }
    }
    public void Close() { if (film) Destroy(film.gameObject); film = null; layer.Close(); if (t != null) foreach (var i in t.items) { if (i.pic) Destroy(i.pic); i.pic = null; } }
    static void Destroy(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

    /// <summary>All layouts there are: our own first, then the themes of TURZX.</summary>
    public static List<Hud> Find()
    {
        var l = new List<Hud>(); void Own(Panel p, string d) { if (Directory.Exists(d)) foreach (var x in Directory.EnumerateDirectories(d).OrderBy(x => x)) if (File.Exists(Path.Combine(x, "theme.json")))
                    {   // two of the same name: the one out of a scene pack gets the name of the pack in front; a damaged one is left out
                        var n = Path.GetFileName(x); if (l.Any(q => q.panel == p && q.name == n)) n = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(d))) + " · " + n;
                        var h = new Hud(p, x, n, true); try { if (h.Load() is { width: > 0, height: > 0 }) l.Add(h); } catch (Exception e) { Debug.LogError(x + ": " + e.Message); }
                    } } foreach (var b in ScenePacks.Folders.Prepend(PageList.Content)) { Own(Panel.Cooler, Path.Combine(b, "HUD", "水冷屏")); Own(Panel.Side, Path.Combine(b, "HUD", "侧屏")); }
        var root = Path.Combine(PageList.Content, "侧屏"); if (Directory.Exists(root)) foreach (var set in Directory.EnumerateDirectories(root, "主题*")) { var s = Path.GetFileName(set)[2..].Trim('_'); foreach (var d in Directory.EnumerateDirectories(set)) if (File.Exists(Path.Combine(d, "theme.json"))) l.Add(new Hud(Panel.Side, d, Path.GetFileName(d) + (s == "" ? "" : "（" + s + "）"), false, s == "" ? "侧屏/视频" : "侧屏/视频_" + s)); }
        return l;
    }
}
