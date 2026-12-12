using UnityEngine;

/// <summary>Draws text, bars, rings and pictures straight into a picture. No canvas, no camera. Places in pixels from the top left corner.</summary>
public static class Pen
{
    static Material mat; static Texture white; public static Material Mat { get { if (!mat) { mat = new Material(Shader.Find("Library3D/Flat")) { hideFlags = HideFlags.DontSave }; white = Texture2D.whiteTexture; } return mat; } }
    static RenderTexture before;   // what was drawn on until then
    public static void Begin(RenderTexture rt, float w, float h, bool clear = false) { _ = Mat; before = RenderTexture.active; Graphics.SetRenderTarget(rt); if (clear) GL.Clear(false, true, Color.clear); GL.PushMatrix(); GL.LoadPixelMatrix(0, w, h, 0); }
    public static void End() { GL.PopMatrix(); RenderTexture.active = before; }
    static void V(float x, float y, float u, float v) { GL.TexCoord2(u, v); GL.Vertex3(x, y, 0); }
    static void Start(Texture t, int pass, int kind) { mat.mainTexture = t; mat.SetPass(pass); GL.Begin(kind); }

    static bool Find(FontFile f, char c, out UnityEngine.TextCore.Glyph g, out Texture t) { var a = f.Has(c) ? f : Fonts.Spare; g = null; t = null; if (!a.Has(c)) return false; g = a.font.characterLookupTable[c].glyph; t = a.font.atlasTextures[g.atlasIndex]; return g != null; }
    public static float Width(string s, FontFile f, float px, float gap = 0) { float k = px / FontFile.Size, w = 0; foreach (var c in s) if (Find(f, c, out var g, out _)) w += g.metrics.horizontalAdvance * k + gap; return s.Length > 0 ? w - gap : 0; }
    /// <summary>align: 0 = x is the left end, .5 = the middle, 1 = the right end; y: the base line. Returns the width.</summary>
    public static float Text(string s, FontFile f, float px, float x, float y, Color col, float align = 0, float gap = 0)
    {
        if (string.IsNullOrEmpty(s)) return 0; const float e = 4; float k = px / FontFile.Size, w = Width(s, f, px, gap); x -= w * align; Texture now = null;
        foreach (var c in s)
        {
            if (!Find(f, c, out var g, out var t)) continue; if (t != now) { if (now) GL.End(); now = t; Start(t, 0, GL.QUADS); GL.Color(col); }
            var m = g.metrics; var r = g.glyphRect; if (r.width > 0) { float l = x + (m.horizontalBearingX - e) * k, R = l + (r.width + 2 * e) * k, T = y - (m.horizontalBearingY + e) * k, B = T + (r.height + 2 * e) * k, u0 = (r.x - e) / t.width, u1 = (r.x + r.width + e) / t.width, v0 = (r.y - e) / t.height, v1 = (r.y + r.height + e) / t.height; V(l, T, u0, v1); V(R, T, u1, v1); V(R, B, u1, v0); V(l, B, u0, v0); } x += m.horizontalAdvance * k + gap;
        }
        if (now) GL.End(); return w;
    }
    public static void Box(float x, float y, float w, float h, Color a, Color b, bool down = false)
    {
        Start(white, 1, GL.QUADS); GL.Color(a); V(x, y, .5f, .5f); GL.Color(down ? a : b); V(x + w, y, .5f, .5f); GL.Color(b); V(x + w, y + h, .5f, .5f); GL.Color(down ? b : a); V(x, y + h, .5f, .5f); GL.End();
    }
    public static void Box(float x, float y, float w, float h, Color c) => Box(x, y, w, h, c, c);
    /// <summary>Field with round corners; line > 0: only its outline.</summary>
    public static void Round(float x, float y, float w, float h, float r, float line, Color c)
    {
        Start(white, 4, GL.QUADS); GL.Color(c); void P(float px, float py) { GL.MultiTexCoord3(0, px, py, line); GL.MultiTexCoord3(1, w / 2, h / 2, Mathf.Min(r, w / 2, h / 2)); GL.Vertex3(x + w / 2 + px, y + h / 2 + py, 0); } float e = 1; P(-w / 2 - e, -h / 2 - e); P(w / 2 + e, -h / 2 - e); P(w / 2 + e, h / 2 + e); P(-w / 2 - e, h / 2 + e); GL.End();
    }
    /// <summary>Part of a ring; angles in degrees, 0 = right, clockwise.</summary>
    public static void Ring(float cx, float cy, float r0, float r1, float from, float sweep, Color a, Color b)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(sweep) / 3)); Start(white, 1, GL.TRIANGLE_STRIP); for (int i = 0; i <= n; i++) { float t = (from + sweep * i / n) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(t), Mathf.Sin(t)); GL.Color(Color.Lerp(a, b, (float)i / n)); V(cx + d.x * r0, cy + d.y * r0, .5f, .5f); V(cx + d.x * r1, cy + d.y * r1, .5f, .5f); } GL.End();
    }
    public static void Curve(Vector2[] p, float floor, float width, Color line, Color fill)
    {
        if (p.Length < 2) return; if (fill.a > 0) { Start(white, 1, GL.TRIANGLE_STRIP); GL.Color(fill); foreach (var q in p) { V(q.x, q.y, .5f, .5f); V(q.x, floor, .5f, .5f); } GL.End(); }
        Start(white, 1, GL.QUADS); GL.Color(line); for (int i = 1; i < p.Length; i++) { var d = p[i] - p[i - 1]; var s = new Vector2(-d.y, d.x).normalized * Mathf.Max(width, 1) / 2; V(p[i - 1].x + s.x, p[i - 1].y + s.y, .5f, .5f); V(p[i].x + s.x, p[i].y + s.y, .5f, .5f); V(p[i].x - s.x, p[i].y - s.y, .5f, .5f); V(p[i - 1].x - s.x, p[i - 1].y - s.y, .5f, .5f); } GL.End();
    }
    /// <summary>Part of a picture; part: in shares of it, from its top left corner.</summary>
    public static void Part(Texture t, Rect at, Rect part) { Start(t, 1, GL.QUADS); GL.Color(Color.white); V(at.xMin, at.yMin, part.xMin, 1 - part.yMin); V(at.xMax, at.yMin, part.xMax, 1 - part.yMin); V(at.xMax, at.yMax, part.xMax, 1 - part.yMax); V(at.xMin, at.yMax, part.xMin, 1 - part.yMax); GL.End(); }
    /// <summary>A shape in one colour (only the cover of the picture counts).</summary>
    public static void Logo(Texture t, float x, float y, float size, Color c) { Start(t, 1, GL.QUADS); GL.Color(c); V(x, y, 0, 1); V(x + size, y, 1, 1); V(x + size, y + size, 1, 0); V(x, y + size, 0, 0); GL.End(); }
    /// <summary>turn: degrees, clockwise, about (cx, cy) inside the picture.</summary>
    public static void Picture(Texture t, float x, float y, float w, float h, float turn = 0, float cx = 0, float cy = 0)
    {
        if (!t) return; float a = turn * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); Start(t, 1, GL.QUADS); GL.Color(Color.white); void P(float px, float py, float u, float v) { float dx = px - cx, dy = py - cy; V(x + cx + dx * c - dy * s, y + cy + dx * s + dy * c, u, v); } P(0, 0, 0, 1); P(w, 0, 1, 1); P(w, h, 1, 0); P(0, h, 0, 0); GL.End();
    }
}
