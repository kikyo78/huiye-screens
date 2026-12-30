using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>The music box seen from the viewer's eye and written out in letters for the cooler, look R4 ("荧光雾夜 + 暖窗 + 草莓红").
/// Draw() makes Screen, the finished 2240 x 1080 picture. check: Blender's own pictures and passes from the eye go in instead of the camera's;
/// the result must then equal the reference picture.</summary>
[ExecuteAlways]
public class XmasView : MonoBehaviour
{
    public Camera eye; public Transform world; public Shader ascii, normals; [Tooltip("Xmas3D/GlyphAdd (referenced here so a player build has it): the side screen's snow letters")] public Shader glyphAdd; [Tooltip("The Blender world's colour as a cubemap: the box's reflections (XmasPage sets it while the page is shown)")] public Cubemap sky;
    [Tooltip("Renders the box mirrored in the ice (half size), for the ice's shader")] public Camera mirror; public float iceY = float.NaN;
    [Tooltip("Folder under the project: uv.bytes, look.bytes, glyphs.png, glyphs_blur.bytes, grain256.bytes, mist_noise.bytes, classes.json, check/")] public string data = "Assets/Xmas3D/Data~";
    [Tooltip("The eye's picture is 1416 x 1114 times this")] [Range(1, 2)] public float sharpness = 1f;
    [Tooltip("Blender's pictures and passes from the eye instead of the camera: the result must equal look_u.png")] public bool check;
    [Tooltip("0 letters, 1 the 3D picture, 2 normals, 3 distance, 4 look ids, 5 fog (r mist, g fog, b haze), 6 height (r 0..6 m, b 0..0.5 m) and distance (g 60..80 m), 7 the glow before the shoulder")] [Range(0, 7)] public int show;
    [Tooltip("+1 or -1: which side of a face SV_IsFrontFace means here")] public float face = 1;
    [Tooltip("Unity's world directions -> Blender's (z up), for the normals")] public Matrix4x4 toBlender = Matrix4x4.identity;
    [Tooltip("Unity y of Blender's z = 0 (the floor); the lake must read 0.14 m in show 6")] public float floorY;
    [Tooltip("Read the ids straight from the 4x MSAA target (Texture2DMS). Off: a second geometry pass draws them without MSAA")] public bool msIds = true;
    [Tooltip("Materials whose name contains one of these (snow falling in the box) give ids, distance and height but no outlines. Move the flakes by their transforms or a particle system, " +
             "not in their own vertex shader: the id pass draws every renderer under world with XmasNormals' vertex shader")] public string[] flakes = { "雪花", "落雪", "Flake" };
    [Header("Material -> look id (XmasSetup.Build fills these from 材质分类.json and classes.json)")] public string[] idNames = new string[0]; public int[] idValues = new int[0];
    [Header("Animation (live only; check uses the identity)")] public bool animate = true;
    [Tooltip("Mist noise offset in texels; animate adds mistDrift per second")] public Vector2 mistOffset, mistDrift = new(16, 5);
    [Tooltip("Gains: lights' glow, the star's glow, the red halo")] public float glowBreath = 1, starBreath = 1.3f, redBreath = 1;
    [Tooltip("Breathing on top of the gains: (amplitude, period s)")] public Vector2 glowWave = new(.07f, 7), starWave = new(.35f, 6), redWave = new(.12f, 3);
    [Tooltip("The fir bulbs (*彩灯) and the tower's garland (chase): (dim, period s). A bulb rests at 'dim' and lights up as o (at its peak @) in a short packet once per period, each fir bulb by its own phase, the garland's packets climbing")]
    public Vector2 firTwinkle = new(.35f, 2.5f), garlandChase = new(.4f, 2.5f);
    [Tooltip("Run-time look ids by material or object: the reindeer's nose (19: strawberry red at full, o/@, a red glow) and the skaters (20: bold mint-white figures)")] public string nose = "鹿鼻红光"; public string[] skaters = { "溜冰的人1", "溜冰的人2" };
    public static readonly string[] SkatersOnly = { "溜冰的人1", "溜冰的人2" }, SkatersAndCook = { "溜冰的人1", "溜冰的人2", "厨师" };   // XmasTune: the cook drawn bold (id 20) while he walks
    [Tooltip("The fires' flicker for the warm glow (XmasMotion sets it every frame; 1 = steady)")] public float flame = 1;
    [Tooltip("Live only: less mist in front of the tower's foot, as Blender's ice showed a darker band there: (strength at the foot, r0, r1 m round the tower's axis); angles (from, to deg from the view, fade deg, how much the highlight's arc keeps)")]
    public Vector4 mistDip = new(.6f, 2.15f, 3.1f, 0), mistDipAngles = new(-48, 50, 8, .7f);   // angles measured as the skating path does (from the view): the band mesh spans -48..50 there, its highlight 15..30
    [Tooltip("Live only: the ice's mirror image darker in the same ring (strength at the foot, r0, r1); Blender's screen-space reflection showed nothing of the lit rooms there")] public Vector4 iceDip = new(.75f, 2.15f, 3.1f, 0);   // tuned on the cooler's frame: band 49 (Blender 47), highlight 84 kept
    [Tooltip("The glass box's inside in Blender's coordinates (floor at the base's top): falling flakes outside it are not drawn")] public Vector3 snowMin = new(-6.30f, 6.03f, .028f), snowMax = new(2.87f, 15.20f, 7.14f);
    [Tooltip("Renderers whose name contains this run a chase instead: their first UV's x is the bulb's place along the garland (0 bottom .. 1 top, written in the model), phase = -x * chaseWaves, so chaseWaves bright waves climb the garland once per twinkle period. Renderers named *彩灯 take their first UV's x as the bulb's phase as it is")] public string chase = "灯带灯泡"; public float chaseWaves = 3;
    [Tooltip("The tower's star (node 星, XmasSetup.Build) and its sway: (degrees, period s); 0 degrees: the star stands still (its glow still breathes by starWave). " +
             "The turn goes round a point of the star's own bounds, not its pivot")] public Transform star; public Vector2 starSway = new(0, 6);
    [Tooltip("Where the star turns: 0 the centre of its bounds, -0.5 its lowest point (rocks standing on the tree's tip), 0.5 its top")] [Range(-.5f, .5f)] public float starPivot;
    [Tooltip("Off: rocks / spins about the line of sight (in the picture's plane, like a pinwheel, always facing out). On: about the vertical (Unity y = Blender z): a full spin shows its edge at 90 deg")] public bool starTurn = true;
    [Tooltip("The star spins at this many degrees a second (0: it sways by starSway instead); about the vertical a flash of glow each time it faces the eye (starFlash)")] public float starSpin = 45, starFlash = .8f;
    [Header("Sky, star and ice (live only: all zero in check and with the animation off)")]
    [Tooltip("A shooting star, set by XmasMotion every frame: head (x, y: cooler px from the top left), the way it flies (x, y; screen y down); meteorLook = (tail cells, brightness 0..1; 0 none). Cooler only")] public Vector4 meteor; public Vector2 meteorLook;
    [Tooltip("Gold sparkles round the star: how many (0 none, at most 12), the ring's inner half axes in cooler px (the star reaches 43 x 46 px from its middle), how far out (x the inner ring)")] public int sparkCount = 6; public Vector2 sparkRing = new(60, 62); public float sparkOut = 1.7f;
    [Tooltip("Glints on the ice: about this many at once (0 none), seconds one lasts")] public float glintRate = 4, glintTime = .35f;
    [Tooltip("A slow band of moonlight over the ice (XmasIce): gain (0 none), seconds a sweep, width m")] public float sheenGain, sheenPeriod = 18, sheenWidth = .7f;
    [Tooltip("The plume's foot in Blender coordinates at the turntable's rest (the soup pot on the kitchen stove); NaN x: the top of steamFrom's bounds")] public Vector3 steamAtB = new(-.496f, 10.966f, .652f);
    [Tooltip("Steam over a hot dish (the renderer named steamFrom, under 转盘): dim ~ : . letters where the plume is in front of the room. Shape (radius at the dish m, height m, rise m/s, sway m)")]
    public bool steamOn = true; public string steamFrom = "烤肉"; [Range(0, 3)] public float steamAmount = 2.5f; public Vector4 steamShape = new(.05f, .48f, .2f, .03f);
    [Tooltip("A second plume over the roast on the dining table (Blender at rest), x steamAmount2 of the pot's")] public Vector3 steamAt2B = new(-.395f, 9.535f, 1.82f); public float steamAmount2 = .6f;
    [Header("The eye (camera.json)")] public float lens = 199.01369f; public float sensor = 36, shiftX = .021648627f, shiftY = -.002844095f;
    [Header("副屏: camera C (XmasSetup.Build fills these from Data~/side_camera.json and side_snow.json)")]
    public Camera sideEye; public float sideLens = 287.32f, sideSensor = 36; public Vector2 sideShift = new(-.0020831f, .1042095f);
    public Vector2Int sideSize = new(480, 1920); public Vector3Int sideGrid = new(60, 106, 6); public float sideSkyLine = 636, sideDist = 73;
    public Vector4 sideStarBox = new(167.2f, 636, 320.8f, 811.4f); public float[] sidePath = new float[0];   // star box px (x0, y0, x1, y1); side_snow.json path_m per 18 px row from y 0
    public const int SideHideLayer = 31;   // 圣诞老人's subtree: camera C and its id pass leave it out
    [Tooltip("XmasBox sets these by the open pages; in the test scene wantSide draws the side too")] public bool wantMain = true, wantSide;
    [Tooltip("The side eye's picture is sideSize times this")] [Range(1, 2)] public float sideSharpness = 1;
    [Tooltip("0 every drawn frame, 1 every other drawn frame, 2 still")] public int sideRate;
    [Tooltip("The side's own ice mirror (off: dark ice); its star glow x sideStar; rows of crossfade between sky snow and box snow")] public bool sideIce; public float sideStar = .5f; public int skyFade = 3;
    [NonSerialized] public List<Rect> noSnow;   // XmasSidePage: screen px boxes beside the readings (no snow letters there)
    public SkyCells Sky { get; private set; }   // the side's sky snow cells (XmasMotion fills bytes)
    public sealed class SkyCells { public int cols, rows, y0, end; public float rowsPerMetre; public float[] keep; public byte[] drop, bytes; }   // keep[r] = w*p; drop: per-cell base (r: 16ths given up, g 0); bytes: this frame's upload
    public static readonly string[] NoOutline = { "玻璃", "月晕", "Halo" };   // glass and the moon's halo draw no outlines (glass nothing at all, the halo its ids)
    public RenderTexture Screen => main?.screen;   // the cooler's letters (XmasBox, XmasSetup)
    public RenderTexture SideScreen => side?.screen;   // the side's letters, 480 x 1920 (null until the side is drawn)
    public static bool GameClock;
    [Tooltip("Frames drawn per second at most in play mode (the program asks 30): 15 halves the GPU; 0 = every frame")] public float maxFps = 15;
    double capAt = -1, capDebt; bool capDrawn;   // films: the animations follow game time (Time.captureFramerate) instead of the real clock
    [Tooltip("Where you sit: the eye moved round the screen's middle (degrees left/right, up/down). The box stays on the screen: the screen's map (screen pixel -> eye picture) is made again from screen.json for the new eye")]
    public float viewYaw, viewPitch;
    [Tooltip("The turntable: the Empty 转盘 on the tower's axis (the tower and all in it, the star, the ice's two stand-ins) turned round its upright axis by this many degrees (+ = Unity +Y). The star keeps facing you; the ice dips turn with it. ±10 clean, ±15 at most (the rooms' back walls)")]
    public float turn; public string turntableName = "转盘";
    Transform turntable; Quaternion turnRest; bool turnLooked; float turnNow;
    public int ViewVersion { get; private set; }   // changes whenever the eye moves (XmasMotion re-aims the snow)
    Vector3 eyeRestPos; Quaternion eyeRestRot; bool eyeRestSet; float[] scrPos, scrPx; int[] scrTri; Texture2D uvLive; Vector2 lutFor = new(float.NaN, 0); System.Threading.Tasks.Task<ushort[]> baking;
    public Texture2D Glyphs => glyphs;   // the letters' atlas (160 x 18: 20 letters of 8 x 18), e.g. for the side screen's sky band
    public const int PColour = 0, PNormals = 1, PCells = 2, PScreen = 3, PIdsMS = 4, PPre = 5, PDown = 6, PIdsCheck = 7, PField = 8, PIds = 9;   // XmasAscii's passes
    const int W = 2240, H = 1080;
    /// <summary>One eye's targets, material and command buffer: the cooler's eye (main) or camera C (side, flat: the XFLAT variant).</summary>
    sealed class Eye
    {
        public Camera cam; public bool flat; public int W, H, cols, rows, y0;
        public RenderTexture pic, nd, x, mapC, mapN, mapX, cells, cells2, cells3, field, screen, mirrorPic;
        public RenderTexture[] D = new RenderTexture[8], A = new RenderTexture[6], Wm = new RenderTexture[6];
        public RenderTargetIdentifier[] toCells, toPre, toIds; public Material mat; public CommandBuffer cb; public Texture2D snow;
    }
    Eye main, side; bool sideFailed, sideOnce = true; int drawn; Vector2 mistScale;   // drawn: frames past the maxFps cap (the side's every other frame)
    struct Frame { public float gb, sb, rb; public Vector4 tw; public double mx, my; }   // this frame's animation hooks, the same for both eyes
    Texture2D uv, look, glyphs, glyphsBlur, grain, mist, refC, refN, refD, refId, refDH; Material nmat; MaterialPropertyBlock mpb;
    Dictionary<string, int> ids = new(); string[] glass = { "玻璃" }, halo = { "月晕", "Halo" }; readonly HashSet<string> warned = new(); readonly Dictionary<Mesh, Mesh> phased = new();
    Vector3 starPos; Quaternion starRot; Bounds starB; bool starSet, starMoved; float starAngle;
    Renderer steamR; bool steamLooked; double steamPh;
    double spinAll, clkI, sheenPh; Vector2 starPx = new(1170.5f, 86.9f); int starPxFor = -1;   // the star's spin unwrapped (sparkles keep step with its flashes); its middle on the cooler
    double lastTm = -1, spinPh, mistPx, mistPy, clkF, clkG;   // phases advanced frame by frame (speeds may change while running)   // the star at rest: place, turn, bounds
    struct Item { public Renderer r; public Mesh mesh; public int sub, kind, id; }   // one draw of the id pass; kind 0 geometry, 1 flake, 2 halo; mesh null: drawn by DrawRenderer
    readonly List<Item> items = new(); readonly List<Renderer> scanned = new(), scan = new(); double nextScan; bool outsideChecked;
    static readonly int[] Kinds = { 0, 2, 1 };   // geometry, then the halo, then the flakes: neither writes depth, and the flakes in the box are always in front of the halo
    static readonly string[] DN = Enumerable.Range(1, 8).Select(k => "_D" + k).ToArray(), AN = Enumerable.Range(1, 6).Select(k => "_A" + k).ToArray(), WN = Enumerable.Range(1, 6).Select(k => "_W" + k).ToArray();

