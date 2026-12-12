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
    public const int Format = 1;
    public int format = Format; public string name = "", author = "";
    public Look[] looks = { new() };       // the same pictures in several styles; each is a background of its own in the list
    public string[] parts = { };           // which of the three are in the pack: cooler, side, sideWide. Filled in when the pack is made
    public Part cooler = new(), side = new(), sideWide = new();

    [Serializable] public class Look
    {
        public string name = ""; public int coolerCell = 1, sideCell = 1; public float palette;   // cell: size of a pixel block (1 = none); palette: 0 to 1, share of the limited palette
        public string font = "Montserrat SemiBold", colour = "#ffffff"; public float glow, shade = .45f;   // of the writing over it
    }
    [Serializable] public class Part
    {
        public int pass; public float exposure = .55f;                              // pass: which pass of the shader draws it (of Layers.shader: 0 = room, 1 = frosted glass)
        public float[] top = { 8, 4, 8, 4, 4 };                                     // what white means in the pictures ..S ..D ..P ..N ..W; a single number: all pictures are light of that range
        public float glass;                                                         // above 0: the light behind the glass is kept below this, so that the writing on it glows
        public bool wallLamp;                                                       // the plant wall with its lamp is in the picture: the window shows its colours
        public float[] digits = { }, tubes = { };                                   // a clock in the picture: x, y, width, height; the three borders between its digits
        public Value[] values = { };                                                // anything else the shader wants
    }
    [Serializable] public class Value { public string name = ""; public float value; public float[] vector = { }; }
}

/// <summary>
/// A picture made of flat layers (see Layers.hlsl), out of a scene pack: a folder in Content/场景 with scene.json, layers.pack (pictures, perhaps a shader), 预览, HUD and 字体.
/// Nothing is drawn for models, lights or cameras. A new scene needs no change of the program.
/// </summary>
public class ScenePage : Page
{
    public static float Hour = -1, Seconds = -1, Wind = 1; public static string Clock = "";   // -1 and "": the real time (the others are for checks)
    readonly string dir; readonly SceneInfo info; readonly int look; readonly Panel panel; Material mat; readonly List<Texture> own = new(); Monitors monitors; float bright; string open = "";

    public override DateTime Made { get; }
    public ScenePage(string folder, SceneInfo scene, int which, Panel p) { Made = File.GetLastWriteTimeUtc(Path.Combine(folder, "scene.json")); dir = folder; info = scene; look = which; panel = p; }
    string Key => panel == Panel.Cooler ? "cooler" : PageList.SideWide ? "sideWide" : "side"; SceneInfo.Look Style => info.looks[look];
    SceneInfo.Part Part => panel == Panel.Cooler ? info.cooler : PageList.SideWide ? info.sideWide : info.side;
    public override string Name => Style.name == "" ? info.name : info.name + " · " + Style.name; public override string Thumb => ThumbOf(dir, Key, look);
    public static string ThumbOf(string dir, string key, int look) => Path.Combine(dir, "预览", key + "_" + look + ".jpg");
    public override bool Fits(Panel p) => p == panel && info.parts.Contains(Key);
    public override int Cell => Mathf.Max(1, panel == Panel.Cooler ? Style.coolerCell : Style.sideCell); public override bool Bright => bright > .3f;   // then writing set to "auto" is dark
    public bool WallLamp => Part.wallLamp;
    public static float Now => Seconds >= 0 ? Seconds : (float)(Time.timeAsDouble % (1000 * Math.PI));   // a float loses its fine steps after some days; all leaves are back at their start after this time

    static readonly string[] Optional = "RoomS RoomD RoomP RoomN RoomW PlantsS PlantsD PlantsP PlantsN PlantsW PlantsMask FrontS FrontD FrontP FrontN FrontW FrontMask Pane Frost Screens Digits Back Front".Split(' ');
    public override void Open(Panel p)
    {
        Close(); var b = Take(dir); open = dir; var part = Part;
        mat = new Material(b.LoadAllAssets<Shader>().FirstOrDefault() ?? Shader.Find("Library3D/Layers")) { hideFlags = HideFlags.DontSave };
        foreach (var n in Optional) mat.SetTexture("_" + n, Texture2D.blackTexture);   // a scene does not need all of them
        foreach (var t in Resources.LoadAll<Texture>("Common")) mat.SetTexture("_" + t.name, t);   // the film look and the palette; used by all scenes, they stay in memory
        foreach (var n in b.GetAllAssetNames().Where(n => n.Contains("/" + Key.ToLowerInvariant() + "/"))) if (b.LoadAsset<Texture>(n) is { } t) { own.Add(t); mat.SetTexture("_" + t.name, t); }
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
        if (!mat) return; var part = Part; var l = Hours.At(Hour >= 0 ? Hour : Hours.Now); mat.SetVector("_Out", new Vector4(screen.width, screen.height, Cell > 1 ? Cell : 0, Style.palette)); mat.SetFloat("_Secs", Now); mat.SetFloat("_Wind", Wind); mat.SetFloat("_Exposure", part.exposure);
        mat.SetVector("_Sun", l.sun); mat.SetVector("_Day", l.day); mat.SetVector("_Lamp", Vector3.one * l.lamp); mat.SetVector("_Nixie", Vector3.one * l.nixie); Wall.Set(mat, l);
        var c = Clock.Length == 4 ? Clock : DateTime.Now.ToString("HHmm"); mat.SetVector("_Show", new Vector4(c[0] - '0', c[1] - '0', c[2] - '0', c[3] - '0'));
        static float R(string n) { var v = Readings.Get(n); return float.IsNaN(v) ? 0 : v; }
        mat.SetVector("_Readings", new Vector4(R("CPUTEMP"), R("CPULOAD"), R("GPUTEMP"), R("GPULOAD"))); monitors?.Update(Now);
        if (part.glass > 0)
        {
            float w = Wall.Brightness(l), dim = Mathf.Min(1.2f, part.glass / Mathf.Max(w, .01f)); bright = w * dim; mat.SetFloat("_Dim", dim); mat.SetVector("_Room", Vector3.Scale(new Vector3(1, .74f, .45f), Vector3.one * l.lamp * .30f) + l.day * .10f);
        }
        Graphics.Blit(null, screen, mat, Mathf.Min(part.pass, mat.passCount - 1));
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
        var f = Path.Combine(dir, "layers.pack"); var b = File.Exists(f) ? AssetBundle.LoadFromFile(f) : null; if (!b) throw new Exception("场景包打不开：" + Path.GetFileName(dir) + "（文件不完整，或者是用别的版本的 Unity 做的）"); packs[dir] = (b, 1); return b;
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
                var i = JsonUtility.FromJson<SceneInfo>(File.ReadAllText(Path.Combine(d, "scene.json"))); if (i.format > SceneInfo.Format) throw new Exception("这个场景包需要更新版本的程序"); if (i.name == "") i.name = Path.GetFileName(d);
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
            if (z.GetEntry("scene.json") is not { } j || z.GetEntry("layers.pack") == null) throw new Exception("这不是场景包"); SceneInfo i; using (var r = new StreamReader(j.Open())) i = JsonUtility.FromJson<SceneInfo>(r.ReadToEnd()); if (i == null) throw new Exception("这不是场景包"); if (i.format > SceneInfo.Format) throw new Exception("这个场景包需要更新版本的程序");
            var name = i.name == "" ? Path.GetFileNameWithoutExtension(file) : i.name; if (name == "" || name.Trim('.', ' ') != name || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Exception("场景的名字不能用作文件夹名");   // the folder is named after the scene: a browser renames files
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
