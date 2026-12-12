using System;
using UnityEngine;

/// <summary>Text and lines on their own clear picture, with a soft glow. Drawn again only when something changes; each frame it is just laid over the page.</summary>
public class TextLayer
{
    RenderTexture text, soft; string key; Rect used;
    public bool Fresh(string k) { if (k == key && text && text.IsCreated()) return false; key = k; return true; }
    /// <summary>blur: how far the glow reaches, in pixels of the screen. draw: returns the part of the screen it used.</summary>
    public void Write(int W, int H, int cell, float blur, Func<Rect> draw)
    {
        var mode = cell > 1 ? FilterMode.Point : FilterMode.Bilinear; if (!text || text.width != W / cell) { var k = key; Close(); key = k; text = new RenderTexture(W / cell, H / cell, 0) { name = "文字", filterMode = mode }; text.Create(); soft = new RenderTexture(W / 8, H / 8, 0) { name = "光晕", filterMode = mode }; soft.Create(); }
        var was = RenderTexture.active; Pen.Begin(text, W, H, true); used = draw(); Pen.End(); float p = blur + 8; used = Rect.MinMaxRect(Mathf.Max(0, used.xMin - p), Mathf.Max(0, used.yMin - p), Mathf.Min(W, used.xMax + p), Mathf.Min(H, used.yMax + p)); if (blur <= 0) return;
        var m = Pen.Mat; var v = RenderTexture.GetTemporary(W / 4, H / 4, 0); var t = RenderTexture.GetTemporary(W / 8, H / 8, 0); Graphics.Blit(text, v); m.SetVector("_Step", new Vector4(blur / 8 / W, 0)); Graphics.Blit(v, t, m, 2); m.SetVector("_Step", new Vector4(0, blur / 8 / H)); Graphics.Blit(t, soft, m, 2); RenderTexture.active = was; RenderTexture.ReleaseTemporary(v); RenderTexture.ReleaseTemporary(t);
    }
    /// <summary>glow: light around the letters; shade: dark haze behind them.</summary>
    public void Draw(RenderTexture screen, float glow, float shade)
    {
        int W = screen.width, H = screen.height; var m = Pen.Mat; m.SetTexture("_Glow", soft); m.SetVector("_Tint", new Vector4(1, 1, 1, glow)); m.SetVector("_Step", new Vector4(0, 0, 0, shade)); m.mainTexture = text; Pen.Begin(screen, W, H); m.SetPass(3); GL.Begin(GL.QUADS); var r = used; void P(float x, float y) { GL.TexCoord2(x / W, 1 - y / H); GL.Vertex3(x, y, 0); } P(r.xMin, r.yMin); P(r.xMax, r.yMin); P(r.xMax, r.yMax); P(r.xMin, r.yMax); GL.End(); Pen.End();
    }
    public void Close() { if (text) { text.Release(); UnityEngine.Object.DestroyImmediate(text); soft.Release(); UnityEngine.Object.DestroyImmediate(soft); } key = null; }
}
