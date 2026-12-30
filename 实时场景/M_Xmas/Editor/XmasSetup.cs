using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>The music box test (Assets/Xmas3D/Xmas.unity): builds the scene from scene.glb and the Blender data, saves frames to compare with Blender's / look_u's, measures a frame.</summary>
public static class XmasSetup
{
    const string Root = "Assets/Xmas3D/", Data = Root + "Data~/";
    [System.Serializable] class Setup { public LightInfo[] lights; public float[] key, world; public Cam camera; }
    [System.Serializable] class LightInfo { public string node, type; public float[] color; public float intensity, range, reach; public bool shadow; }   // reach, shadow: from the blend (lut.py)
    [System.Serializable] class Cam { public float[] matrix; }
    [System.Serializable] class SideCam { public float lens_mm, sensor_width_mm = 36, shift_x, shift_y; public int[] resolution; public SideGrid grid; public SideFrame framing; public SideViewInfo view; }   // Data~/side_camera.json (camera_C.json); matrix_world by a regex
    [System.Serializable] class SideGrid { public int cols = 60, rows = 106, y0 = 6; }
    [System.Serializable] class SideFrame { public float[] tree_px_in_frame, star_px_480x1920; }
    [System.Serializable] class SideViewInfo { public float dist_to_tree_axis_m = 73; }
    [System.Serializable] class SnowRows { public SnowRow[] rows; }   // Data~/side_snow.json (C_盒内雪.json)
    [System.Serializable] class SnowRow { public float path_m; }
    public static float PointScale = 1, SunScale = 1;   // on top of glTF's candela and lux turned back into Blender's watts (/ 683 / pi)
    static readonly string[] Gold = { "球金", "丝带" };   // the look splits these off 金铜 (4) as gold accents (16)

