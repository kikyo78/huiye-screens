using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>The window of the program, drawn with Pen: a coloured bar at the left, dark field at the right, name left and control right. The letters keep their size; a larger window gives more room to the picture and the lists. It is only drawn again when something happens.</summary>
public partial class Window : MonoBehaviour
{
    public const string Title = "辉叶", Sub = "双屏控制", Version = "0.3.0";   // name of the program: change it here
    static readonly Color Bar = H("#F29A3C"), Ink = H("#141814"), Ground = H("#1B201C"), Field = H("#262C27"), Line = H("#343B35"), White = H("#EEF0EA"), Grey = H("#98A198");
    static Color H(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; } const float SideBar = 88, L = 112; float W = 1440, HH = 900; float R => W - 24;   // size of the window in units of the layout
   
    App A => App.I; Settings S => A.S; FontFile text, num; RenderTexture win; Texture2D logo; float k = 1, next; Vector2 mouse, from; bool down, pressed, released; float wheel; string hot = "", page = "屏幕"; readonly Dictionary<string, float> scroll = new(); bool dirty = true, shift, free, twice, panning; Vector2 panAt; string typed = "";

    // ---------- small parts ----------
    float T(string s, float x, float y, float z, Color c, float align = 0, bool bold = false) => Pen.Text(s, bold ? Fonts.Get("Noto Sans SC", true) : text, z, x, y, c, align);
    bool Over(float x, float y, float w, float h) => mouse.x >= x && mouse.x < x + w && mouse.y >= y && mouse.y < y + h && InClip(mouse.y); float clip0 = 0, clip1 = 9999; bool InClip(float y) => y >= clip0 && y < clip1;
    bool Click(float x, float y, float w, float h) => released && Over(x, y, w, h) && from.x >= x && from.x < x + w && from.y >= y && from.y < y + h && InClip(from.y);
    static void Fill(float x, float y, float w, float h, float r, Color c) => Pen.Round(x, y, w, h, r, 0, c); static void Edge(float x, float y, float w, float h, float r, Color c, float l = 1.5f) => Pen.Round(x, y, w, h, r, l, c);
    string Cut(string s, float z, float w) { if (Pen.Width(s, text, z) <= w) return s; while (s.Length > 1 && Pen.Width(s + "…", text, z) > w) s = s[..^1]; return s + "…"; }
    bool Button(string s, float x, float y, float w, bool strong = false) { bool o = Over(x, y, w, 34); Fill(x, y, w, 34, 17, strong ? Bar : o ? Line : Field); if (!strong) Edge(x, y, w, 34, 17, Line); T(s, x + w / 2, y + 22.5f, 14, strong ? Ink : White, .5f); return Click(x, y, w, 34); }
    bool Check(string s, float right, float y, ref bool v) { float w = Pen.Width(s, text, 15) + 30, x = right - w; if (v) { Fill(x, y - 14, 18, 18, 4, Bar); Pen.Curve(new[] { new Vector2(x + 4, y - 5), new Vector2(x + 8, y - 1), new Vector2(x + 14.5f, y - 9.5f) }, 0, 2.4f, Ink, Color.clear); } else Edge(x, y - 14, 18, 18, 4, Grey); T(s, x + 28, y, 15, White); if (!Click(x - 4, y - 20, w + 8, 28)) return false; v = !v; A.Changed(); return true; }
    /// <summary>One of several; returns true when the choice changed.</summary>
    bool Choice(string[] n, float right, float y, ref int v, float z = 14) { var w = n.Select(s => Pen.Width(s, text, z) + 26).ToArray(); float x = right - w.Sum(); Fill(x - 3, y - 21, w.Sum() + 6, 34, 17, Field); for (int i = 0; i < n.Length; i++) { if (i == v) Fill(x, y - 18, w[i], 28, 14, Bar); T(n[i], x + w[i] / 2, y + 1, z, i == v ? Ink : White, .5f); if (Click(x, y - 18, w[i], 28) && i != v) { v = i; A.Changed(); return true; } x += w[i]; } return false; }
    /// <summary>The same, starting at a left edge; end: where it ends.</summary>
    bool ChoiceAt(string[] n, float left, float y, ref int v, float z, out float end) { end = left + 3 + n.Sum(s => Pen.Width(s, text, z) + 26); bool r = Choice(n, end, y, ref v, z); end += 3; return r; }
    bool Slider(string id, float x, float y, float w, ref float v, float a, float b, Func<float, string> show = null) { float t = Mathf.InverseLerp(a, b, v); Pen.Box(x, y - 1.5f, w, 3, Line); Pen.Box(x, y - 1.5f, w * t, 3, Bar); Fill(x + w * t - 7, y - 7, 14, 14, 7, White); if (show != null) T(show(v), x + w + 14, y + 5, 14, Grey); if (pressed && Over(x - 8, y - 12, w + 16, 24)) hot = id; if (hot != id || !down) return false; float n = Mathf.Lerp(a, b, Mathf.Clamp01((mouse.x - x) / w)); if (n == v) return false; v = n; A.Changed(); return true; }
    /// <summary>A switch; x: its right end.</summary>
    bool Switch(float x, float y, bool on) { Fill(x - 34, y, 34, 18, 9, on ? Bar : Line); Fill(on ? x - 16 : x - 32, y + 2, 14, 14, 7, on ? Ink : Grey); return Click(x - 40, y - 6, 46, 30); }
    void Rule(float y, float x = L, float r = 0) => Pen.Box(x, y, (r == 0 ? R : r) - x, 1, Line); void Row(string s, float y, float x = L) => T(s, x, y, 16, White, 0, true);
    static void Image(Texture t, float x, float y, float w, float h) => Pen.Picture(t, x, y, w, h);
    /// <summary>A field that scrolls; the content is cut off at its edges.</summary>
    float Area(string id, float x, float y, float w, float h, float all, Action<float> draw)
    {
        scroll.TryGetValue(id, out var s); if (wheel != 0 && Over(x, y, w, h)) { s += wheel * 36; wheel = 0; } s = Mathf.Clamp(s, 0, Mathf.Max(0, all - h)); scroll[id] = s; clip0 = y; clip1 = y + h; GL.PopMatrix(); GL.Viewport(new Rect(x * k, win.height - (y + h) * k, w * k, h * k)); GL.PushMatrix(); GL.LoadPixelMatrix(x, x + w, y + h, y); draw(y - s); GL.PopMatrix(); GL.Viewport(new Rect(0, 0, win.width, win.height)); GL.PushMatrix(); Matrix(); clip0 = 0; clip1 = 9999;
        if (all > h) Fill(x + w - 5, y + h * s / all, 4, h * h / all, 2, Line); return s;
    }
    void Matrix() { GL.LoadPixelMatrix(0, W, HH, 0); }

