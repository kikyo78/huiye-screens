using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;

/// <summary>scene.json of a scene pack. How to make one: 做场景包.md</summary>
[Serializable]
public class SceneInfo
{
    public const int Format = 2;   // 2 (since 0.2.0): several sun sets, cells such as 1.5, or desk lamp layers K; packs without them are still written as 1
    public int format = Format; public string name = "", author = "";
    public Look[] looks = { new() };       // the same pictures in several styles; each is a background of its own in the list
    public string[] parts = { };           // which of the three are in the pack: cooler, side, sideWide. Filled in when the pack is made
    public Part cooler = new(), side = new(), sideWide = new();

    [Serializable] public class Look
    {
        public string name = ""; public float coolerCell = 1, sideCell = 1, palette, dither = -1;   // cell: size of a pixel block in screen pixels (1 = none; 1.5 allowed); palette: 0 to 1, share of the limited palette; dither: grain before the palette (-1: .05)
        public string font = "Montserrat SemiBold", colour = "#ffffff"; public float glow, shade = .45f;   // of the writing over it
    }
    [Serializable] public class Part
    {
        public int pass; public float exposure = .55f;                              // pass: which pass of the shader draws it (of Layers.shader: 0 = room, 1 = frosted glass)
        public float[] top = { 8, 4, 8, 4, 4, 8 };                                  // what white means in the pictures ..S ..D ..P ..N ..W ..K; a single number: all pictures are light of that range
        public float glass;                                                         // above 0: the light behind the glass is kept below this, so that the writing on it glows
        public bool wallLamp;                                                       // the plant wall with its lamp is in the picture: the window shows its colours
        public float[] digits = { }, tubes = { };                                   // a clock in the picture: x, y, width, height; the three borders between its digits
        public Value[] values = { };                                                // anything else the shader wants
        public float nightSun = 1, nightDay = 1;                                    // at night the moonlight (S) and the window light (D) are this many times as strong; it eases in with the night of the hour table, so a dark scene can still be seen at night
        public Sun[] suns = { }; public int moon = -1;                              // several sun sets (room_S0..S3 ...): the hour each was rendered at, in any order, up to 4; moon: the set for the night (-1: the last day set)
    }
    [Serializable] public class Value { public string name = ""; public float value; public float[] vector = { }; }
    [Serializable] public class Sun { public float hour; }
}

/// <summary>
/// A picture made of flat layers (see Layers.hlsl), out of a scene pack: a folder in Content/场景 with scene.json, layers.pack (pictures, perhaps a shader), 预览, HUD and 字体.
/// Nothing is drawn for models, lights or cameras. A new scene needs no change of the program.
/// </summary>
public class ScenePage : Page
{
    public static float Hour = -1, Seconds = -1, Wind = 1, Breeze = -2, WallSway = 1, FixedRain; public static bool SwayWeather = true; public static string Clock = "";   // WallSway: the plants of both walls (the plant wall and the forest outside the window) and of the side screen, a slider in the scene options; SwayWeather: they follow the wind of the weather.   // -1 and "": the real time (the others are for checks); Breeze -2: the wind of the weather
    readonly string dir; readonly SceneInfo info; readonly int look; readonly Panel panel; Material mat; readonly List<Texture> own = new(); Monitors monitors; float bright; string open = "";