    string F(string f) => Path.Combine(Path.GetDirectoryName(Application.dataPath), data, f);
    /// <summary>A data file: from the data folder in the editor, from Resources/XmasData in a player (XmasSetup.Build copies the files a live frame needs there,
    /// named with '_' for '/' and '.', e.g. uv.bytes -> XmasData/uv_bytes.bytes).</summary>
    public byte[] Bytes(string f)
    {
        if (File.Exists(F(f))) return File.ReadAllBytes(F(f));
        var a = Resources.Load<TextAsset>(ResName(f)); if (!a) throw new FileNotFoundException($"XmasView: {f} is neither in {data} nor in Resources/{ResName(f)}");
        var b = a.bytes; Resources.UnloadAsset(a); return b;   // copied: the asset itself does not stay in memory
    }
    public string Text(string f) => System.Text.Encoding.UTF8.GetString(Bytes(f));
    public bool Has(string f) => File.Exists(F(f)) || Resources.Load<TextAsset>(ResName(f));
    public static string ResName(string f) => "XmasData/" + f.Replace('/', '_').Replace('.', '_');
    void OnEnable()
    {
        if (!eye || !ascii || !normals || !world) return;
        uv = Raw("uv.bytes", W, H, TextureFormat.RG32); look = Raw("look.bytes", 4096, 1, TextureFormat.RFloat); glyphs = Png(Bytes("glyphs.png"));
        glyphsBlur = Raw("glyphs_blur.bytes", 160, 18, TextureFormat.RFloat); grain = Raw("grain256.bytes", 256, 256, TextureFormat.R8); mist = Raw("mist_noise.bytes", W, H, TextureFormat.R16);
        if (check) { refC = Png(Bytes("check/eye.png")); refN = Png(Bytes("check/eye_n.png")); refD = Png(Bytes("check/eye_d.png")); refId = Raw("check/eye_id.bytes", 2124, 1671, TextureFormat.R8); refDH = Raw("check/eye_dh.bytes", 2124, 1671, TextureFormat.RG32); }
        Table(); items.Clear(); scanned.Clear(); nextScan = double.MinValue; outsideChecked = false;   // the id pass's draws are made again with this table
        int w = Mathf.RoundToInt(1416 * sharpness), h = Mathf.RoundToInt(1114 * sharpness);
        main = Make(eye, W, H, 280, 60, 0, w, h, false, "");   // the cooler: target names as before
        nmat = new Material(normals) { hideFlags = HideFlags.DontSave }; mpb = new MaterialPropertyBlock();
        Lens(); if (mirror) mirror.GetUniversalAdditionalCameraData().renderShadows = false;   // the blurred mirror needs no shadow maps of its own (~2 ms a frame)
        starPxFor = -1;
        if (mirror) { main.mirrorPic = new RenderTexture(w / 2, h / 2, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { useMipMap = true, autoGenerateMips = true, name = "Ice mirror", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; main.mirrorPic.Create(); mirror.targetTexture = main.mirrorPic; }
    }
    /// <summary>One eye's targets: the picture pw x ph (4x MSAA), the screen W x H, cells cols x rows, the glow levels halved from W x H. tag prefixes the names ("" for the cooler).</summary>
    Eye Make(Camera cam, int sw, int sh, int cols, int rows, int y0, int pw, int ph, bool flat, string tag)
    {
        var e = new Eye { cam = cam, flat = flat, W = sw, H = sh, cols = cols, rows = rows, y0 = y0 };
        e.pic = RT(pw, ph, 24, RenderTextureFormat.ARGBHalf, 4, tag + "Eye"); e.nd = RT(pw, ph, 24, RenderTextureFormat.ARGBHalf, 4, tag + "Eye outlines");
        e.x = msIds ? RT(pw, ph, 0, RenderTextureFormat.ARGBHalf, 4, tag + "Eye ids", true) : RT(pw, ph, 24, RenderTextureFormat.ARGBHalf, 1, tag + "Eye ids");   // MRT with nd: the same sample count; never resolved
        e.mapC = RT(sw, sh, 0, RenderTextureFormat.ARGBFloat, 1, tag + "Screen colour"); e.mapN = RT(sw, sh, 0, RenderTextureFormat.ARGBFloat, 1, tag + "Screen outlines"); e.mapX = RT(sw, sh, 0, RenderTextureFormat.ARGBHalf, 1, tag + "Screen ids and fog");
        e.cells = RT(cols, rows, 0, RenderTextureFormat.ARGBFloat, 1, tag + "Cells"); e.cells2 = RT(cols, rows, 0, RenderTextureFormat.ARGBFloat, 1, tag + "Cells kind"); e.cells3 = RT(cols, rows, 0, RenderTextureFormat.RFloat, 1, tag + "Cells rooms"); e.field = RT(cols, rows, 0, RenderTextureFormat.RFloat, 1, tag + "Warm field");
        var s = new Vector2Int(sw, sh);
        for (int k = 0; k < 8; k++)
        {
            s = new Vector2Int((s.x + 1) / 2, (s.y + 1) / 2);   // 2240 x 1080: 1120 x 540 ... 9 x 5 (glow levels 1..8)
            e.D[k] = RT(s.x, s.y, 0, RenderTextureFormat.ARGBHalf, 1, tag + "Glow D" + (k + 1), false, FilterMode.Bilinear);
            if (k < 6) { e.A[k] = RT(s.x, s.y, 0, RenderTextureFormat.ARGBHalf, 1, tag + "Glow A" + (k + 1), false, FilterMode.Bilinear); e.Wm[k] = RT(s.x, s.y, 0, RenderTextureFormat.RHalf, 1, tag + "Glow W" + (k + 1), false, FilterMode.Bilinear); }
        }
        e.screen = RT(sw, sh, 0, RenderTextureFormat.ARGB32, 1, tag + "Screen");
        e.toCells = new RenderTargetIdentifier[] { e.cells, e.cells2, e.cells3 }; e.toPre = new RenderTargetIdentifier[] { e.D[0], e.A[0], e.Wm[0] }; e.toIds = new RenderTargetIdentifier[] { e.nd, e.x };   // the MRT sets, made once (no garbage per frame)
        e.mat = new Material(ascii) { hideFlags = HideFlags.DontSave };
        if (flat) e.mat.EnableKeyword("XFLAT");
        e.cb = new CommandBuffer { name = tag + "Xmas letters" };
        if (flat) e.snow = new Texture2D(cols, rows, TextureFormat.RG16, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        cam.targetTexture = e.pic;
        return e;
    }
    void Free(Eye e)
    {
        if (e.cam) e.cam.targetTexture = null;
        if (mirror && e.mirrorPic && mirror.targetTexture == e.mirrorPic) mirror.targetTexture = null;
        e.cb?.Release();
        foreach (var t in new[] { e.pic, e.nd, e.x, e.mapC, e.mapN, e.mapX, e.cells, e.cells2, e.cells3, e.field, e.screen, e.mirrorPic }.Concat(e.D).Concat(e.A).Concat(e.Wm)) if (t) { t.Release(); DestroyImmediate(t); }
        if (e.mat) DestroyImmediate(e.mat);
        if (e.snow) DestroyImmediate(e.snow);
    }
    void OnDisable()
    {
        if (mirror) mirror.targetTexture = null;
        if (main != null) Free(main);
        main = null; FreeSide();
        StarRest(); starSet = false;
        steamLooked = false; steamR = null;
        if (turntable) turntable.rotation = turnRest; turnLooked = false; turnNow = 0;
        if (uvLive) DestroyImmediate(uvLive); uvLive = null; baking = null; lutFor = new(float.NaN, 0); if (eyeRestSet && eye) eye.transform.SetPositionAndRotation(eyeRestPos, eyeRestRot); eyeRestSet = false;
        foreach (var o in new Object[] { uv, look, glyphs, glyphsBlur, grain, mist, refC, refN, refD, refId, refDH, nmat }) if (o) DestroyImmediate(o);
        foreach (var m in phased.Values) if (m) DestroyImmediate(m); phased.Clear();
    }
    void LateUpdate() { if (Application.isPlaying) Draw(); }
    static RenderTexture RT(int w, int h, int depth, RenderTextureFormat f, int aa, string n, bool ms = false, FilterMode fm = FilterMode.Point)
    {
        var t = new RenderTexture(w, h, depth, f, RenderTextureReadWrite.Linear) { antiAliasing = aa, bindTextureMS = ms, name = n, filterMode = fm, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; t.Create(); return t;
    }
    Texture2D Raw(string f, int w, int h, TextureFormat fmt)   // raw texels, rows bottom-first (export_check.py), not taken for sRGB
    {
        var t = new Texture2D(w, h, fmt, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; t.LoadRawTextureData(Bytes(f)); t.Apply(false); return t;
    }
    static Texture2D Png(byte[] f)   // the bytes as they are, not taken for sRGB
    {
        var a = new Texture2D(2, 2); a.LoadImage(f); var t = new Texture2D(a.width, a.height, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        t.SetPixels32(a.GetPixels32()); t.Apply(false); DestroyImmediate(a); return t;
    }
    /// <summary>Material name -> look id: classes.json (the model's 材质→类别 with 球金/丝带 -> 16, alias Ice -> 9), then the table XmasSetup.Build stored here.</summary>
    void Table()
    {
        ids = new Dictionary<string, int>(); warned.Clear();
        if (Has("classes.json"))
        {
            string j = Text("classes.json");
            foreach (var kv in JsonMap(j, "material_to_id").Concat(JsonMap(j, "runtime_aliases"))) ids[kv.Key] = kv.Value;
            var g = JsonList(j, "not_drawn_substrings"); if (g.Length > 0) glass = g; var hl = JsonList(j, "halo_substrings"); if (hl.Length > 0) halo = hl;
        }
        for (int i = 0; i < Mathf.Min(idNames.Length, idValues.Length); i++) ids[idNames[i]] = idValues[i];
    }
    /// <summary>The look id of a material; an unknown name gets the fallback (13: plain outdoor clutter) and one warning.</summary>
    public int IdOf(string name, int fallback = 13)
    {
        name = name.Replace(" (Instance)", "");
        if (ids.TryGetValue(name, out int v)) return v;
        if (warned.Add(name)) Debug.LogWarning($"XmasView: material '{name}' has no look id (classes.json / XmasSetup.Build), drawn as {fallback}");
        return fallback;
    }
    /// <summary>The flat "name": number pairs of one JSON object (no nesting), e.g. "material_to_id" or "材质→类别".</summary>
    public static Dictionary<string, int> JsonMap(string json, string key)
    {
        var r = new Dictionary<string, int>(); var m = Regex.Match(json, "\"" + Regex.Escape(key) + @"""\s*:\s*\{([^}]*)\}"); if (!m.Success) return r;
        foreach (Match e in Regex.Matches(m.Groups[1].Value, @"""((?:[^""\\]|\\.)*)""\s*:\s*(-?\d+)")) r[Regex.Unescape(e.Groups[1].Value)] = int.Parse(e.Groups[2].Value);
        return r;
    }
    /// <summary>The strings of one flat JSON list.</summary>
    public static string[] JsonList(string json, string key)
    {
        var m = Regex.Match(json, "\"" + Regex.Escape(key) + @"""\s*:\s*\[([^\]]*)\]"); if (!m.Success) return new string[0];
        return Regex.Matches(m.Groups[1].Value, @"""((?:[^""\\]|\\.)*)""").Cast<Match>().Select(e => Regex.Unescape(e.Groups[1].Value)).ToArray();
    }
    /// <summary>Blender's lens: focal length over a sensor as wide as the picture, the shift in parts of the width (its longer side).</summary>
    void Lens()
    {
        float f = lens / sensor * 1416, n = 30, fa = 150; var m = Matrix4x4.zero; m.m00 = 2 * f / 1416; m.m11 = 2 * f / 1114; m.m02 = 2 * shiftX; m.m12 = 2 * shiftY * 1416 / 1114;
        m.m22 = -(fa + n) / (fa - n); m.m23 = -2 * fa * n / (fa - n); m.m32 = -1; eye.nearClipPlane = n; eye.farClipPlane = fa; eye.projectionMatrix = m;
    }
    /// <summary>Camera C's lens as Lens(): Blender's focal length with the longer (upright) side as the sensor, the shift in parts of that side.</summary>
    void SideLens()
    {
        float L = Mathf.Max(sideSize.x, sideSize.y), f = sideLens / sideSensor * L, n = 30, fa = 150; var m = Matrix4x4.zero;
        m.m00 = 2 * f / sideSize.x; m.m11 = 2 * f / sideSize.y; m.m02 = 2 * sideShift.x * L / sideSize.x; m.m12 = 2 * sideShift.y * L / sideSize.y;
        m.m22 = -(fa + n) / (fa - n); m.m23 = -2 * fa * n / (fa - n); m.m32 = -1; sideEye.nearClipPlane = n; sideEye.farClipPlane = fa; sideEye.projectionMatrix = m;
    }
    /// <summary>The side eye's targets and the sky snow cells, made when the side is first wanted. No camera C (the prefab not rebuilt): sideFailed, the old crop instead.</summary>
    bool SideSetup()
    {
        if (!sideEye) { sideFailed = true; Debug.LogWarning("XmasView: no side camera (run 圣诞/搭建测试场景)"); return false; }
        SideLens(); var pm = sideEye.projectionMatrix; mistScale = new Vector2(2239 * (2 * lens / sensor) / pm.m00, 1079 * (2 * lens / sensor * 1416 / 1114) / pm.m11);   // mist grain per metre as on the cooler (base Lens): about (388, 950)
        sideEye.cullingMask &= ~(1 << SideHideLayer);   // Santa's layer stays out (XmasSetup.Build sets it too)
        var s = new SkyCells { cols = sideGrid.x, rows = sideGrid.y, y0 = sideGrid.z };
        side = Make(sideEye, sideSize.x, sideSize.y, s.cols, s.rows, s.y0, Mathf.RoundToInt(sideSize.x * sideSharpness), Mathf.RoundToInt(sideSize.y * sideSharpness), true, "Side ");
        s.keep = new float[s.rows]; s.drop = new byte[s.cols * s.rows * 2]; s.bytes = new byte[s.drop.Length]; s.end = s.rows;
        float pmax = sidePath.Length > 0 ? Mathf.Max(sidePath.Max(), 1e-3f) : 1;
        for (int r = 0; r < s.rows; r++)
        {
            float yc = s.y0 + 18 * r + 9, w = Mathf.Clamp01((yc - sideSkyLine) / (Mathf.Max(skyFade, 1) * 18) + .5f);   // w: share of box snow (0 in the sky band, 1 below the star's top)
            float p = sidePath.Length > 0 ? sidePath[Mathf.Clamp((int)(yc / 18), 0, sidePath.Length - 1)] / pmax : 1;   // json rows start at y 0, the grid at y0
            s.keep[r] = w * p;
            byte d = (byte)Mathf.RoundToInt(16 * (1 - w));
            for (int c = 0; c < s.cols; c++) s.drop[((s.rows - 1 - r) * s.cols + c) * 2] = d;
            if (w >= 1 && s.end == s.rows) s.end = r;   // 36: rows 34-35 are the crossfade
        }
        s.rowsPerMetre = sideLens / sideSensor * Mathf.Max(sideSize.x, sideSize.y) / Mathf.Max(sideDist, 1) / 18;   // about 11.7
        Sky = s; sideOnce = true; return true;
    }
    /// <summary>Draw the side this frame? Counts drawn frames (after the maxFps cap), not Time.frameCount; once after setup or a setting change.</summary>
    bool SideDue() { bool once = sideOnce; sideOnce = false; return once || sideRate == 0 || (sideRate == 1 && (drawn & 1) == 0); }
    /// <summary>The side drawn again at the next frame (still: 实时画面 off).</summary>
    public void SideRefresh() => sideOnce = true;
    /// <summary>The side eye's targets freed (its page closed or lying); made again when wanted.</summary>
    public void FreeSide() { if (side != null) Free(side); side = null; Sky = null; sideFailed = false; }
    /// <summary>The eye moved round the screen's middle by viewYaw / viewPitch; the projection widened to keep the whole screen in the picture, and the screen's map made again (on a worker thread: ~0.1-0.3 s, the old map meanwhile).</summary>
    void View(double tm)
    {
        if (!eyeRestSet) { eyeRestPos = eye.transform.position; eyeRestRot = eye.transform.rotation; eyeRestSet = true; }
        bool moved = viewYaw != 0 || viewPitch != 0;
        if (!moved) { if (eye.transform.position != eyeRestPos || eye.transform.rotation != eyeRestRot) { eye.transform.SetPositionAndRotation(eyeRestPos, eyeRestRot); ViewVersion++; } lutFor = new(float.NaN, 0); return; }
        if (scrPos == null && !LoadScreen()) return;
        Vector3 piv = Vector3.zero; int nv = scrPos.Length / 3; for (int i = 0; i < nv; i++) piv += ScreenVertex(i); piv /= nv;
        var q = Quaternion.AngleAxis(viewYaw, Vector3.up) * Quaternion.AngleAxis(viewPitch, eyeRestRot * Vector3.right);
        var pos = piv + q * (eyeRestPos - piv); var rot = q * eyeRestRot; if (pos != eye.transform.position || rot != eye.transform.rotation) { eye.transform.SetPositionAndRotation(pos, rot); ViewVersion++; }
        // the screen's corners in the base projection (Lens): scale and shift it so that all of the screen stays inside, the pixels' shape kept
        var m = eye.projectionMatrix; var v = eye.worldToCameraMatrix; float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
        for (int i = 0; i < nv; i++) { var c = v.MultiplyPoint(ScreenVertex(i)); float w = -c.z; if (w <= .01f) continue; float nx = (m.m00 * c.x + m.m02 * c.z) / w, ny = (m.m11 * c.y + m.m12 * c.z) / w; x0 = Mathf.Min(x0, nx); x1 = Mathf.Max(x1, nx); y0 = Mathf.Min(y0, ny); y1 = Mathf.Max(y1, ny); }
        float k = Mathf.Min(1.96f / Mathf.Max(x1 - x0, 1e-3f), 1.96f / Mathf.Max(y1 - y0, 1e-3f)), cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
        m.m00 *= k; m.m11 *= k; m.m02 = k * m.m02 - k * cx; m.m12 = k * m.m12 - k * cy; eye.projectionMatrix = m;   // ndc' = k ndc - k c (m02 multiplies z = -w)
        if (baking != null && baking.IsCompleted) { if (baking.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) Upload(baking.Result); baking = null; }
        var key = new Vector2(viewYaw, viewPitch); if (key != lutFor && baking == null) { lutFor = key; baking = BakeMap(); }
    }
    Vector3 ScreenVertex(int i) => world.position + toBlender.transpose.MultiplyVector(new Vector3(scrPos[3 * i], scrPos[3 * i + 1], scrPos[3 * i + 2]));
    /// <summary>The live effects' uniforms on one eye's material (all off in check / with the animation off).</summary>
    void Effects(Material m, Camera cam, bool cooler, bool anim, double tm)
    {
        double sc = starSpin != 0 && starTurn ? spinAll / 180 : tm / Math.Max(starWave.y, .5f) - .25; sc -= Math.Floor(sc / 4096) * 4096;   // bursts: each time the spinning star faces you, else at each peak of its breathing
        bool iceOk = anim && !float.IsNaN(iceY);
        m.SetVector("_XMeteor", meteor);
        m.SetVector("_XMeteor2", anim && cooler ? new Vector4(meteorLook.x, meteorLook.y, 0, 0) : Vector4.zero);
        Vector2 sp = starPx, ring = sparkRing;
        if (!cooler) { sp = new((sideStarBox.x + sideStarBox.z) / 2, (sideStarBox.y + sideStarBox.w) / 2); ring = Vector2.Scale(new(sideStarBox.z - sideStarBox.x, sideStarBox.w - sideStarBox.y), new(sparkRing.x / 87, sparkRing.y / 93)); }   // camera C: the star's box (camera_C.json), the ring in the cooler's proportion (star 87 x 93 px there)
        m.SetVector("_XSpark", new Vector4(sp.x, sp.y, ring.x, ring.y));
        m.SetVector("_XSpark2", new Vector4(anim && star ? Mathf.Clamp(sparkCount, 0, 12) : 0, (float)sc, Mathf.Max(sparkOut, 1), 0));
        m.SetVector("_XGlint", new Vector4(iceOk ? glintRate / 440f : 0, (float)(Math.Floor(clkI) % 65536), (float)(clkI - Math.Floor(clkI)), iceOk ? iceY : 0));   // 440 = ~517 ice cells x .85 of a slot lit
        m.SetVector("_XGlintDip", iceDip);
        Steam(m, cam, anim);
    }
    /// <summary>The steam plumes: the soup pot (steamAtB) and the roast (steamAt2B, x steamAmount2): feet, shape and their boxes in this eye's picture (0: off).</summary>
    void Steam(Material m, Camera cam, bool anim)
    {
        Vector4 p = Vector4.zero, box = Vector4.zero, p2 = Vector4.zero, box2 = Vector4.zero;
        if (anim && steamOn && steamAmount > 0)
        {
            if (!float.IsNaN(steamAtB.x)) Plume(steamAtB, steamAmount, cam, out p, out box);
            if (steamAmount2 > 0 && !float.IsNaN(steamAt2B.x)) Plume(steamAt2B, steamAmount * steamAmount2, cam, out p2, out box2);
        }
        m.SetVector("_XSteamP", p); m.SetVector("_XSteamBox", box); m.SetVector("_XSteamP2", p2); m.SetVector("_XSteamBox2", box2);
        m.SetVector("_XSteamS", steamShape); m.SetVector("_XSteamR", cam.transform.right); m.SetFloat("_XSteamT", (float)steamPh);
    }
    /// <summary>A plume whose foot is a fixed point of the room (Blender coordinates at the turntable's rest), carried round by the turntable.</summary>
    void Plume(Vector3 atB, float amount, Camera cam, out Vector4 p, out Vector4 box)
    {
        var foot = world.position + toBlender.transpose.MultiplyVector(atB);
        if (turntable) foot = turntable.position + turntable.rotation * Quaternion.Inverse(turnRest) * (foot - turntable.position);
        p = new Vector4(foot.x, foot.y, foot.z, amount);
        float r = steamShape.x * 2.8f + steamShape.w + .03f, h = steamShape.y, u0 = 1, v0 = 1, u1 = 0, v1 = 0; var vp = cam.projectionMatrix * cam.worldToCameraMatrix;
        for (int k = 0; k < 8; k++)
        {
            var c = vp * new Vector4(foot.x + ((k & 1) == 0 ? -r : r), foot.y + ((k & 4) == 0 ? 0 : h), foot.z + ((k & 2) == 0 ? -r : r), 1);
            float u = c.x / c.w * .5f + .5f, v = .5f - c.y / c.w * .5f; u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v);
        }
        box = new Vector4(u0, v0, u1, v1);
    }
    /// <summary>Where a world point shows on the cooler (px from the top left): the line from the eye through screen.json's triangles. Depends on the eye's place only.</summary>
    public bool ScreenPx(Vector3 p, out Vector2 px)
    {
        px = default; if (scrPos == null && !LoadScreen()) return false;
        Vector3 o = eye.transform.position, d = p - o;
        for (int t = 0; t + 2 < scrTri.Length; t += 3)
        {
            int ia = scrTri[t], ib = scrTri[t + 1], ic = scrTri[t + 2]; Vector3 a = ScreenVertex(ia), e1 = ScreenVertex(ib) - a, e2 = ScreenVertex(ic) - a, q = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, q); if (Mathf.Abs(det) < 1e-9f) continue;
            Vector3 s = o - a, r = Vector3.Cross(s, e1); float u = Vector3.Dot(s, q) / det, v = Vector3.Dot(d, r) / det;
            if (u < -1e-5f || v < -1e-5f || u + v > 1 + 1e-5f || Vector3.Dot(e2, r) / det <= 0) continue;
            px = new Vector2(scrPx[2 * ia] * (1 - u - v) + scrPx[2 * ib] * u + scrPx[2 * ic] * v, scrPx[2 * ia + 1] * (1 - u - v) + scrPx[2 * ib + 1] * u + scrPx[2 * ic + 1] * v); return true;
        }
        return false;
    }
    bool LoadScreen()
    {
        try { var j = Text("screen.json"); scrPos = JsonFloats(j, "pos"); scrPx = JsonFloats(j, "px"); scrTri = System.Array.ConvertAll(JsonFloats(j, "tris"), f => (int)f); return scrPos.Length > 0; }
        catch (System.Exception e) { Debug.LogWarning("XmasView: screen.json: " + e.Message); scrPos = null; viewYaw = viewPitch = 0; return false; }
    }
    static float[] JsonFloats(string json, string key) { var m = Regex.Match(json, "\"" + key + @"""\s*:\s*\[([^\]]*)\]"); return m.Success ? System.Array.ConvertAll(m.Groups[1].Value.Split(','), s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)) : new float[0]; }
    /// <summary>The screen's map for the eye as it is now: every screen pixel's point on the curved screen (screen.json's triangles, by pixel) through the eye's projection -> (U, V from the top) of the eye picture.
    /// RG32, rows bottom-first, as uv.bytes (which this equals for the eye at rest, to 0.4 eye pixels).</summary>
    System.Threading.Tasks.Task<ushort[]> BakeMap()
    {
        var vp = eye.projectionMatrix * eye.worldToCameraMatrix; int nv = scrPos.Length / 3; var wv = new Vector3[nv]; for (int i = 0; i < nv; i++) wv[i] = ScreenVertex(i);
        var px = scrPx; var tri = scrTri; return System.Threading.Tasks.Task.Run(() => Raster(vp, wv, px, tri));
    }
    static ushort[] Raster(Matrix4x4 vp, Vector3[] wv, float[] scrPx, int[] scrTri)
    {
        var data = new ushort[W * H * 2];
        for (int t = 0; t + 2 < scrTri.Length; t += 3)
        {
            int ia = scrTri[t], ib = scrTri[t + 1], ic = scrTri[t + 2]; Vector2 a = new(scrPx[2 * ia], scrPx[2 * ia + 1]), b = new(scrPx[2 * ib], scrPx[2 * ib + 1]), c = new(scrPx[2 * ic], scrPx[2 * ic + 1]);
            float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-9f) continue;
            int xa = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - .5f)), xb = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + .5f));
            int ya = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - .5f)), yb = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + .5f));
            for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++)
            {
                float gx = x + .5f, gy = y + .5f, l0 = ((b.y - c.y) * (gx - c.x) + (c.x - b.x) * (gy - c.y)) / d, l1 = ((c.y - a.y) * (gx - c.x) + (a.x - c.x) * (gy - c.y)) / d, l2 = 1 - l0 - l1;
                if (l0 < -1e-5f || l1 < -1e-5f || l2 < -1e-5f) continue;
                var wp = wv[ia] * l0 + wv[ib] * l1 + wv[ic] * l2; var h = vp * new Vector4(wp.x, wp.y, wp.z, 1); if (h.w <= 1e-6f) continue;
                float u = h.x / h.w * .5f + .5f, vt = .5f - h.y / h.w * .5f; int o = ((H - 1 - y) * W + x) * 2;
                data[o] = (ushort)Mathf.Clamp(Mathf.RoundToInt(u * 65535), 0, 65535); data[o + 1] = (ushort)Mathf.Clamp(Mathf.RoundToInt(vt * 65535), 0, 65535);
            }
        }
        return data;
    }
    void Upload(ushort[] data)
    {
        if (!uvLive) uvLive = new Texture2D(W, H, TextureFormat.RG32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        uvLive.SetPixelData(data, 0); uvLive.Apply(false);
    }
    static float Wave(double t, float period) => period > 0 ? (float)Math.Sin(2 * Math.PI * t / period) : 0;
    public void Draw()
    {
        if (Application.isPlaying && !check && maxFps > 0 && maxFps < 60)
        {   // fewer frames: the picture of the last one stays on the screen
            double now = Time.unscaledTimeAsDouble; if (capAt >= 0) capDebt = Math.Min(capDebt + (now - capAt) * maxFps, 2); capAt = now;
            if (capDrawn && capDebt < .98) return; capDebt = Math.Max(0, capDebt - 1); capDrawn = true;
        }
        if (main == null) return;
        if ((check && (!refC || !refId)) || main.pic.width != Mathf.RoundToInt(1416 * sharpness) || (main.x.antiAliasing > 1) != msIds) { OnDisable(); OnEnable(); if (main == null) return; }   // changed in the inspector
        if (side != null && side.pic.width != Mathf.RoundToInt(sideSize.x * sideSharpness)) FreeSide();   // sideSharpness changed: made again below
        double tm = GameClock ? Time.timeAsDouble : Time.realtimeSinceStartupAsDouble; bool anim = animate && !check;
        if (anim) { double dt = lastTm < 0 ? 0 : Math.Min(Math.Max(tm - lastTm, 0), .25); spinPh = (spinPh + starSpin * dt) % 360; mistPx = (mistPx + mistDrift.x * dt) % (2 * W); mistPy = (mistPy + mistDrift.y * dt) % (2 * H);
                    clkF += dt / Math.Max(firTwinkle.y, .05f); clkF -= Math.Floor(clkF); clkG += dt / Math.Max(garlandChase.y, .05f); clkG -= Math.Floor(clkG);
                    spinAll += starSpin * dt; clkI += dt / Math.Max(glintTime, .05f); sheenPh = (sheenPh + dt / Math.Max(sheenPeriod, 1f)) % 1;
                    steamPh = (steamPh + dt * steamShape.z * 4.5 / Math.Max(steamShape.y, .05f)) % 256; } lastTm = tm;
        drawn++;
        if (!check)
        {
            Shader.SetGlobalVector("_XIceDip", iceDip); Shader.SetGlobalVector("_XIceDipA", mistDipAngles); Shader.SetGlobalMatrix("_XIceToB", toBlender); Shader.SetGlobalVector("_XIceOrigin", world.position); Shader.SetGlobalVector("_XIceAxis", new Vector4(-1.115f, 10.015f, DipView(), 0));
            Shader.SetGlobalVector("_XIceSheen", new Vector4(anim ? sheenGain : 0, (float)sheenPh, Mathf.Max(sheenWidth, .1f), 0));
            Turn(); Sway(tm, anim);
        }
        var f = Hooks(tm, anim);   // once: both eyes show the same moment
        bool sideOk = !check && wantSide && !sideFailed && (side != null || SideSetup());
        if (check || wantMain || (wantSide && sideFailed)) DrawEye(main, f, tm, anim);   // no camera C: the cooler's picture for the side page's old crop
        if (sideOk && SideDue()) DrawEye(side, f, tm, anim);
        if (!Application.isPlaying) StarRest();   // a frame shot in the editor leaves the scene as it was (the eye and the id pass have the swayed star already)
    }
    /// <summary>The animation hooks of this frame (identity in check mode).</summary>
    Frame Hooks(double tm, bool anim)
    {
        float gb = glowBreath, sb = starBreath, rb = redBreath; var tw = Vector4.zero; double mx = mistOffset.x, my = mistOffset.y;
        if (anim)
        {
            gb *= 1 + glowWave.x * Wave(tm, glowWave.y); sb *= 1 + starWave.x * Wave(tm, starWave.y); if (starSpin != 0 && starTurn) sb *= 1 + starFlash * Mathf.Pow(Mathf.Abs(Mathf.Cos(starAngle * Mathf.Deg2Rad)), 12);   // a flash each time the spinning star faces the eye
            rb *= 1 + redWave.x * Wave(tm, redWave.y);
            mx += mistPx; my += mistPy; double cf = clkF, cg = clkG;
            tw = new Vector4(Mathf.Max(firTwinkle.x, .001f), Mathf.Max(garlandChase.x, .001f), (float)(cf - Math.Floor(cf)), (float)(cg - Math.Floor(cg)));   // x > 0: on (0 in check)
        }
        if (check) { gb = sb = rb = 1; mx = my = 0; }
        mx -= Math.Floor(mx / (2 * W)) * 2 * W; my -= Math.Floor(my / (2 * H)) * 2 * H;   // mirror addressing repeats every 2 sizes
        return new Frame { gb = gb, sb = sb, rb = rb, tw = tw, mx = mx, my = my };
    }
    /// <summary>One eye's frame: its camera (and ice mirror), its ids, the letter passes. Its command buffer runs right after its own Render (particle billboards are built per camera).</summary>
    void DrawEye(Eye e, Frame f, double tm, bool anim)
    {
        var c = e.cb; var m = e.mat; bool cool = e == main;
        c.Clear(); c.SetGlobalTexture("_XLook", look);
        if (!check)
        {
            if (cool) { Lens(); View(tm); if (star && starSet && starPxFor != ViewVersion) { if (!ScreenPx(starB.center, out starPx)) starPx = new Vector2(1170.5f, 86.9f); starPxFor = ViewVersion; } }
            else SideLens();
            var rp = UniversalRenderPipeline.asset; float sd = rp ? rp.shadowDistance : 0; if (rp) rp.shadowDistance = 110;   // the box is 66..81 m from the eye: the project's shadow distance (80) would fade its shadows away
            try { Mirror(e); e.cam.Render(); } finally { if (rp) rp.shadowDistance = sd; }
            Outlines(c, e, tm, cool ? 0 : 1 << SideHideLayer);
        }
        Texture tc = check ? refC : e.pic, tn = check ? refN : e.nd;
        m.SetTexture("_UV", !check && uvLive && (viewYaw != 0 || viewPitch != 0) ? uvLive : uv); m.SetTexture("_EyeC", tc); m.SetTexture("_EyeN", tn); m.SetTexture("_EyeD", check ? refD : e.nd); m.SetVector("_EyeC_TexelSize", Size(tc)); m.SetVector("_EyeN_TexelSize", Size(tn));
        m.SetTexture("_MapC", e.mapC); m.SetTexture("_MapN", e.mapN); m.SetTexture("_MapX", e.mapX); m.SetTexture("_Cells", e.cells); m.SetTexture("_Cells2", e.cells2); m.SetTexture("_Cells3", e.cells3); m.SetTexture("_Field", e.field);
        m.SetTexture("_Glyphs", glyphs); m.SetTexture("_GlyphsBlur", glyphsBlur); m.SetTexture("_Grain", grain); m.SetTexture("_MistNoise", mist);
        for (int k = 0; k < 8; k++) m.SetTexture(DN[k], e.D[k]);
        for (int k = 0; k < 6; k++) { m.SetTexture(AN[k], e.A[k]); m.SetTexture(WN[k], e.Wm[k]); }
        int idPass;
        if (check) { m.SetTexture("_CheckId", refId); m.SetTexture("_CheckDH", refDH); m.SetVector("_XSize", new Vector4(refId.width, refId.height)); idPass = PIdsCheck; }
        else { m.SetTexture(msIds ? "_EyeX" : "_EyeX1", e.x); m.SetVector("_XSize", new Vector4(e.x.width, e.x.height)); idPass = msIds ? PIdsMS : PIds; }
        m.SetFloat("_GlowBreath", f.gb); m.SetFloat("_StarBreath", cool ? f.sb : f.sb * sideStar); m.SetFloat("_RedBreath", f.rb); m.SetVector("_MistOff", new Vector4((float)f.mx, (float)f.my)); m.SetVector("_Twinkle", f.tw);
        m.SetVector("_XDip", check ? Vector4.zero : mistDip); m.SetVector("_XDipA", mistDipAngles); m.SetMatrix("_XEyeInvVP", (e.cam.projectionMatrix * e.cam.worldToCameraMatrix).inverse); m.SetVector("_XEyePos", e.cam.transform.position);
        m.SetMatrix("_XToB", toBlender); m.SetVector("_XWorldPos", world.position); m.SetVector("_XAxis", new Vector4(-1.115f, 10.015f, DipView(), 0));   // the tower's axis (Blender x, y) and the view's angle (滑冰路线.json VIEW)
        m.SetFloat("_Check", check ? 1 : 0); m.SetFloat("_Show", show); m.SetFloat("_Flame", anim ? Mathf.Max(flame, 0) : 1);
        if (!cool)
        {   // the side's grid and sky snow (XFLAT)
            m.SetVector("_XScr", new Vector4(e.W, e.H, sideStar, 0)); m.SetVector("_XGrid", new Vector4(e.cols, e.rows, e.y0)); m.SetVector("_XMist", mistScale);
            if (Sky != null) { e.snow.SetPixelData(Sky.bytes, 0); e.snow.Apply(false); }
            m.SetTexture("_XSnowCells", e.snow);
        }
        Effects(m, e.cam, cool, anim, tm);
        Full(c, m, e.mapC, PColour); Full(c, m, e.mapN, PNormals); Full(c, m, e.mapX, idPass);
        Mrt(c, m, PCells, e.toCells, e.cells);
        Mrt(c, m, PPre, e.toPre, e.D[0]);
        for (int k = 1; k < 8; k++) { Down(c, m, e.D[k - 1], e.D[k]); if (k < 6) { Down(c, m, e.A[k - 1], e.A[k]); Down(c, m, e.Wm[k - 1], e.Wm[k]); } }
        Full(c, m, e.field, PField); Full(c, m, e.screen, PScreen); Graphics.ExecuteCommandBuffer(c);
    }
    /// <summary>Option A for the star: a sway round a point of its bounds (starPivot), about the line of sight from the eye to that point (or the vertical: starTurn).
    /// Independent of the model's pivot (the handoff scene.glb has the star's at the glTF origin, ~11 m away).</summary>
    void Sway(double tm, bool anim)
    {
        if (!star) return;
        if (!starSet) { starPos = star.position; starRot = star.rotation; starB = star.TryGetComponent(out Renderer r) ? r.bounds : new Bounds(starPos, Vector3.zero); starSet = true; }   // at rest
        float a = !anim ? 0 : starSpin != 0 ? (float)spinPh : starSway.x * Wave(tm, starSway.y); starAngle = a;
        if (a == 0 && turnNow == 0) { StarRest(); return; }   // turned: the star still set, so that it keeps facing you
        Vector3 at = starB.center + Vector3.up * (starPivot * starB.size.y);
        var q = Quaternion.AngleAxis(a, starTurn ? Vector3.up : (at - eye.transform.position).normalized);
        star.SetPositionAndRotation(at + q * (starPos - at), q * starRot); starMoved = true;
    }
    /// <summary>The turntable to its angle (0 in check), round the world's upright through its own origin (the tower's axis).</summary>
    void Turn()
    {
        if (!turnLooked) { turnLooked = true; foreach (var t in world.GetComponentsInChildren<Transform>(true)) if (t.name == turntableName) { turntable = t; turnRest = t.rotation; break; } }
        if (!turntable) { turnNow = 0; return; }
        float a = check ? 0 : turn; if (a == turnNow && (a != 0 || turntable.rotation == turnRest)) return;
        turntable.rotation = Quaternion.AngleAxis(a, Vector3.up) * turnRest; turnNow = a;
    }
    /// <summary>The view's angle (滑冰路线.json VIEW, radians from Blender +X) that the dips measure from, turned with the turntable so that they stay on the ice's stand-ins.</summary>
    float DipView()
    {
        const float view = -.70521f; if (turnNow == 0) return view;
        var d = toBlender.MultiplyVector(Quaternion.AngleAxis(turnNow, Vector3.up) * toBlender.transpose.MultiplyVector(new Vector3(Mathf.Cos(view), Mathf.Sin(view), 0)));
        return Mathf.Atan2(d.y, d.x);
    }
    void StarRest() { if (star && starSet && starMoved) star.SetPositionAndRotation(starPos, starRot); starMoved = false; }
    /// <summary>The box seen in the ice: this eye's view reflected about the ice (y = iceY), everything below the ice cut away by an oblique near plane.
    /// The side only with sideIce (its own half size picture); without it its ice gets a black reflection.</summary>
    void Mirror(Eye e)
    {
        bool cool = e == main; var pic = !mirror || float.IsNaN(iceY) ? null : cool ? e.mirrorPic : sideIce ? SideMirror(e) : null;
        if (!pic) { if (!cool) Shader.SetGlobalTexture("_XIceReflection", Texture2D.blackTexture); return; }
        var cam = e.cam; if (mirror.targetTexture != pic) mirror.targetTexture = pic;
        var r = Matrix4x4.identity; r.m11 = -1; r.m13 = 2 * iceY; mirror.transform.SetPositionAndRotation(r.MultiplyPoint(cam.transform.position), cam.transform.rotation);   // the place, for the lighting; the view is the matrix
        var v = cam.worldToCameraMatrix * r; mirror.worldToCameraMatrix = v; Vector3 p = v.MultiplyPoint(new Vector3(0, iceY + .002f, 0)), n = v.MultiplyVector(Vector3.up).normalized;
        mirror.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n)));
        GL.invertCulling = true; try { mirror.Render(); } finally { GL.invertCulling = false; }   // mirrored, faces turn round
        Shader.SetGlobalTexture("_XIceReflection", pic);
    }
    RenderTexture SideMirror(Eye e)   // made when first wanted, freed with the side
    {
        if (!e.mirrorPic) { e.mirrorPic = new RenderTexture(e.pic.width / 2, e.pic.height / 2, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { useMipMap = true, autoGenerateMips = true, name = "Side ice mirror", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; e.mirrorPic.Create(); }
        return e.mirrorPic;
    }
    static Vector4 Size(Texture t) => new(1f / t.width, 1f / t.height, t.width, t.height);
    static void Full(CommandBuffer c, Material m, RenderTexture t, int pass) { c.SetRenderTarget(t); c.DrawProcedural(Matrix4x4.identity, m, pass, MeshTopology.Triangles, 3); }
    static void Mrt(CommandBuffer c, Material m, int pass, RenderTargetIdentifier[] t, RenderTexture first) { c.SetRenderTarget(t, first.depthBuffer); c.DrawProcedural(Matrix4x4.identity, m, pass, MeshTopology.Triangles, 3); }
    static void Down(CommandBuffer c, Material m, RenderTexture src, RenderTexture dst) { c.SetGlobalTexture("_XSrc", src); Full(c, m, dst, PDown); }   // _XSrc is never set on the material, so the global counts
    /// <summary>Normals and distance (nd) and the ids, distance and height (x) from this eye, glass left out, as Blender's passes are.
    /// Geometry first; then the moon's halo and the flakes, which write ids only and no depth. hide: layers left out (camera C: Santa).</summary>
    void Outlines(CommandBuffer c, Eye e, double tm, int hide)
    {
        var cam = e.cam;
        c.SetGlobalMatrix("_XVP", GL.GetGPUProjectionMatrix(cam.projectionMatrix, true) * cam.worldToCameraMatrix); c.SetGlobalVector("_XEye", cam.transform.position); c.SetGlobalMatrix("_XToBlender", toBlender); c.SetGlobalFloat("_XFace", face); c.SetGlobalFloat("_XFloorY", floorY);
        Scan(tm);
        { var b2u = toBlender.transpose; Vector3 a = world.position + b2u.MultiplyVector(snowMin), b = world.position + b2u.MultiplyVector(snowMax); c.SetGlobalVector("_XSnowMin", Vector3.Min(a, b)); c.SetGlobalVector("_XSnowMax", Vector3.Max(a, b)); }   // the box for the flakes
        if (msIds) { c.SetRenderTarget(e.toIds, e.nd.depthBuffer); c.ClearRenderTarget(true, true, Color.clear); Each(c, 0, 1, animate ? 2 : -1, hide); }   // no snow while the animation is off
        else
        {
            c.SetRenderTarget(e.nd); c.ClearRenderTarget(true, true, Color.clear); Each(c, 0, -1, -1, hide);
            c.SetRenderTarget(e.x); c.ClearRenderTarget(true, true, Color.clear); Each(c, 3, 4, animate ? 5 : -1, hide);
        }
    }
    /// <summary>The draws in Kinds order (geometry, halo, flakes) with XmasNormals' passes for them (-1: not drawn). MeshRenderers by DrawMesh (per-bulb phases);
    /// skinned meshes, particle systems and other renderers by DrawRenderer with the global _XId (their own skinning / particles, no phases). hide: a layer mask left out.</summary>
    void Each(CommandBuffer c, int pGeometry, int pHalo, int pFlake, int hide)
    {
        foreach (int kind in Kinds)
        {
            int pass = kind == 0 ? pGeometry : kind == 2 ? pHalo : pFlake; if (pass < 0) continue;
            foreach (var d in items)
            {
                if (d.kind != kind || !d.r || !d.r.enabled || !d.r.gameObject.activeInHierarchy) continue;
                if (hide != 0 && ((1 << d.r.gameObject.layer) & hide) != 0) continue;
                if (d.mesh) { mpb.SetFloat("_XId", d.id); c.DrawMesh(d.mesh, d.r.localToWorldMatrix, nmat, d.sub, pass, mpb); }   // the block is copied when recorded
                else { c.SetGlobalFloat("_XId", d.id); c.DrawRenderer(d.r, nmat, d.sub, pass); }                                   // the shader's _XId is a plain uniform: the global counts
            }
        }
    }
    /// <summary>The id pass's draws, made again only when the renderers under world change (looked at every 2 s; inactive ones are kept and skipped per frame).
    /// Call Rescan() after swapping materials at run time.</summary>
    void Scan(double tm)
    {
        if (tm < nextScan) return; nextScan = tm + 2;
        if (!outsideChecked) { outsideChecked = true; Outside(); }
        world.GetComponentsInChildren(true, scan);
        bool same = scan.Count == scanned.Count; for (int i = 0; same && i < scan.Count; i++) same = scan[i] == scanned[i];
        if (same) return;
        scanned.Clear(); scanned.AddRange(scan); items.Clear();
        foreach (var r in scan)
        {
            var mesh = r is MeshRenderer && r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null; if (r is MeshRenderer && !mesh) continue;
            var m = r.sharedMaterials; int n = mesh ? Mathf.Min(m.Length, mesh.subMeshCount) : m.Length;
            for (int i = 0; i < n; i++)
            {
                if (!m[i]) continue; string name = m[i].name;
                if (glass.Any(name.Contains)) continue;
                int kind = halo.Any(name.Contains) ? 2 : flakes.Any(name.Contains) ? 1 : 0;
                int id = kind == 2 ? 14 : kind == 1 ? (ids.TryGetValue(name.Replace(" (Instance)", ""), out int v) ? v : 18) : IdOf(name);   // flakes: falling snow (18: XmasAscii draws a snow letter in their cell) unless the table says otherwise
                if (kind == 0 && name.Replace(" (Instance)", "") == nose) id = 19; else if (kind == 0 && id != 3 && System.Array.IndexOf(skaters, r.name) >= 0) id = 20;   // run-time ids (live only)
                items.Add(new Item { r = r, mesh = mesh && kind == 0 ? Phased(mesh, m, r.name) : mesh, sub = i, kind = kind, id = id });
            }
        }
    }
    public void Rescan() { scanned.Clear(); nextScan = double.MinValue; }
    /// <summary>Once per enable: renderers the eye sees that are not under world draw no ids (sky, no fog, no outlines there).</summary>
    void Outside()
    {
        var planes = GeometryUtility.CalculateFrustumPlanes(eye.projectionMatrix * eye.worldToCameraMatrix);
        var o = FindObjectsByType<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy && !r.transform.IsChildOf(world) && (eye.cullingMask & (1 << r.gameObject.layer)) != 0
                                                                            && GeometryUtility.TestPlanesAABB(planes, r.bounds)).Select(r => r.name).ToArray();
        if (o.Length > 0) Debug.LogWarning($"XmasView: the eye sees {o.Length} renderers outside {world.name}, which get no look ids (sky): {string.Join(", ", o.Take(12))}. Put them under {world.name}");
    }
    /// <summary>A copy of a mesh with lights (ids 1, 15) whose TEXCOORD2.x holds a phase per bulb, only for the id pass: the garland's chase or the firs' phases from the first UV (see chase),
    /// otherwise islands of welded vertices, phase = pcg(island centre) / 2^32.</summary>
    Mesh Phased(Mesh m, Material[] mats, string owner)
    {
        if (phased.TryGetValue(m, out var p)) return p ? p : m;
        var subs = new List<int>(); for (int i = 0; i < Mathf.Min(mats.Length, m.subMeshCount); i++) if (mats[i] && IdOf(mats[i].name) is 1 or 15) subs.Add(i);
        p = null;
        if (subs.Count > 0 && !m.isReadable) Debug.LogWarning($"XmasView: mesh '{m.name}' is not readable (glTFast import setting): its bulbs twinkle in step");
        else if (subs.Count > 0)
        {
            var v = m.vertices; int nv = v.Length; var root = new int[nv]; var used = new bool[nv]; var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < nv; i++) { var q = Vector3Int.RoundToInt(v[i] * 1e4f); if (!weld.TryGetValue(q, out int w0)) weld[q] = w0 = i; root[i] = w0; }   // welded vertices start in one set
            int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
            void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) root[a] = b; }
            foreach (int s in subs) { var t = m.GetTriangles(s); foreach (int i in t) used[i] = true; for (int i = 0; i + 2 < t.Length; i += 3) { Join(t[i], t[i + 1]); Join(t[i], t[i + 2]); } }
            var sum = new Dictionary<int, Vector4>();
            for (int i = 0; i < nv; i++) if (used[i]) { int r0 = Find(i); sum.TryGetValue(r0, out var s4); sum[r0] = s4 + new Vector4(v[i].x, v[i].y, v[i].z, 1); }
            var ph = new Vector2[nv]; var uv0 = m.uv; bool byUv = uv0.Length == nv && (chase.Length > 0 && owner.Contains(chase) || owner.EndsWith("彩灯")); float k = owner.Contains(chase) && chase.Length > 0 ? -chaseWaves : 1;
            float flag = !byUv ? 0 : owner.Contains(chase) && chase.Length > 0 ? 2 : 1;   // y: 0 steady, 1 a fir bulb, 2 the garland (only these twinkle)
            if (byUv) for (int i = 0; i < nv; i++) { float x = uv0[i].x * k; ph[i] = new Vector2(x - Mathf.Floor(x), flag); }
            else for (int i = 0; i < nv; i++) if (used[i]) { var s4 = sum[Find(i)]; var q = Vector3Int.RoundToInt(new Vector3(s4.x, s4.y, s4.z) / s4.w * 1000); ph[i] = new Vector2(Pcg((uint)q.x ^ Pcg((uint)q.y ^ Pcg((uint)q.z))) / 4294967296f, 0); }
            p = Instantiate(m); p.name = m.name + " phases"; p.hideFlags = HideFlags.DontSave; p.uv3 = ph;
        }
        phased[m] = p; return p ? p : m;
    }
    static uint Pcg(uint u) { uint s = u * 747796405u + 2891336453u; uint w = ((s >> (int)((s >> 28) + 4)) ^ s) * 277803737u; return (w >> 22) ^ w; }
    /// <summary>The look's render targets by name (rows bottom-first when read back), for XmasSetup's dumps and probes.</summary>
    public (string name, RenderTexture rt)[] Targets()
    {
        var l = new List<(string, RenderTexture)>();
        void Add(Eye e, string p)   // the side's names start with "side."
        {
            if (e == null) return;
            l.Add((p + "mapX", e.mapX)); l.Add((p + "cells", e.cells)); l.Add((p + "cells2", e.cells2)); l.Add((p + "cells3", e.cells3)); l.Add((p + "field", e.field));
            for (int k = 0; k < 8; k++) { l.Add((p + "D" + (k + 1), e.D[k])); if (k < 6) { l.Add((p + "A" + (k + 1), e.A[k])); l.Add((p + "W" + (k + 1), e.Wm[k])); } }
        }
        Add(main, ""); Add(side, "side.");
        return l.ToArray();
    }
}
