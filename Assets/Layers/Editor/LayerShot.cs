using System.Diagnostics;
using System.IO;
using UnityEngine;

/// <summary>For checks: draws a page once and saves it, or measures what a frame costs.</summary>
public static class LayerShot
{
    static RenderTexture Screen(Panel p) => p == Panel.Cooler ? new RenderTexture(2240, 1080, 0) : PageList.SideWide ? new RenderTexture(1920, 480, 0) : new RenderTexture(480, 1920, 0);
    static void Read(RenderTexture s, Texture2D t) { RenderTexture.active = s; t.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); RenderTexture.active = null; }
    /// <summary>A background with a HUD over it. style: the background whose font and colour are used.</summary>
    public static string SaveHud(Page page, Hud hud, Panel p, string file, float hour = 17.5f, string clock = "1730", bool sample = true)
    {
        if (sample) Sample(); ScenePage.Hour = hour; ScenePage.Seconds = 1; ScenePage.Clock = clock; Readings.Fixed = new System.DateTime(2026, 12, 11, int.Parse(clock[..2]), int.Parse(clock[2..]), 0); var s = Screen(p); page?.Open(p); page?.Draw(s); hud.Open(page == null); for (int i = 0; i < 12; i++) hud.Draw(s, Look(page, p)); page?.Draw(s); hud.Draw(s, Look(page, p)); var t = new Texture2D(s.width, s.height, TextureFormat.RGB24, false); Read(s, t); File.WriteAllBytes(file, t.EncodeToPNG()); page?.Close(); hud.Close(); Object.DestroyImmediate(t); Object.DestroyImmediate(s); ScenePage.Hour = ScenePage.Seconds = -1; ScenePage.Clock = ""; Readings.Fixed = null; return file;
    }
    public static Hud.Look Look(Page page, Panel p) { var s = PageStyle.For(page?.Name); ColorUtility.TryParseHtmlString(s.colour, out var c); bool d = page?.Bright ?? false; Color a = new(.09f, .08f, .06f), b = new(.96f, .90f, .80f); return new Hud.Look { ink = d ? a : b, paper = d ? b : a, accent = new Color(1, .64f, .30f), theme = c, font = s.font, glow = s.glow, shade = s.shade, cell = p == Panel.Cooler ? page?.Cell ?? 1 : 1 }; }
    public static string Save(Page page, Panel p, string file, float hour = 17.5f, float second = 0, string clock = "1730")
    {
        Sample(); ScenePage.Hour = hour; ScenePage.Seconds = second; ScenePage.Clock = clock; ScenePage.Wind = second > 0 ? 1 : 0; var s = Screen(p); page.Open(p); page.Draw(s); var t = new Texture2D(s.width, s.height, TextureFormat.RGB24, false); Read(s, t); File.WriteAllBytes(file, t.EncodeToPNG()); page.Close(); Object.DestroyImmediate(t); Object.DestroyImmediate(s); ScenePage.Hour = ScenePage.Seconds = -1; ScenePage.Clock = ""; ScenePage.Wind = 1; return file;
    }
    public static void Sample() { foreach (var (n, v) in new[] { ("CPUTEMP", 62f), ("GPUTEMP", 41), ("CPULOAD", 28), ("GPULOAD", 64), ("RAMLOAD", 51), ("CPUCLOCK", 4310), ("GPUCLOCK", 2887), ("RAM", 32590), ("UPSPEED", 12), ("DOWNDSPEED", 2150), ("CPUPWR", 71), ("GPUPWR", 183) }) Readings.Set(n, v); }
    public static string Cost(Page page, Panel p)
    {
        var s = Screen(p); var t = new Texture2D(1, 1, TextureFormat.RGB24, false); page.Open(p); for (int i = 0; i < 20; i++) page.Draw(s); Read(s, t); var w = Stopwatch.StartNew(); for (int i = 0; i < 300; i++) page.Draw(s); Read(s, t); var ms = w.Elapsed.TotalMilliseconds / 300; page.Close(); Object.DestroyImmediate(s); return page.Name + ": " + ms.ToString("F3") + " ms per frame";
    }
}