    // ---------- small pictures for the lists: read one at a time, kept small ----------
    readonly Dictionary<string, RenderTexture> thumbs = new(); int loaded;
    Texture Thumb(string f) { if (string.IsNullOrEmpty(f)) return null; if (thumbs.TryGetValue(f, out var t)) return t; if (loaded++ > 1) { dirty = true; return null; } if (!File.Exists(f)) return thumbs[f] = null; var p = new Texture2D(2, 2); p.LoadImage(File.ReadAllBytes(f)); float q = Mathf.Min(1, 300f / Mathf.Max(p.width, p.height)); t = new RenderTexture(Mathf.Max(1, (int)(p.width * q)), Mathf.Max(1, (int)(p.height * q)), 0); var a = RenderTexture.GetTemporary(p.width / 2 + 1, p.height / 2 + 1, 0); Keep(() => { Graphics.Blit(p, a); Graphics.Blit(a, t); }); RenderTexture.ReleaseTemporary(a); Destroy(p); return thumbs[f] = t; }
    void Keep(Action draw) { var a = RenderTexture.active; GL.PopMatrix(); draw(); Graphics.SetRenderTarget(a); GL.PushMatrix(); Matrix(); }

    // ---------- events come here, the drawing is done once a frame ----------
    void OnGUI()
    {
        var e = Event.current; if (e.type == EventType.Repaint) { var now = e.mousePosition / k; if (now != mouse) { mouse = now; dirty = true; } if (win) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), win, ScaleMode.StretchToFill, false); return; }
        if (e.isMouse || e.type == EventType.ScrollWheel) { mouse = e.mousePosition / k; dirty = true; } if (e.type == EventType.MouseDown && e.button > 0) { panning = true; panAt = mouse; return; } if (e.type == EventType.MouseUp && e.button > 0) { panning = false; return; } if (e.type == EventType.MouseDown) { field = null; down = pressed = true; from = mouse; shift = e.shift; free = e.alt; twice = e.clickCount == 2; } if (e.type == EventType.MouseUp) { down = false; released = true; } if (e.type == EventType.ScrollWheel) wheel += e.delta.y; if (e.type == EventType.KeyDown) { Key(e); dirty = true; }
    }
    void Awake()
    {
#if UNITY_EDITOR
        var c = new GameObject("（只为去掉编辑器的提示）").AddComponent<Camera>(); c.cullingMask = 0; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Ground;
#endif
        logo = Resources.Load<Texture2D>("logo"); Application.wantsToQuit += Quit; Tray.Begin(); }
    void OnDestroy() { Application.wantsToQuit -= Quit; Tray.Close(); }
    [DllImport("user32")] static extern IntPtr GetActiveWindow(); static bool really;
    /// <summary>Ends the program, also when closing the window only takes the window away.</summary>
    public static void Leave() { really = true; Application.Quit(); }
    bool Quit() { if (really || Application.isEditor || A == null || !S.minimise) return true; Tray.Hide(); return false; }
    void Update()
    {
        if (Tray.Leave && !really) Leave();
        if (A == null || Screen.width < 100 || Screen.height < 100) return; if (!win || win.width != Screen.width || win.height != Screen.height) dirty = true; if (Time.unscaledTime > next) { dirty = true; next = Time.unscaledTime + (Application.isFocused ? .1f : 1); } if (!dirty) return; dirty = false; loaded = 0; Draw(Screen.width, Screen.height); pressed = released = twice = false; wheel = 0; if (!down) hot = ""; if (!A.outputs[0].asleep) Application.targetFrameRate = down ? 60 : 30;   // smooth while something is dragged
    }
    void Draw(int w, int h)
    {
        if (!win || win.width != w || win.height != h) { if (win) { win.Release(); Destroy(win); } win = new RenderTexture(w, h, 0) { name = "窗口" }; }
        // the size that Windows asks for; a little larger in a very large window, smaller when not everything would fit
        k = Mathf.Clamp(Screen.dpi > 0 ? Screen.dpi / 96 : 1, Mathf.Min(w / 1900f, h / 1080f), Mathf.Min(w / 1140f, h / 660f)); W = w / k; HH = h / k; text = Fonts.Get("Noto Sans SC"); num = Fonts.Get("Dosis Light");
        var before = RenderTexture.active; _ = Pen.Mat; Graphics.SetRenderTarget(win); GL.Clear(false, true, Ground.linear); GL.PushMatrix(); Matrix(); try { Frame(); } finally { GL.PopMatrix(); RenderTexture.active = before; }
    }
    void Frame()
    {
        Pen.Box(0, 0, SideBar, HH, Bar); Pen.Logo(logo, 23, 22, 42, Ink); T(Title, SideBar / 2, 86, 15, Ink, .5f, true); Nav("屏幕", 120); Nav("状态", 196); Nav("设置", HH - 92);
        if (page == "屏幕") Desk(); else if (page == "状态") Status(); else SettingsPage(); Ghost();
    }
    void Nav(string s, float y) { bool on = page == s; if (on) Fill(12, y, 64, 64, 16, Ink); else if (Over(12, y, 64, 64)) Fill(12, y, 64, 64, 16, new Color(0, 0, 0, .08f)); Icon(s, 35, y + 13, on ? Bar : Ink); T(s, SideBar / 2, y + 52, 13.5f, on ? White : Ink, .5f, true); if (Click(12, y, 64, 64)) { page = s; pick = null; } }
    static void Icon(string s, float x, float y, Color c)
    {
        switch (s) { case "屏幕": Edge(x - 3, y + 3, 16, 11, 2, c, 2); Edge(x + 15, y - 1, 7, 18, 2, c, 2); break; case "状态": for (int i = 0; i < 4; i++) Pen.Box(x + i * 5.4f, y + 16 - new[] { 7, 13, 9, 16 }[i], 3, new[] { 7, 13, 9, 16 }[i], c); break; default: for (int i = 0; i < 3; i++) { Pen.Box(x, y + 2 + i * 6.5f, 19, 2, c); Fill(x + new[] { 11, 3, 9 }[i], y - .5f + i * 6.5f, 7, 7, 3.5f, c); } break; }
    }
    void Head(string s) { T(s, L, 66, 26, White, 0, true); Rule(88); }
}
