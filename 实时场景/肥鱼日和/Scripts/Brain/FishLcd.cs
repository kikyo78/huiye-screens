using System;
using UnityEngine;

/// <summary>电饭煲液晶屏：平时大字时间，下面一行小字温度和天气图标；煮饭时写「剩 25 分」，不足一分钟写「快好了」，小字是时间和温度；饭好了闪三下，写「完成」。黑体，大字细、小字用常规粗细（远看才够清楚），左对齐瑞士网格，大量留白。
/// 画进一张 RT（字变了才画，1 秒最多一次；闪的时候 0.4 秒一次），贴到液晶屏材质上。搬进辉叶后可以换成 Pen/Fonts，这里用系统黑体，字体由 Windows 提供，不随包带。</summary>
public sealed class FishLcd : IDisposable
{
    public const int W = 512, H = 276; readonly RenderTexture rt; readonly Material screen, ink; readonly Font big, small; readonly Texture2D[] icons; string shown = ""; double drawnAt = -1e9; public int Draws { get; private set; } public RenderTexture Picture => rt;
    readonly MeshRenderer lcd; readonly Material old;
    static readonly string[] IconNames = { "sun", "partly", "cloud", "fog", "rain", "snow", "thunder", "moon", "partly_night" };   // partly_night：云后面露半个月亮（12-25：夜里多云画太阳说不通）
    // 缓存上一次的取值：值没变就不拼字符串，不分配
    int kMode = -1, kA, kB, kTemp, kIcon, kOn, kMin;