    [MenuItem("圣诞/搭建测试场景")] static void BuildMenu() => UnityEngine.Debug.Log(Build());
    [MenuItem("圣诞/对照帧（check，和 look_u 比）")] static void CheckMenu() => UnityEngine.Debug.Log(CheckShot());
    [MenuItem("圣诞/副屏帧（camera C）")] static void SideMenu() => UnityEngine.Debug.Log(ShotSide(Path.GetFullPath(Root + "Check~/side.png")));
    public static string Build()
    {
        var s = JsonUtility.FromJson<Setup>(File.ReadAllText(Data + "setup.json")); var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Model/scene.glb"); if (!model) return "scene.glb is not imported (glTFast?)";
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var world = (GameObject)PrefabUtility.InstantiatePrefab(model); world.name = "音乐盒";
        // glTF is y up, right-handed; Unity mirrors one axis: which one, from a node whose place is known
        var key = world.GetComponentsInChildren<Transform>().First(t => t.name == "发条钥匙").position; var k = new Vector3(s.key[0], s.key[1], s.key[2]);
        bool flipX = (key - new Vector3(-k.x, k.y, k.z)).magnitude < (key - new Vector3(k.x, k.y, -k.z)).magnitude; float miss = Mathf.Min((key - new Vector3(-k.x, k.y, k.z)).magnitude, (key - new Vector3(k.x, k.y, -k.z)).magnitude);
        Vector3 Unity(Vector3 b) => flipX ? new Vector3(-b.x, b.z, -b.y) : new Vector3(b.x, b.z, b.y);   // Blender (z up) -> glTF (x, z, -y) -> Unity
        var m = s.camera.matrix; Vector3 Col(int c) => new(m[c], m[4 + c], m[8 + c]);
        var eye = new GameObject("眼睛").AddComponent<Camera>(); eye.enabled = false; eye.transform.SetPositionAndRotation(Unity(Col(3)), Quaternion.LookRotation(Unity(-Col(2)), Unity(Col(1))));
        // the world of the Blender file (#0A1428 taken as (x/255)^2.2, strength .2), seen behind and lighting everything a little
        var skyC = new Color(s.world[0], s.world[1], s.world[2], 1);
        eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = skyC.gamma; eye.allowHDR = true; eye.allowMSAA = true;
        var ad = eye.GetUniversalAdditionalCameraData(); ad.renderPostProcessing = false; ad.antialiasing = AntialiasingMode.None; ad.renderShadows = true;
        // the side screen's camera C: a copy of the eye placed from camera_C.json's matrix_world as the eye is (JsonUtility skips the nested matrix; a regex reads it)
        Camera side = null; SideCam sc = null; string sj = Data + "side_camera.json";
        if (File.Exists(sj))
        {
            string j = File.ReadAllText(sj); sc = JsonUtility.FromJson<SideCam>(j);
            var mw = Regex.Matches(Regex.Match(j, @"""matrix_world""\s*:\s*\[(.*?\])\s*\]", RegexOptions.Singleline).Groups[1].Value, @"-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?").Cast<Match>().Select(x => float.Parse(x.Value, CultureInfo.InvariantCulture)).ToArray();
            if (mw.Length == 16)
            {
                Vector3 SC(int c) => new(mw[c], mw[4 + c], mw[8 + c]);   // a column of the row-major 4 x 4
                side = Object.Instantiate(eye); side.name = "副屏眼睛"; side.enabled = false; side.targetTexture = null; side.cullingMask = ~(1 << XmasView.SideHideLayer);
                side.transform.SetPositionAndRotation(Unity(SC(3)), Quaternion.LookRotation(Unity(-SC(2)), Unity(SC(1))));
            }
            else UnityEngine.Debug.LogWarning("XmasSetup: side_camera.json has no 4 x 4 matrix_world");
        }
        else UnityEngine.Debug.LogWarning("XmasSetup: no " + sj + ": the side page keeps the crop of the cooler");
        RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = skyC.gamma; RenderSettings.fog = false;
        var cube = new Cubemap(4, TextureFormat.RGBAHalf, false); foreach (CubemapFace f in System.Enum.GetValues(typeof(CubemapFace))) if (f != CubemapFace.Unknown) for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) cube.SetPixel(f, x, y, skyC);
        cube.Apply(); Save(cube, Root + "Sky.asset"); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = cube;
        int lit = Lights(world, s); var (iceY, halo) = Materials(world); string ssao = NoSsao();
        var mirror = new GameObject("倒影相机").AddComponent<Camera>(); mirror.enabled = false; mirror.clearFlags = CameraClearFlags.SolidColor; mirror.backgroundColor = skyC.gamma; mirror.allowHDR = true; mirror.allowMSAA = false;  mirror.cullingMask = ~(1 << Ice);
        var md = mirror.GetUniversalAdditionalCameraData(); md.renderPostProcessing = false; md.antialiasing = AntialiasingMode.None; md.renderShadows = false;
        var v = new GameObject("字符画").AddComponent<XmasView>(); v.enabled = false; v.eye = eye; v.world = world.transform; v.mirror = mirror; v.iceY = iceY; v.ascii = Shader.Find("Xmas3D/Ascii"); v.normals = Shader.Find("Xmas3D/Normals"); v.glyphAdd = Shader.Find("Xmas3D/GlyphAdd");
        var b = Matrix4x4.zero; if (flipX) { b.m00 = -1; b.m12 = -1; b.m21 = 1; } else { b.m00 = 1; b.m12 = 1; b.m21 = 1; } b.m33 = 1; v.toBlender = b;   // Unity directions -> Blender's
        v.floorY = world.transform.position.y;   // Blender z = Unity y, from the glTF root (at the origin: 0)
        // the tower's star for the sway (option A; stands still while starSway.x = 0): the renderer with nothing but the material 星 (node 星; 一品红, 墙饰, 小圣诞树 carry 星 among others), the highest one
        var starR = world.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterials.Length > 0 && r.sharedMaterials.All(x => x && x.name == "星"))
                         .OrderByDescending(r => r.name == "星").ThenByDescending(r => r.bounds.max.y).FirstOrDefault();
        v.star = starR ? starR.transform : null; if (!starR) UnityEngine.Debug.LogWarning("XmasSetup: no renderer with only the material 星: the star cannot sway");
        string snowR = Snow(world, Unity); v.sky = cube;
        // camera C's data baked into the view (nothing of it is read at run time)
        v.sideEye = side;
        if (sc != null)
        {
            v.sideLens = sc.lens_mm; v.sideSensor = sc.sensor_width_mm; v.sideShift = new Vector2(sc.shift_x, sc.shift_y);
            if (sc.resolution?.Length == 2) v.sideSize = new Vector2Int(sc.resolution[0], sc.resolution[1]);
            if (sc.grid != null) v.sideGrid = new Vector3Int(sc.grid.cols, sc.grid.rows, sc.grid.y0);
            if (sc.framing?.tree_px_in_frame?.Length == 4) v.sideSkyLine = sc.framing.tree_px_in_frame[1];
            if (sc.framing?.star_px_480x1920?.Length == 4) { var b4 = sc.framing.star_px_480x1920; v.sideStarBox = new Vector4(b4[0], b4[1], b4[2], b4[3]); }
            if (sc.view != null) v.sideDist = sc.view.dist_to_tree_axis_m;
        }
        if (File.Exists(Data + "side_snow.json")) v.sidePath = JsonUtility.FromJson<SnowRows>(File.ReadAllText(Data + "side_snow.json")).rows?.Select(r => r.path_m).ToArray() ?? new float[0];
        var santaT = world.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "圣诞老人");   // layer 31: camera C and its id pass leave Santa out (the eye and the mirror keep him)
        if (santaT) { foreach (var t in santaT.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = XmasView.SideHideLayer; }
        else UnityEngine.Debug.LogWarning("XmasSetup: no 圣诞老人: camera C would show Santa");
        var mo = v.gameObject.AddComponent<XmasMotion>(); mo.view = v;   // skaters, Santa, fire, key and cylinder (play mode only)
        string table = Table(v, world); v.enabled = true;
        // the same set as one prefab for 辉叶's live page (XmasPage), with the data a live frame needs in Resources (a player has no Data~)
        var box = new GameObject("圣诞音乐盒"); foreach (var t in new[] { world.transform, eye.transform, mirror.transform, v.transform }) t.SetParent(box.transform, true);
        if (side) side.transform.SetParent(box.transform, true);
        string res = Root + "Resources/"; Directory.CreateDirectory(res + "XmasData"); int nd = 0;
        foreach (var f in new[] { "uv.bytes", "screen.json", "look.bytes", "glyphs.png", "glyphs_blur.bytes", "grain256.bytes", "mist_noise.bytes", "classes.json", "motion.json" })
            if (File.Exists(Data + f)) { File.Copy(Data + f, "Assets/Xmas3D/Resources/" + XmasView.ResName(f) + ".bytes", true); nd++; } else UnityEngine.Debug.LogWarning("XmasSetup: no " + Data + f);
        AssetDatabase.Refresh(); PrefabUtility.SaveAsPrefabAssetAndConnect(box, res + "XmasBox.prefab", InteractionMode.AutomatedAction);
        EditorSceneManager.SaveScene(scene, Root + "Xmas.unity");
        string st = starR ? $"star={starR.name} (y {starR.bounds.min.y:F2}..{starR.bounds.max.y:F2})" : "star=none";
        return $"prefab {Root}Resources/XmasBox.prefab + {nd} data files; flipX={flipX} (key off by {miss:F4}) lights={lit} eye={eye.transform.position} looks {eye.transform.forward} meshes={world.GetComponentsInChildren<MeshRenderer>().Length} side={(side ? "C" : "none")} ice at y={iceY:F3} halo={halo} {st} {snowR} {ssao}; {table}";
    }
    /// <summary>Snow inside the box only: Blender X -6.30..2.87, Y 6.03..15.20, from the box top (z 7.14) down; the ground and the tower hide what falls behind or below them.
    /// A particle system under world with the material 落雪 (Xmas3D/Flake: nothing in the colour picture), which XmasView draws into the ids only (18: XmasAscii puts a snow letter * + . in the flake's cell).
    /// Small flakes (3..5 screen pixels) so that one flake lights one cell; each flake's colour.r is its random, which picks its letter. Density and speed: first guesses, to tune by eye on the cooler.</summary>
    static string Snow(GameObject world, System.Func<Vector3, Vector3> unity)
    {
        var go = new GameObject("落雪"); go.transform.SetParent(world.transform, false);
        const float x0 = -6.30f, x1 = 2.87f, y0 = 6.03f, y1 = 15.20f, top = 7.14f, inset = .25f, fall = .28f;   // m, m/s (.28: about 2 rows a second at the box's front); XmasView clips flakes to the box
        go.transform.position = unity(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, top - inset));
        var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float life = 1.2f * (top - inset) / fall;   // a margin: XmasView's clip and the depth hide what reaches the floor
        var main = ps.main; main.duration = life; main.loop = true; main.prewarm = true; main.startLifetime = life; main.startSpeed = 0; main.gravityModifier = 0;   // duration = lifetime: the prewarm fills the whole box
        main.startSize = new ParticleSystem.MinMaxCurve(.02f, .032f); main.startColor = new ParticleSystem.MinMaxGradient(new Color(0, 0, 0, 1), new Color(1, 1, 1, 1));   // r: uniform 0..1 per flake (the renderer passes it on unconverted, below)
        main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 800; main.scalingMode = ParticleSystemScalingMode.Shape; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var em = ps.emission; em.enabled = false; main.prewarm = false; main.maxParticles = 1500;   // XmasMotion emits the flakes (evenly over the screen's columns) in play mode
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(x1 - x0 - 2 * inset, .01f, y1 - y0 - 2 * inset);   // Blender x, y -> Unity x, z (signs do not matter for a box)
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = 0; vel.y = -fall; vel.z = 0;
        var nz = ps.noise; nz.enabled = true; nz.separateAxes = true; nz.strengthX = .05f; nz.strengthY = 0; nz.strengthZ = .05f; nz.frequency = .25f; nz.scrollSpeed = .1f;   // a slow sideways drift, the fall speed steady
        var mat = new Material(Shader.Find("Xmas3D/Flake")) { name = "落雪" }; Save(mat, Root + "落雪.mat")   /* the asset takes its file name as its name: XmasView knows flakes by 落雪 */;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.applyActiveColorSpace = false;   // colour.r stays uniform (a linear project would square it)
        ps.Play(); return $"snow={main.maxParticles} max, {em.rateOverTime.constant}/s, {main.startLifetime.constant:F1} s";
    }
    const int Ice = 4;   // the built-in layer "Water": the ice, left out of its own mirror image
    static void Save(Object o, string path) { AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(o, path); }
    /// <summary>The ice gets the mirror shader (and the layer the mirror leaves out), the halo its own blend; returns the ice's top and how many halos.</summary>
    static (float, int) Materials(GameObject world)
    {
        var ice = new Material(Shader.Find("Xmas3D/Ice")); Save(ice, Root + "Ice.mat"); Material halo = null; float y = float.NegativeInfinity; int h = 0;
        foreach (var r in world.GetComponentsInChildren<MeshRenderer>())
        {
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (!m[i]) continue;
                if (m[i].name == "冰面") { m[i] = ice; r.gameObject.layer = Ice; y = Mathf.Max(y, r.bounds.max.y); }   // the ice itself (not 冰面高光 / 冰面暗带)
                else if (m[i].name.StartsWith("冰面")) r.gameObject.layer = Ice;   // the stand-ins lying on the ice (its highlight, its dark band): their own material, left out of the mirror
                else if (m[i].name.Contains("月晕"))
                {
                    if (!halo) { var tex = m[i].HasTexture("emissiveTexture") ? m[i].GetTexture("emissiveTexture") : null; /* the glow itself; glTF's baseColorTexture of it is white with the halo in alpha */ halo = new Material(Shader.Find("Xmas3D/Halo")); halo.SetTexture("_MainTex", tex); Save(halo, Root + "Halo.mat"); }
                    m[i] = halo; h++;
                }
            }
            r.sharedMaterials = m;
        }
        return (y, h);
    }
    /// <summary>Material name -> look id onto the view: the model's 材质→类别 (Data~/材质分类.json) with 球金/丝带 -> 16,
    /// completed by Data~/classes.json (the same table as exported for the look, with the alias Ice -> 9). Reports the scene's materials that have no id.</summary>
    public static string Table(XmasView v, GameObject world)
    {
        var t = new Dictionary<string, int>(); string src = "none";
        if (File.Exists(Data + "材质分类.json")) { foreach (var kv in XmasView.JsonMap(File.ReadAllText(Data + "材质分类.json"), "材质→类别")) t[kv.Key] = kv.Value; src = $"{t.Count} from 材质分类.json"; }
        foreach (var g in Gold) if (t.ContainsKey(g)) t[g] = 16;
        if (File.Exists(Data + "classes.json"))
        {
            string j = File.ReadAllText(Data + "classes.json"); var more = new List<string>();
            foreach (var kv in XmasView.JsonMap(j, "material_to_id").Concat(XmasView.JsonMap(j, "runtime_aliases"))) if (!t.ContainsKey(kv.Key)) { t[kv.Key] = kv.Value; more.Add(kv.Key); }
            src += $" + {more.Count} from classes.json" + (more.Count > 0 ? $" ({string.Join(" ", more)})" : "");   // today: 73 + 1 (Ice, the ice's own material)
        }
        v.idNames = t.Keys.ToArray(); v.idValues = t.Values.ToArray();
        var skip = XmasView.NoOutline;   // glass (not drawn) and the halo (its own ids)
        var used = world.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Where(x => x).Select(x => x.name).Distinct().ToArray();
        var missing = used.Where(n => !t.ContainsKey(n) && !skip.Any(n.Contains) && !v.flakes.Any(n.Contains)).ToArray();
        foreach (var n in missing) UnityEngine.Debug.LogWarning($"XmasSetup: material '{n}' has no look id: add it to 材质分类.json / classes.json (now drawn as 13)");
        string r0 = $"ids for {t.Count} materials ({src})" + (missing.Length > 0 ? $"; no id: {string.Join(" ", missing)}" : "");
        if (!used.Contains("室内灯泡")) r0 += "; no material 室内灯泡: re-import scene.glb, else the indoor bulbs stay mint";
        return r0;
    }
    /// <summary>The project's URP renderer has screen-space ambient occlusion on; EEVEE has nothing like it, and no other page of 辉叶 draws 3D, so it goes off in the asset.</summary>
    public static string NoSsao()
    {
        var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!rp) return "no URP asset";
        var list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(rp) as ScriptableRendererData[]; string r = "";
        foreach (var d in list ?? new ScriptableRendererData[0]) if (d) foreach (var f in d.rendererFeatures) if (f && f.GetType().Name == "ScreenSpaceAmbientOcclusion" && f.isActive) { f.SetActive(false); EditorUtility.SetDirty(f); EditorUtility.SetDirty(d); r += d.name + " "; }
        AssetDatabase.SaveAssets(); return r == "" ? "SSAO already off" : "SSAO off in " + r;
    }
    /// <summary>Intensity, colour and reach from glTF; glTF keeps Blender's watts as candela (W * 683 / 4 pi) and lux (W/m2 * 683).</summary>
    public static int Lights(GameObject world, object setup = null)
    {
        var s = setup as Setup ?? JsonUtility.FromJson<Setup>(File.ReadAllText(Data + "setup.json")); int n = 0;
        foreach (var l in world.GetComponentsInChildren<Light>(true))
        {
            var i = s.lights.FirstOrDefault(x => x.node == l.name || (l.transform.parent && x.node == l.transform.parent.name)); if (i == null) continue; n++; bool sun = i.type == "directional";
            l.useColorTemperature = false; l.color = new Color(i.color[0], i.color[1], i.color[2]).gamma; l.intensity = i.intensity / (683 * Mathf.PI) * (sun ? SunScale : PointScale);
            if (!sun) l.range = i.reach; l.shadows = !i.shadow ? LightShadows.None : sun ? LightShadows.Soft : l.name.StartsWith("吊灯") ? LightShadows.Hard : LightShadows.None;   // GPU: of the point lights only the hanging lamps keep (hard) shadows: six soft cube shadows cost ~5 ms a frame; the lamps' shadows keep the floors dark between rooms   // EEVEE's reach (custom distance, or where the light falls under the threshold) ends with the same window as URP's
        }
        return n;
    }
    static XmasView View() => Object.FindAnyObjectByType<XmasView>();
    /// <summary>One frame to a PNG. check: Blender's pictures and passes instead of the camera. show: 0 letters, 1 the 3D picture, 2 normals, 3 distance,
    /// 4 look ids, 5 fog, 6 height/distance, 7 glow. animate: the live animation runs (off: the identity, comparable frames).</summary>
    public static string Shot(string file, bool check, int show = 0, float face = 0, bool animate = false)
    {
        var v = View(); if (!v) return "no XmasView: open " + Root + "Xmas.unity"; if (face != 0) v.face = face; bool oldAnim = v.animate;
        v.enabled = false; v.check = check; v.show = show; v.animate = animate; v.enabled = true; bool old = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        var mo = Object.FindAnyObjectByType<XmasMotion>(); bool hold = mo && mo.enabled && !animate; if (hold) mo.enabled = false;   // in play mode: everything at rest for this frame
        try { v.Draw(); } finally { ShaderUtil.allowAsyncCompilation = old; v.animate = oldAnim; if (hold) mo.enabled = true; }   // drawn at once, not skipped while compiling
        var t = new Texture2D(2240, 1080, TextureFormat.RGB24, false, true); RenderTexture.active = v.Screen; t.ReadPixels(new Rect(0, 0, 2240, 1080), 0, 0); RenderTexture.active = null;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))); File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t); return file;
    }
    /// <summary>One side frame (camera C, 480 x 1920) to a PNG, as Shot: wantMain off, wantSide on, every frame. A side that is already running is kept
    /// (play mode with wantSide on: its sky snow shows); otherwise its targets are freed afterwards.</summary>
    public static string ShotSide(string file, bool animate = false)
    {
        var v = View(); if (!v) return "no XmasView: open " + Root + "Xmas.unity"; bool oldAnim = v.animate, oldMain = v.wantMain, oldSide = v.wantSide; int oldRate = v.sideRate; float oldFps = v.maxFps;
        if (!v.isActiveAndEnabled || v.check || !v.Screen) { v.enabled = false; v.check = false; v.enabled = true; }   // made again only when needed: a restart would drop the running side and its sky snow
        v.show = 0; v.animate = animate; bool old = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        var mo = Object.FindAnyObjectByType<XmasMotion>(); bool hold = mo && mo.enabled && !animate; if (hold) mo.enabled = false;   // in play mode: everything at rest for this frame
        v.wantMain = false; v.wantSide = true; v.sideRate = 0; v.maxFps = 0;   // maxFps 0: not skipped by the frame cap in play mode
        string r;
        try
        {
            v.Draw(); var rt = v.SideScreen;
            if (!rt) r = "no side frame: no camera C (run 圣诞/搭建测试场景)";
            else
            {
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false, true); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = null;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))); File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t); r = file;
            }
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = old; v.animate = oldAnim; v.wantMain = oldMain; v.wantSide = oldSide; v.sideRate = oldRate; v.maxFps = oldFps;
            if (!oldSide) v.FreeSide();
            if (hold) mo.enabled = true;
        }
        return r;
    }
    /// <summary>The parity test: the check frame (compare with the reference picture) and the look's render targets as raw files
    /// (name.WxH.FORMAT.bytes, GPU memory order) for the per-pass comparison with look_u_state.npz / look_u_rts.npz.</summary>
    public static string CheckShot(string dir = null)
    {
        dir ??= Path.GetFullPath(Root + "Check~"); Directory.CreateDirectory(dir);
        string png = Shot(Path.Combine(dir, "check.png"), true); if (!png.EndsWith(".png")) return png;
        string r = Dump(dir); var v = View(); v.enabled = false; v.check = false; v.show = 0; v.enabled = true;
        return $"{png}; {r}; compare: python -I -X utf8 compare_check.py \"{png}\" \"{dir}\"";
    }
    /// <summary>The look's render targets as they are now (after a Draw), one raw file each.</summary>
    public static string Dump(string dir)
    {
        var v = View(); int n = 0;
        foreach (var (name, rt) in v.Targets())
        {
            if (!rt) continue; var q = AsyncGPUReadback.Request(rt, 0); q.WaitForCompletion(); if (q.hasError) { UnityEngine.Debug.LogWarning("XmasSetup: no read-back of " + name); continue; }
            File.WriteAllBytes(Path.Combine(dir, $"{name}.{rt.width}x{rt.height}.{rt.format}.bytes"), q.GetData<byte>().ToArray()); n++;
        }
        return $"{n} targets in {dir}";
    }
    /// <summary>Look id, height (m, Blender z) and distance (m) of a screen pixel (x, y from the top left) in the live picture, animation off: the lake must read 0.14, the star's top about 5.5.
    /// (Show 6 writes the bare id; a light's phase is in mapX.r of a show 0 frame.)</summary>
    public static string Probe(int x, int y)
    {
        var v = View(); if (!v) return "no XmasView"; int oldShow = v.show; bool oldAnim = v.animate; v.show = 6; v.animate = false; bool old = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        var mo = Object.FindAnyObjectByType<XmasMotion>(); bool hold = mo && mo.enabled; if (hold) mo.enabled = false;
        try { v.Draw(); } finally { ShaderUtil.allowAsyncCompilation = old; v.show = oldShow; v.animate = oldAnim; if (hold) mo.enabled = true; }
        var rt = v.Targets().First(e => e.name == "mapX").rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBAHalf, false, true);
        RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = null; var c = t.GetPixel(x, rt.height - 1 - y); Object.DestroyImmediate(t);
        return $"pixel ({x}, {y}): id {Mathf.RoundToInt(c.r)}, height {c.g:F3} m, distance {(c.b > 0 ? 60 + c.b : 0):F2} m";
    }
    /// <summary>What a frame costs: the whole of it, and the letters alone (Blender's pictures in, no camera).</summary>
    public static string Cost(int frames = 120)
    {
        var v = View(); var t = new Texture2D(1, 1, TextureFormat.RGB24, false, true); string r = ""; bool old = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
        float oldFps = v.maxFps;
        v.maxFps = 0;   // in play mode the frame cap would skip most of the draws timed here
        foreach (var check in new[] { false, true })
        {
            v.enabled = false; v.check = check; v.show = 0; v.enabled = true;
            void Wait() { RenderTexture.active = v.Screen; t.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }
            for (int i = 0; i < 10; i++) v.Draw(); Wait(); var w = Stopwatch.StartNew(); for (int i = 0; i < frames; i++) v.Draw(); Wait();
            r += (check ? "letters only " : "whole frame ") + (w.Elapsed.TotalMilliseconds / frames).ToString("F2") + " ms; ";
        }
        // camera C: the side alone, and both eyes (the side every frame)
        bool oldMain = v.wantMain, oldSide = v.wantSide; int oldRate = v.sideRate;
        foreach (var (wm, label) in new[] { (false, "side only "), (true, "both ") })
        {
            v.enabled = false; v.check = false; v.show = 0; v.enabled = true; v.wantMain = wm; v.wantSide = true; v.sideRate = 0;
            void WaitSide() { RenderTexture.active = v.SideScreen ? v.SideScreen : v.Screen; t.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }
            for (int i = 0; i < 10; i++) v.Draw(); WaitSide(); var w = Stopwatch.StartNew(); for (int i = 0; i < frames; i++) v.Draw(); WaitSide();
            r += label + (v.SideScreen ? (w.Elapsed.TotalMilliseconds / frames).ToString("F2") + " ms; " : "(no camera C); ");
        }
        v.wantMain = oldMain; v.wantSide = oldSide; v.sideRate = oldRate; v.FreeSide();
        v.maxFps = oldFps;
        v.enabled = false; v.check = false; v.enabled = true; Object.DestroyImmediate(t); ShaderUtil.allowAsyncCompilation = old; return r;
    }
}