    public override DateTime Made { get; }
    public ScenePage(string folder, SceneInfo scene, int which, Panel p) { Made = File.GetLastWriteTimeUtc(Path.Combine(folder, "scene.json")); dir = folder; info = scene; look = which; panel = p; }
    string Key => panel == Panel.Cooler ? "cooler" : PageList.SideWide ? "sideWide" : "side"; SceneInfo.Look Style => info.looks[look];
    SceneInfo.Part Part => panel == Panel.Cooler ? info.cooler : PageList.SideWide ? info.sideWide : info.side;
    public override string Name => Style.name == "" ? info.name : info.name + " · " + Style.name; public override string Thumb => ThumbOf(dir, Key, look); public override string Home => dir;
    public static string ThumbOf(string dir, string key, int look) => Path.Combine(dir, "预览", key + "_" + look + ".jpg");
    public override bool Fits(Panel p) => p == panel && info.parts.Contains(Key);
    float CellF { get { float c = Mathf.Max(1, panel == Panel.Cooler ? Style.coolerCell : Style.sideCell); return Mathf.Abs(c - Mathf.Round(c)) < .01f ? Mathf.Round(c) : c; } } public override int Cell => (int)CellF;   // Cell: for the writing over it, whole pixels
    public bool SideRain => Part.values.Any(v => v.name == "_SideRain" && v.value > 0);   // the frosted glass of the side screen gets wet when it rains (App.Draw)
    public bool ShowsHaze => Part.values.Any(v => v.name == "_Haze" && v.vector.Length == 4 && v.vector[0] > 0);   // the scene has haze: then its thickness can be set in the scene options
    public override bool ShowsHour => true;
    public override bool ShowsRain => SideRain || Part.values.Any(v => v.name == "_Air" && v.vector.Length == 4 && v.vector[3] > 0);   // rain on the window or on the side screen: then the rain can be set in the scene options
    public override bool Bright => bright > .3f;   // then writing set to "auto" is dark
    public bool WallLamp => Part.wallLamp;
    public static float Now => Seconds >= 0 ? Seconds : (float)(Time.timeAsDouble % (1000 * Math.PI));   // a float loses its fine steps after some days; all leaves are back at their start after this time