    public FishLcd(Transform lcdNode)
    {
        rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "电饭煲液晶", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave }; rt.Create();
        big = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI Light", "Microsoft YaHei Light", "Microsoft YaHei UI", "DengXian" }, 150); small = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "DengXian" }, 50); big.hideFlags = small.hideFlags = HideFlags.DontSave;
        ink = new Material(Resources.Shader("DaFeiYu/LcdInk")) { hideFlags = HideFlags.DontSave }; screen = new Material(Resources.Shader("DaFeiYu/Lcd")) { hideFlags = HideFlags.DontSave, mainTexture = rt };
        icons = new Texture2D[IconNames.Length]; for (int i = 0; i < icons.Length; i++) icons[i] = Resources.Load<Texture2D>("FishBrain/weather_" + IconNames[i]);
        lcd = lcdNode ? lcdNode.GetComponent<MeshRenderer>() : null; if (lcd) { old = lcd.sharedMaterial; lcd.sharedMaterial = screen; }
    }
    public void Dispose() { if (lcd) lcd.sharedMaterial = old; rt.Release(); Kill(rt); Kill(screen); Kill(ink); Kill(big); Kill(small); }
    static void Kill(UnityEngine.Object o) { if (!o) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
    /// <summary>天气文字（WeatherReadings.Sky）→ 图标。晴、多云分昼夜（夜里换月亮），阴、雾、雨、雪、雷本来就没有太阳。</summary>
    static int Icon(string sky, bool night)
    {
        if (string.IsNullOrEmpty(sky)) return -1; if (sky.Contains("雷")) return 6; if (sky.Contains("雪")) return 5; if (sky.Contains("雨")) return 4; if (sky.Contains("雾")) return 3; if (sky.Contains("阴")) return 2; if (sky.Contains("多云")) return night ? 8 : 1; return night ? 7 : 0;
    }
    /// <summary>每帧调；真的要画才画。temp：NaN = 不知道。</summary>
    public void Tick(FishBrain brain, double t, float temp, string sky)
    {
        if (lcd && lcd.sharedMaterial != screen) lcd.sharedMaterial = screen;   // 别处换昼夜材质把它盖掉了：换回来。昼夜只走 FishLight 的液晶屏那一组亮度（_FishGlow[5]）
        var m = brain.Meal; int mode = 0, a, b, on = 1; double tod = t - Math.Floor(t / FishBrain.Day) * FishBrain.Day; int sec = (int)tod; a = sec / 3600; b = sec / 60 % 60;
        int min = a * 60 + b; if (m != null && t >= m.cookStart && t < m.cookEnd) { mode = 1; int left = (int)Math.Ceiling(m.cookEnd - t); a = left < 60 ? 0 : (left + 30) / 60; b = 0; }   // 剩几分，四舍五入；0 = 快好了
        else if (m != null && t >= m.cookEnd && t < Math.Max(m.serve + 2.27, m.cookEnd + 6)) { mode = 2; double f = t - m.cookEnd; on = f < 2.4 && (int)(f / .4) % 2 == 0 ? 0 : 1; a = b = 0; }   // 闪三下，停在「完成」，开盖以后回到时钟
        int tp = float.IsNaN(temp) ? -999 : Mathf.RoundToInt(temp), ic = mode == 1 ? -1 : Icon(sky, min < 360 || min >= 1140); if (mode != 1) min = 0;
        if (mode == kMode && a == kA && b == kB && tp == kTemp && ic == kIcon && on == kOn && min == kMin) return; if (t - drawnAt < (mode == 2 ? .35 : .95) && t >= drawnAt && mode == kMode) return;
        kMode = mode; kA = a; kB = b; kTemp = tp; kIcon = ic; kOn = on; kMin = min; drawnAt = t; Draws++;
        string text = mode == 2 ? "完成" : mode == 0 ? $"{a:00}:{b:00}" : a > 0 ? a.ToString() : "快好了", deg = tp == -999 ? "" : tp + "°"; Draw(text, mode == 1 ? $"{min / 60:00}:{min % 60:00}" : mode == 2 ? "开饭" : deg, mode == 1 ? deg : "", mode == 0 || mode == 1 && a > 0 ? 158 : 118, mode == 0 ? ic : -1, mode == 2 ? (on == 0 ? 0 : 1) : 1);
    }
    void Draw(string text, string line, string more, int size, int icon, float lit)
    {
        var back = RenderTexture.active; RenderTexture.active = rt; GL.Clear(false, true, Color.clear); GL.PushMatrix(); GL.LoadPixelMatrix(0, W, 0, H);
        // 一条左边线：大字占动作组量遮挡用的数字框（X ±39、Z 131–155 mm → 这张图的 y 95–209），她坐着打盹时最多挡 9%；小字在下面同一条线上，右边留白
        // 「完成」「快好了」的字身撑满格子，用小一号：笔画顶和数字一样高，底边同一条线，离下面那行一样远
        const float left = 66; if (size < 130) Text(big, text, size, left - 4, 107, lit); else if (text.Length < 3) Text(small, "分", 60, Text(big, text, size, Text(small, "剩", 60, left - 2, 100, lit) + 6, 95, lit) + 10, 100, lit); else Text(big, text, size, left - 10, 95, lit);
        float x = left; if (icon >= 0 && icons[icon]) { Pic(icons[icon], x - 4, 18, 56, lit); x += 64; } if (line != "") x = Text(small, line, 50, x - 2, 28, lit); if (more != "") Text(small, more, 50, x + 30, 28, lit);
        GL.PopMatrix(); RenderTexture.active = back; rt.GenerateMips();
    }
    float Text(Font f, string s, int px, float x, float y, float a)
    {
        f.RequestCharactersInTexture(s, px); ink.mainTexture = f.material.mainTexture; ink.SetPass(0); GL.Begin(GL.QUADS); GL.Color(new Color(1, 1, 1, a));
        foreach (char c in s) { if (!f.GetCharacterInfo(c, out var g, px)) continue; V(g.uvBottomLeft, x + g.minX, y + g.minY); V(g.uvTopLeft, x + g.minX, y + g.maxY); V(g.uvTopRight, x + g.maxX, y + g.maxY); V(g.uvBottomRight, x + g.maxX, y + g.minY); x += g.advance; } GL.End(); return x;
    }
    static void V(Vector2 uv, float x, float y) { GL.TexCoord2(uv.x, uv.y); GL.Vertex3(x, y, 0); }
    void Pic(Texture2D t, float x, float y, float s, float a) { ink.mainTexture = t; ink.SetPass(0); GL.Begin(GL.QUADS); GL.Color(new Color(1, 1, 1, a)); V(new(0, 0), x, y); V(new(0, 1), x, y + s); V(new(1, 1), x + s, y + s); V(new(1, 0), x + s, y); GL.End(); }
}