    public static float Haze = 1;   // the 尘埃雾气 slider: times the scene's own _Haze.x
    Vector4 haze;   // the scene's _Haze
    bool desk;   // the pack has K layers (lamps on the desks); then P is only the hanging lamps
    static readonly string[] Optional = "RoomS RoomD RoomP RoomN RoomW PlantsS PlantsD PlantsP PlantsN PlantsW PlantsMask FrontS FrontD FrontP FrontN FrontW FrontMask Pane Frost Screens Digits Back Front Depth Sunmap RoomS0 RoomS1 RoomS2 RoomS3 PlantsS0 PlantsS1 PlantsS2 PlantsS3 FrontS0 FrontS1 FrontS2 FrontS3 Sunmap0 Sunmap1 Sunmap2 Sunmap3 RoomK PlantsK FrontK".Split(' ');
    public override void Open(Panel p)
    {
        Close(); var b = Take(dir); open = dir; var part = Part;
        mat = new Material(b.LoadAllAssets<Shader>().FirstOrDefault() ?? Shader.Find("Library3D/Layers")) { hideFlags = HideFlags.DontSave };
        foreach (var n in Optional) mat.SetTexture("_" + n, Texture2D.blackTexture);   // a scene does not need all of them
        foreach (var t in Resources.LoadAll<Texture>("Common")) mat.SetTexture("_" + t.name, t);   // the film look and the palette; used by all scenes, they stay in memory
        foreach (var n in b.GetAllAssetNames().Where(n => n.Contains("/" + Key.ToLowerInvariant() + "/"))) if (b.LoadAsset<Texture>(n) is { } t) { own.Add(t); mat.SetTexture("_" + t.name, t); }
        foreach (var n in new[] { "Room", "Plants", "Front" }) if (own.FirstOrDefault(t => t.name == n + "S") is { } one && own.All(t => t.name != n + "S0")) mat.SetTexture("_" + n + "S0", one);   // one sun set: it is set 0
        desk = own.Any(t => t.name is "RoomK" or "PlantsK" or "FrontK"); haze = part.values.FirstOrDefault(v => v.name == "_Haze") is { vector: { Length: 4 } } hz ? new Vector4(hz.vector[0], hz.vector[1], hz.vector[2], hz.vector[3]) : Vector4.zero;   // K: the lamps on the desks, apart from the hanging lamps in P
        if (own.FirstOrDefault(t => t.name == "Sunmap") is { } map && own.All(t => t.name != "Sunmap0")) mat.SetTexture("_Sunmap0", map);
        foreach (var q in new[] { "_SunAt", "_SunRight", "_SunUp", "_SunAlong", "_SunRange" }) if (part.values.All(v => v.name != q + "0") && part.values.FirstOrDefault(v => v.name == q) is { vector: { Length: 4 } } old) mat.SetVector(q + "0", new Vector4(old.vector[0], old.vector[1], old.vector[2], old.vector[3]));
        mat.SetFloat("_WallFall", 1.5f); foreach (var v in part.values) if (v.vector.Length == 4) mat.SetVector(v.name, new Vector4(v.vector[0], v.vector[1], v.vector[2], v.vector[3])); else mat.SetFloat(v.name, v.value);
        if (part.digits.Length == 4 && part.tubes.Length == 3)
        {
            var d = part.digits; float w = panel == Panel.Cooler ? 2240 : PageList.SideWide ? 1920 : 480, h = panel == Panel.Cooler ? 1080 : PageList.SideWide ? 480 : 1920;
            mat.SetVector("_DigitBox", new Vector4(d[0] / w, d[1] / h, d[2] / w, d[3] / h)); mat.SetVector("_Tubes", new Vector4(part.tubes[0], part.tubes[1], part.tubes[2], 0) / d[2]);
        }
        if (own.Any(t => t.name == "Screens")) { monitors = new Monitors(); mat.SetTexture("_Content", monitors.Picture); }
    }
    public override void Draw(RenderTexture screen)
    {
        if (!mat) return; var part = Part; var l = Hours.At(Hour >= 0 ? Hour : Hours.Now); float cf = CellF; mat.SetVector("_Out", new Vector4(screen.width, screen.height, cf > 1 ? cf : 0, Style.palette)); mat.SetFloat("_Dither", Style.dither >= 0 ? Style.dither : .05f); mat.SetVector("_SunW", SunWeights(part, Hour >= 0 ? Hour : Hours.Now)); mat.SetFloat("_Secs", Now); mat.SetFloat("_Wind", Wind); float br = Breeze > -2 ? Breeze : Seconds < 0 ? WeatherReadings.Breeze : -1, wr = Seconds < 0 ? WeatherReadings.Rain : 0; mat.SetFloat("_Breeze", WallSway * (br < 0 || !SwayWeather ? .55f : .15f + 1.35f * br)); mat.SetFloat("_Gust", SwayWeather ? Mathf.Clamp01((br < 0 ? .5f : WeatherReadings.Gusty) + .3f * wr) : .5f); mat.SetFloat("_Exposure", part.exposure);   // _Breeze, _Gust: leaves behind glass, the wind outside when the weather is on
        float rain = !ShowsRain ? 0 : Seconds < 0 ? WeatherReadings.Rain : Mathf.Clamp01(FixedRain);   // only scenes that show rain; at a fixed time (checks, films) FixedRain, 0 unless set
        l.sun *= Mathf.Lerp(1, part.nightSun, l.night); l.day *= Mathf.Lerp(1, part.nightDay, l.night); mat.SetVector("_Haze", new Vector4(haze.x * Haze, haze.y, haze.z, haze.w));
        if (rain > 0) { l.sun *= 1 - .85f * rain; l.day *= 1 - .3f * rain; l.skyHigh *= 1 - .25f * rain; l.skyLow *= 1 - .25f * rain; l.glow *= 1 - .5f * rain; } mat.SetFloat("_Rain", rain);   // rain outside: no sun, a duller sky
        mat.SetVector("_Sun", l.sun); mat.SetVector("_Day", l.day); mat.SetVector("_Lamp", Vector3.one * (desk ? l.hang : l.lamp)); mat.SetVector("_Desk", Vector3.one * (desk ? l.table : 0)); mat.SetVector("_Nixie", Vector3.one * l.nixie); mat.SetFloat("_Night", l.night); Wall.Set(mat, l);
        var c = Clock.Length == 4 ? Clock : DateTime.Now.ToString("HHmm"); mat.SetVector("_Show", new Vector4(c[0] - '0', c[1] - '0', c[2] - '0', c[3] - '0'));
        static float R(string n) { var v = Readings.Get(n); return float.IsNaN(v) ? 0 : v; }
        mat.SetVector("_Readings", new Vector4(R("CPUTEMP"), R("CPULOAD"), R("GPUTEMP"), R("GPULOAD"))); monitors?.Update(Now);
        if (part.glass > 0)
        {
            float w = Wall.Brightness(l), dim = Mathf.Min(1.2f, part.glass / Mathf.Max(w, .01f)) * (1 - .25f * rain); bright = w * dim; mat.SetFloat("_Dim", dim); mat.SetVector("_Room", Vector3.Scale(new Vector3(1, .74f, .45f), Vector3.one * l.lamp * .30f) + l.day * .10f);
        }
        int pass = Mathf.Min(part.pass, mat.passCount - 1); float W = screen.width, H = screen.height;
        if (cf == Mathf.Round(cf)) { mat.SetVector("_Grid", new Vector4(W / cf, H / cf, 1, 1)); Graphics.Blit(null, screen, mat, pass); return; }
        int lw = Mathf.CeilToInt(W / cf), lh = Mathf.CeilToInt(H / cf); var low = RenderTexture.GetTemporary(new RenderTextureDescriptor(lw, lh, screen.graphicsFormat, 0)); low.filterMode = FilterMode.Point;   // 1.5 pixels to a cell: a cell to a pixel, then spread out
        mat.SetVector("_Grid", new Vector4(lw, lh, lw * cf / W, lh * cf / H)); Graphics.Blit(null, low, mat, pass);
        if (!up) up = new Material(Resources.Load<Shader>("CellUp")) { hideFlags = HideFlags.DontSave }; up.SetTexture("_Low", low); up.SetVector("_Up", new Vector4(W, H, cf, 0)); up.SetVector("_LowSize", new Vector4(lw, lh, 0, 0)); Graphics.Blit(null, screen, up); RenderTexture.ReleaseTemporary(low);
    }
    static Material up;
    /// <summary>How much of each sun set at this hour, together 1: between the two nearest, smoothly; at night the moon set, changed while there is no sun (Hours: none at 5:30 and 19:30).</summary>
    static Vector4 SunWeights(SceneInfo.Part p, float h)
    {
        var s = p.suns; int n = Mathf.Min(s.Length, 4); if (n <= 1) return new Vector4(1, 0, 0, 0);
        int moon = p.moon >= 0 && p.moon < n ? p.moon : -1; static bool Night(float x) => x < 5.5f || x >= 19.5f;
        var d = Enumerable.Range(0, n).Where(i => i != moon || !Night(s[i].hour)).OrderBy(i => s[i].hour).ToArray(); if (d.Length == 0) d = new[] { moon };   // the day sets by hour; a moon set rendered at night never mixes into the day
        var w = Vector4.zero;
        if (Night(h)) w[moon >= 0 ? moon : d[^1]] = 1;   // one set all night: it changes only at 5:30 and 19:30, when Hours gives no sun light
        else if (h <= s[d[0]].hour) w[d[0]] = 1; else if (h >= s[d[^1]].hour) w[d[^1]] = 1;
        else for (int k = 0; k + 1 < d.Length; k++) if (h < s[d[k + 1]].hour) { float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(s[d[k]].hour, s[d[k + 1]].hour, h)); w[d[k]] = 1 - t; w[d[k + 1]] = t; break; }
        return w;
    }
    public override void Close()
    {
        if (mat) UnityEngine.Object.DestroyImmediate(mat); monitors?.Close(); monitors = null; foreach (var t in own) if (t) Resources.UnloadAsset(t); own.Clear(); if (open != "") Give(open); open = "";   // gives the memory back
    }

    // ---------- a pack may be open on both screens ----------
    static readonly Dictionary<string, (AssetBundle b, int n)> packs = new();
    static AssetBundle Take(string dir)
    {
        if (packs.TryGetValue(dir, out var p) && p.b) { packs[dir] = (p.b, p.n + 1); return p.b; }
        var f = Path.Combine(dir, "layers.pack"); var b = File.Exists(f) ? AssetBundle.LoadFromFile(f) : null; if (!b) throw new Exception("场景包打不开：" + Path.GetFileName(dir) + "（文件不全，或 Unity 版本不对）"); packs[dir] = (b, 1); return b;
    }
    static void Give(string dir) { if (!packs.TryGetValue(dir, out var p)) return; if (p.n > 1) { packs[dir] = (p.b, p.n - 1); return; } packs.Remove(dir); if (p.b) p.b.Unload(true); }
}

/// <summary>Finds the scene packs. A pack travels as one file, (name).huiye, which is a zip of its folder.</summary>
public class ScenePacks : PageSource
{
    public static string Root => Path.Combine(PageList.Content, "场景");
    /// <summary>Folders of all packs: their HUD layouts and fonts are used like the program's own.</summary>
    public static IEnumerable<string> Folders => Directory.Exists(Root) ? Directory.EnumerateDirectories(Root).Where(d => !d.EndsWith(".tmp") && File.Exists(Path.Combine(d, "scene.json"))).OrderBy(d => d) : Enumerable.Empty<string>();
    static readonly Dictionary<string, PageStyle> styles = new(); public static PageStyle Style(string page) => styles.GetValueOrDefault(page);

    public override IEnumerable<Page> Pages()
    {
        if (Directory.Exists(Root)) foreach (var f in Directory.GetFiles(Root, "*.huiye")) try { Unpack(f); File.Delete(f + ".done"); File.Move(f, f + ".done"); } catch (Exception e) { Debug.LogError(f + ": " + e.Message); Window.Tell(Path.GetFileName(f) + "：" + e.Message); }
        var l = new List<Page>(); foreach (var d in Folders) try
            {
                var i = JsonUtility.FromJson<SceneInfo>(File.ReadAllText(Path.Combine(d, "scene.json"))); if (i.format > SceneInfo.Format) throw new Exception("需要新版辉叶"); if (i.name == "") i.name = Path.GetFileName(d);
                for (int k = 0; k < i.looks.Length; k++)
                {
                    foreach (var p in new[] { Panel.Cooler, Panel.Side }) if (i.parts.Any(x => x.StartsWith("side") == (p == Panel.Side))) l.Add(new ScenePage(d, i, k, p));
                    var s = i.looks[k]; var n = s.name == "" ? i.name : i.name + " · " + s.name; styles[n] = new PageStyle { page = n, font = s.font, colour = s.colour, glow = s.glow, shade = s.shade };
                }
            } catch (Exception e) { Debug.LogError(d + ": " + e.Message); Window.Tell(Path.GetFileName(d) + "：" + e.Message); }   // a broken pack does not take the others away
        return l;
    }

    static readonly string[] Allowed = { ".json", ".pack", ".jpg", ".jpeg", ".png", ".ttf", ".otf", ".mp4", ".webm", ".txt", ".md" };
    /// <summary>Puts a pack into the list. Only data is taken out of it, never a program, and nothing outside its own folder is written.</summary>
    public static void Unpack(string file)
    {
        ZipArchive Zip() { try { return ZipFile.OpenRead(file); } catch (InvalidDataException) { throw new Exception("这不是场景包"); } }
        string to, part; using (var z = Zip())
        {
            if (z.GetEntry("scene.json") is not { } j || z.GetEntry("layers.pack") == null) throw new Exception("这不是场景包"); SceneInfo i; using (var r = new StreamReader(j.Open())) i = JsonUtility.FromJson<SceneInfo>(r.ReadToEnd()); if (i == null) throw new Exception("这不是场景包"); if (i.format > SceneInfo.Format) throw new Exception("需要新版辉叶");
            var name = i.name == "" ? Path.GetFileNameWithoutExtension(file) : i.name; if (name == "" || name.Trim('.', ' ') != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Exception("场景名不能当文件夹名");   // the folder is named after the scene: a browser renames files
            to = Path.GetFullPath(Path.Combine(Root, name)); part = to + ".tmp"; if (Directory.Exists(part)) Directory.Delete(part, true);
            foreach (var e in z.Entries)
            {
                if (e.Name == "" || !Allowed.Contains(Path.GetExtension(e.Name).ToLowerInvariant())) continue; var f = Path.GetFullPath(Path.Combine(part, e.FullName)); if (!f.StartsWith(part + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(f)); e.ExtractToFile(f, true);
            }
        }
        if (Directory.Exists(to)) Directory.Delete(to, true); Directory.Move(part, to); File.SetLastWriteTimeUtc(Path.Combine(to, "scene.json"), DateTime.UtcNow);
    }
}
