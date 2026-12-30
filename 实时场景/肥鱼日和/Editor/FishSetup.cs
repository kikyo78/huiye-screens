using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using DaFeiYu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// <summary>从 Data~ 搭世界、存 Resources/FishBox.prefab（Build）。出图、实测、量开销是测试台专用的，在 Assets/BenchOnly（搬进辉叶时不带）；批处理入口 FishSetup.Run 也在那边。</summary>
public static partial class FishSetup
{
    const string Root = "Assets/DaFeiYu3D/", Data = Root + "Data~/", Mats = Root + "WhiteBox/", ScenePath = Root + "Bench.unity", HerPrefab = Root + "Character/Prefabs/DaFeiYu.prefab";

    // ---------------- json ----------------
    [Serializable] class DV { public Sim similarity; public Scr screen; public EyeJ eye; public Shd shadow; public ViewJ view; }
    [Serializable] class Sim { public float scale_bu_per_mm; public float[] fold_at; }
    [Serializable] class Scr { public float MW_mm, MH_mm; public float[] to_root_rowmajor; }
    [Serializable] class EyeJ { public float[] pos, forward, up; public float lens_mm, sensor_mm, shift_x, shift_y, near, far; public int[] resolution; }
    [Serializable] class Shd { public float distance; }
    [Serializable] class ViewJ { public float yaw_max, pitch_min, pitch_max, drift_px, drift_deg, drift_hours; public float[] drift_sign; }
    [Serializable] class Elem { public string name, kind, mat; public float[] pos, rot, size, uv; }
    [Serializable] class PropJ { public string name, fbx, mat; public float[] pos, scale; public float yaw; public string[] hide; public bool flip, a2_laptop, off; public JointJ[] joints; }
    [Serializable] class JointJ { public string node; public float[] rot; }
    [Serializable] class HallLightJ { public string name; public float[] pos, color; public float range, power; }
    [Serializable] class HerJ { public string name, fbx, pose; public float pose_time; public float[] pos; public float yaw, inner_yaw; }
    [Serializable] class KLights { public float[] LED, LCD; }
    [Serializable] class KCam { public float[] pos; public float ortho_half_height, near, far; }
    [Serializable] class ArchJ { public float centre_z, clear_width, clear_height, springline, frame_width, frame_proud; }
    [Serializable] class WinJ { public float x0, x1, sill, top; }
    [Serializable] class Anchor { public string name; public float[] pos; }
    [Serializable] class SunWinJ { public float plane, wall, u0, v0, veil, veil_light; public float[] cell, glass_u, glass_v, sash; public int cols, rows; }
    static FishLight.Window Win(SunWinJ w) { if (w == null || w.cols == 0) throw new Exception("布局里没有 sun_window"); return new FishLight.Window { plane = w.plane, wall = w.wall, u0 = w.u0, v0 = w.v0, glassU = w.glass_u, glassV = w.glass_v, sash = new Vector2(w.sash[0], w.sash[1]), veil = w.veil, veilLight = w.veil_light, cell = new Vector2(w.cell[0], w.cell[1]), cols = w.cols, rows = w.rows }; }
    [Serializable] class LayoutJ { public SunWinJ sun_window; public WinJ window; public ArchJ arch; public Anchor[] anchor_list; public HallLightJ[] hall_lights; public Elem[] boxes; public PropJ[] props; public HerJ her; public float[] origin_in_root; public float wall_Y_mm; public KCam camera; public KLights lights; }
    static T J<T>(string f) => JsonUtility.FromJson<T>(File.ReadAllText(Data + f));
    static Vector3 V(float[] a) => new(a[0], a[1], a[2]);

    // ---------------- 材质 ----------------
    static readonly Dictionary<string, Material> mats = new();
    static Material Mat(string key)
    {
        if (mats.TryGetValue(key, out var m) && m) return m;
        Directory.CreateDirectory(Mats); string path = Mats + key + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(path); bool fresh = !m; if (fresh) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        bool glow = key is "backdrop" or "backdrop_night" or "exit_glow" or "lamp_glow" or "bulb_on" or "reflector_on" or "led" or "led_off" or "lcd" or "lcd_night" or "lantern_glow"; m.shader = Shader.Find(glow ? "DaFeiYu/Backdrop" : "Universal Render Pipeline/Lit");   // 自发光件不用 Lit 的 _EMISSION：URP 17.7 按 globalIlluminationFlags 的 RealtimeDirectEmission 位决定这个关键字，脚本建的材质很容易漏（M1 的背景板就是这样黑掉的）
        Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        var (col, sm, em) = key switch
        {
            "plaster" => (C("#E9D3B8"), .12f, Color.black), "plaster_warm" => (C("#E6C9A8"), .12f, Color.black), "plaster_dark" => (C("#A88E76"), .1f, Color.black),
            "wood" => (C("#A86F3E"), .45f, Color.black), "wood_dark" => (C("#8A5A35"), .4f, Color.black), "oak" => (C("#C08A52"), .4f, Color.black), "stump" => (C("#8B6A4A"), .25f, Color.black),
            "curtain" => (new Color(1, 1, 1, .45f), .1f, Color.black), "backdrop" => (Color.black, 0f, new Color(1.25f, 1.45f, 0.95f)),
            "backdrop_night" => (Color.black, 0f, new Color(.020f, .030f, .085f)), "bulb_on" => (Color.black, 0f, new Color(6f, 4.2f, 2.4f)), "reflector_on" => (Color.black, 0f, new Color(1.5f, 1.0f, .55f)),
            "exit_glow" => (Color.black, 0f, new Color(3.2f, 2.7f, 2.0f)), "lamp_glow" => (Color.black, 0f, new Color(4f, 2.6f, 1.4f)), "led" => (Color.black, 0f, new Color(5.2f, 3.5f, 1.9f)), "led_off" => (Color.black, 0f, new Color(.62f, .58f, .50f)), "lcd" => (Color.black, 0f, new Color(.85f, .85f, .85f)), "lcd_night" => (Color.black, 0f, new Color(1.15f, 1.15f, 1.15f)),
            "sign" => (Color.white, .25f, Color.black), "brass" => (C("#B98A45"), .7f, Color.black), "lantern_glow" => (Color.black, 0f, new Color(3.4f, 2.1f, 1.05f)), "tile" => (C("#EDEAE4"), .7f, Color.black),
            "book_navy" => (C("#2B3A67"), .2f, Color.black), "book_cream" => (C("#E8E0CC"), .2f, Color.black), "book_beige" => (C("#D9C49A"), .2f, Color.black), "book_brown" => (C("#7A5234"), .2f, Color.black),
            _ => (Color.magenta, .2f, Color.black),
        };
        if (glow) { m.SetColor("_BaseColor", em); if (key.StartsWith("backdrop", StringComparison.Ordinal)) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Props/Env/Textures/Backdrop_Day.png")); if (key == "backdrop") m.SetColor("_BaseColor", Color.white * 1.8f); if (key.StartsWith("lcd", StringComparison.Ordinal)) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Props/Kitchen/Textures/RiceCooker_Emission.png")); }
        else { m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", sm); m.SetFloat("_Metallic", key == "brass" ? .85f : 0); m.DisableKeyword("_EMISSION"); if (key == "sign") m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Mats + "Sign_Draft.png")); }
        if (col.a < 1) Transparent(m);
        if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return mats[key] = m;
    }
    /// <summary>环境组的件：按贴图建 URP/Lit 材质（BaseColor、Normal、AO；粗糙度先用一个常数，贴图留给 FishEnv）。</summary>
    static Material EnvMat(string n)
    {
        string path = Mats + "env_" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); bool fresh = !m; if (fresh) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        Texture2D T(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + $"Props/Env/Textures/{n}_{k}.png");
        m.SetTexture("_BaseMap", T("BaseColor")); m.SetColor("_BaseColor", Color.white); m.SetTexture("_BumpMap", T("Normal")); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_OcclusionMap", T("AO")); m.EnableKeyword("_OCCLUSIONMAP");
        m.SetFloat("_Smoothness", .45f); m.SetFloat("_Metallic", 0); if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m;
    }
    /// <summary>米和丝带换成 FishSoft（米白偏暖、有一点半透，丝带像缎面不像漆皮）。贴图用原来那个 Lit 材质的。</summary>
    static Material Soft(Material src)
    {
        string n = src.name; bool satin = n.EndsWith("Satin", StringComparison.Ordinal), raw = n.EndsWith("Raw", StringComparison.Ordinal) || n.EndsWith("Starch", StringComparison.Ordinal), cooked = n.EndsWith("Steamed", StringComparison.Ordinal) || n.EndsWith("Gohan", StringComparison.Ordinal); if (!satin && !raw && !cooked) return src;
        string path = Mats + "soft_" + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); bool fresh = !m; if (fresh) m = new Material(Shader.Find("DaFeiYu/Soft")); m.shader = Shader.Find("DaFeiYu/Soft");
        foreach (var t in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTexture(t, src.GetTexture(t));
        void Set(string tint, float smooth, float wrap, string scatter, float through, float thread, float pow, string sheen, float ao, float bright, float env)
        {
            Color C(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
            m.SetColor("_BaseColor", C(tint) * bright); m.SetFloat("_Env", env); m.SetFloat("_Smooth", smooth); m.SetFloat("_Wrap", wrap); m.SetColor("_Scatter", C(scatter)); m.SetFloat("_Through", through); m.SetFloat("_Thread", thread); m.SetFloat("_ThreadPow", pow); m.SetColor("_Sheen", C(sheen)); m.SetFloat("_Occlusion", ao);
        }
        // 米（08_环境/Rice_M4b）：循环贴图，遮罩 R 遮蔽 G 厚度 B 高度 A 光滑度，底色和遮蔽是配套的，所以 _Occlusion 必须是 1。熟饭一格 120 毫米：倍数 = 模型每 UV 几毫米 ÷ 120（锅 805、勺 99、瓷碗 271，碗在 RiceUV 里已经是 1），米粒才都是 9 毫米
        void Rice(string tex, Vector4 st, Color tint, float wrap, Color scatter, Color sheen, float env, float oil, float thin)
        {
            Texture2D T(string k) => Load<Texture2D>(LightDir + "Rice/" + tex + "_" + k + ".png"); m.SetTexture("_BaseMap", T("BaseColor")); m.SetTexture("_BumpMap", T("Normal")); m.SetTexture("_OcclusionMap", T("Mask")); m.SetTexture("_MetallicGlossMap", T("Mask")); m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y)); m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w));
            m.SetColor("_BaseColor", tint); m.SetFloat("_Smooth", 1); m.SetFloat("_Occlusion", 1); m.SetFloat("_BumpScale", 1); m.SetFloat("_Wrap", wrap); m.SetFloat("_Through", .7f); m.SetFloat("_Thread", 0); m.SetColor("_Scatter", scatter); m.SetColor("_Sheen", sheen); m.SetFloat("_Env", env); m.SetFloat("_Oil", oil); m.SetFloat("_Thin", thin); m.SetFloat("_NightUp", cooked ? 2 : 0);
        }
        if (satin) Set("#A4ACD2", .30f, .22f, "#182050", 0, .60f, 9, "#3A4886", 1, 1.15f, 1); else if (raw) Rice("RiceRaw", new Vector4(1, 1, 0, 0), new Color(1.05f, 1.03f, 1.0f), .8f, new Color(.77f, .66f, .55f), new Color(.42f, .36f, .31f), .85f, 6, 2.1f); else Rice("RiceCooked", n.Contains("MetalBowl") ? new Vector4(1, 1, 0, 0) : n.Contains("Spoon") ? new Vector4(.82f, .82f, 0, 0) : n.Contains("Cooker") ? new Vector4(6.71f, 6.71f, 0, 0) : new Vector4(2.26f, 2.26f, 0, 0), new Color(1, .985f, .97f), .8f, new Color(.74f, .63f, .53f), new Color(.46f, .42f, .38f), .9f, 9, 1.8f);
        if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m); return m;
    }
    /// <summary>米的 uv 换成一条公式：正面和顶面原来是两个岛，米粒在棱上会被切断；连续投影没有接缝，顶上的米从正面看也更圆。网格存成资产，形态键照带。at：网格顶点 → 这件东西自己的毫米坐标（Blender 轴）。</summary>
    static void RiceUV(Renderer r, string name, Func<Vector3, Vector2> at)
    {
        var s = r as SkinnedMeshRenderer; var mf = r.GetComponent<MeshFilter>(); var src = s ? s.sharedMesh : mf.sharedMesh; var m = Object.Instantiate(src); m.name = src.name; var v = src.vertices; if (s) { var b = new Mesh(); s.BakeMesh(b, true); v = b.vertices; Object.DestroyImmediate(b); }
        m.uv = v.Select(at).ToArray(); m.RecalculateTangents(); string path = Mats + "rice_" + name + ".asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); if (s) s.sharedMesh = m; else mf.sharedMesh = m;
    }
    static void Transparent(Material m)
    {
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
    }

    // ---------------- 搭世界 ----------------
    static void Tag(GameObject g, int layer)
    {
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.renderingLayerMask = FishView.RenderBit; r.lightProbeUsage = LightProbeUsage.BlendProbes; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
    }
    static GameObject Box(Elem e, Transform parent)
    {
        GameObject g;
        if (e.kind == "archfill") { g = new GameObject(e.name); g.AddComponent<MeshFilter>().sharedMesh = ArchFill(e.size[0], e.size[1]); g.AddComponent<MeshRenderer>(); g.transform.SetParent(parent, false); g.transform.localPosition = V(e.pos); }
        else if (e.kind == "archplane") { g = new GameObject(e.name); g.AddComponent<MeshFilter>().sharedMesh = ArchPlane(e.size[0], e.size[1]); g.AddComponent<MeshRenderer>(); g.transform.SetParent(parent, false); g.transform.localPosition = V(e.pos); g.transform.localRotation = Quaternion.Euler(V(e.rot)); }
        else if (e.kind == "sheet") { g = new GameObject(e.name); g.AddComponent<MeshFilter>().sharedMesh = Sheet(e.name, e.size[0], e.size[1], e.uv); g.AddComponent<MeshRenderer>(); g.transform.SetParent(parent, false); g.transform.localPosition = V(e.pos); g.transform.localRotation = Quaternion.Euler(V(e.rot)); }
        else
        {
            g = GameObject.CreatePrimitive(e.kind == "cylinder" ? PrimitiveType.Cylinder : PrimitiveType.Cube); g.name = e.name; Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = V(e.pos); g.transform.localRotation = Quaternion.Euler(V(e.rot));
            var s = V(e.size); if (e.kind == "cylinder") s.y /= 2; g.transform.localScale = s;   // Unity 圆柱高 2
        }
        g.GetComponent<MeshRenderer>().sharedMaterial = Mat(e.mat);
        if (e.mat == "backdrop" || e.mat.EndsWith("glow") || e.mat == "led" || e.name == "厨房.灯带" || e.mat == "curtain") g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return g;
    }
    /// <summary>拱肩：起拱线到拱顶之间、半圆以外的那块墙（YZ 平面，x 方向厚 t），原点在半圆圆心。网格存成资产（预制体要引用）。</summary>
    static Mesh ArchFill(float t, float r)
    {
        string path = Mats + "ArchFill.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old) AssetDatabase.DeleteAsset(path);
        int n = 24; var v = new List<Vector3>(); var tri = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int i = v.Count; v.AddRange(new[] { a, b, c, d }); tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
        for (int k = 0; k < n; k++)
        {
            float a0 = Mathf.PI * k / n, a1 = Mathf.PI * (k + 1) / n;
            Vector3 P(float a, float x) => new(x, r * Mathf.Sin(a), r * Mathf.Cos(a)); Vector3 T(float a, float x) => new(x, r, r * Mathf.Cos(a));
            float xf = t / 2, xb = -t / 2;
            Quad(P(a0, xf), T(a0, xf), T(a1, xf), P(a1, xf));    // 朝 +x（房间里）
            Quad(P(a0, xb), P(a1, xb), T(a1, xb), T(a0, xb));    // 朝 −x
            Quad(P(a0, xb), P(a0, xf), P(a1, xf), P(a1, xb));    // 拱腹（朝圆心）
        }
        var m = new Mesh { name = "ArchFill" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path); return m;
    }
    /// <summary>小圆拱门形的平面（出口的发光面）：宽 w、总高 h（上面是半圆），原点在底边中点，正面朝 +Z。</summary>
    static Mesh ArchPlane(float w, float h)
    {
        string path = Mats + "ArchPlane.asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path);
        float r = w / 2, s = h - r; int n = 32; var v = new List<Vector3> { new(0, s, 0), new(r, 0, 0) }; for (int k = 0; k <= n; k++) { float a = Mathf.PI * k / n; v.Add(new Vector3(r * Mathf.Cos(a), s + r * Mathf.Sin(a), 0)); } v.Add(new Vector3(-r, 0, 0));
        var tri = new List<int>(); for (int k = 1; k < v.Count; k++) tri.AddRange(new[] { 0, k, k + 1 < v.Count ? k + 1 : 1 });   // 从 +Z 看是顺时针（Unity 的正面）
        var m = new Mesh { name = "ArchPlane" }; m.SetVertices(v); m.SetUVs(0, v.Select(q => new Vector2(q.x / w + .5f, q.y / h)).ToArray()); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
        if (m.normals[0].z < 0) { tri.Reverse(); m.SetTriangles(tri, 0); m.RecalculateNormals(); }
        AssetDatabase.CreateAsset(m, path); return m;
    }
    /// <summary>一整张平面（窗外背景）：正面朝 +Z。uv：贴图取哪一块（左、下、宽、高），超出 1 的那一条靠贴图自己镜像接上。</summary>
    static Mesh Sheet(string name, float w, float h, float[] uv)
    {
        string path = Mats + name + ".asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); float u0 = uv[0], v0 = uv[1], u1 = u0 + uv[2], v1 = v0 + uv[3];
        var m = new Mesh { name = name }; m.SetVertices(new List<Vector3> { new(-w / 2, -h / 2, 0), new(w / 2, -h / 2, 0), new(w / 2, h / 2, 0), new(-w / 2, h / 2, 0) }); m.SetUVs(0, new List<Vector2> { new(u0, v0), new(u1, v0), new(u1, v1), new(u0, v1) });
        m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); m.RecalculateNormals(); if (m.normals[0].z < 0) { m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); m.RecalculateNormals(); } m.RecalculateBounds(); AssetDatabase.CreateAsset(m, path); return m;
    }
    static GameObject Model(string fbx)
    {
        var path = AssetDatabase.FindAssets(fbx + " t:Model", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == fbx);
        if (path == null) throw new Exception("找不到模型 " + fbx);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
    static Bounds Bound(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
    static GameObject Prop(PropJ p, Transform parent, StringBuilder log)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(Model(p.fbx)); g.name = p.name; g.transform.SetParent(parent, false);
        g.transform.localPosition = V(p.pos); g.transform.localRotation = Quaternion.Euler(p.flip ? 180 : 0, p.yaw, 0); g.transform.localScale = V(p.scale);
        if (p.joints != null) foreach (var j in p.joints) g.GetComponentsInChildren<Transform>(true).First(t => t.name == j.node).localRotation = Quaternion.Euler(V(j.rot));   // 台灯：LowerArm、UpperArm、Shade 各绕自己的局部 Z 转
        if (p.a2_laptop) LaptopA2(g); if (!string.IsNullOrEmpty(p.mat)) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = Enumerable.Repeat(EnvMat(p.mat), Math.Max(1, r.sharedMaterials.Length)).ToArray();
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterials.Any(x => x && Soft(x) != x)) r.sharedMaterials = r.sharedMaterials.Select(x => x ? Soft(x) : x).ToArray();
        foreach (var smr in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr.sharedMesh) for (int i = 0; i < smr.sharedMesh.blendShapeCount; i++) smr.SetBlendShapeWeight(i, 0);
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) if (p.hide != null && p.hide.Contains(t.name)) t.gameObject.SetActive(false);
        if (p.hide != null && p.hide.Contains("@root") && g.TryGetComponent<MeshRenderer>(out var rootMesh)) rootMesh.enabled = false;   // 只藏根网格（绿萝的盆），留下枝叶
        if (p.flip) { var b = Bound(g); g.transform.position += Vector3.up * (parent.TransformPoint(V(p.pos)).y - b.min.y); }   // 倒扣：碗口落在给定高度
        var bb = Bound(g); log?.AppendLine($"  道具 {p.name}({p.fbx}) 包围盒 {bb.size.x:F3}×{bb.size.y:F3}×{bb.size.z:F3}，底 {parent.InverseTransformPoint(bb.min).y:F3}");
        return g;
    }
    static AnimationClip Clip(string name) => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.FindAssets(name + " t:Model", new[] { Root + "Anim" }).Select(AssetDatabase.GUIDToAssetPath).First(p => Path.GetFileNameWithoutExtension(p) == name))
                                              .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
    /// <summary>她：预制体 DaFeiYu（自己的材质、9 个蒙皮件、FishCharacter），摆在外层节点下，采一个姿势。</summary>
    static FishCharacter Her(HerJ h, Transform parent, StringBuilder log)
    {
        var outer = new GameObject(h.name).transform; outer.SetParent(parent, false); outer.localPosition = V(h.pos); outer.localRotation = Quaternion.Euler(0, h.yaw, 0);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HerPrefab)); g.transform.SetParent(outer, false); g.transform.localRotation = Quaternion.Euler(0, 180 + h.inner_yaw, 0);   // 预制体正面朝 −Z，外层 +Z 是她的正前方
        var her = g.GetComponent<FishCharacter>(); if (!her.dynamics.HasBind) throw new Exception("DaFeiYu.prefab 里没有绑定姿势（BindPose 先跑）"); Clip(h.pose).SampleAnimation(her.animator.gameObject, h.pose_time);   // 片段的根是 Animator 那一级（WhaleRig 的父节点）
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) if (r.name is "Portrait" or "Expressions") r.shadowCastingMode = ShadowCastingMode.Off;   // 脸皮和五官整个在头发里面，对影子没有贡献
        // 采样姿势之后 renderer.bounds 不更新，烘成网格再量
        var b = Baked(g); var smr = g.GetComponentsInChildren<SkinnedMeshRenderer>(); int tris = smr.Sum(s => Enumerable.Range(0, s.sharedMesh.subMeshCount).Sum(i => (int)s.sharedMesh.GetIndexCount(i) / 3));
        log?.AppendLine($"  角色 {h.name} 姿势 {h.pose}：{smr.Length} 个蒙皮件 {tris} 三角面；正面和外层 +Z 的点积 {Vector3.Dot(her.profile.CrownForward.normalized, outer.forward):F3}；包围盒 {b.size.x:F3}×{b.size.y:F3}×{b.size.z:F3} BU（高 {b.size.y / .92925f:F2} H），世界 y {b.min.y - parent.position.y:F3}…{b.max.y - parent.position.y:F3}；材质 {string.Join(" ", smr.Select(r => r.name + "=" + r.sharedMaterial.name))}");
        return her;
    }
    /// <summary>灯罩开口朝哪（世界方向）：罩沿那一圈拟合出来的法线，Shade 局部坐标。</summary>
    static Vector3 ShadeAxis(Transform lamp) => lamp.GetComponentsInChildren<Transform>(true).First(t => t.name == "Shade").TransformDirection(new Vector3(.4936f, -.7799f, .3850f)).normalized;
    /// <summary>书桌台灯：聚光灯放在灯泡中心，沿灯罩开口的方向照（调研 D 2.2 的 2700K）。灯头怎么摆，光就落在哪。只有夜里那套光开着。
    /// E3：位置取 DeskLamp.fbx 里的 Light_Point（就是烘焙那盏的灯泡点 DC (1.51165, −0.3379, 1.1369)；Bulb 包围盒中心偏 0.014 BU）；锥角同烘焙 106.25°，blend 0.35 按 smoothstep 折成内锥约 85°。</summary>
    static Light Lamp(Transform lamp, Transform parent)
    {
        var bulb = lamp.GetComponentsInChildren<Renderer>().First(r => r.name == "Bulb"); var lp = lamp.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Light_Point"); var l = new GameObject("台灯光").AddComponent<Light>(); l.transform.SetParent(parent, false); l.transform.position = lp ? lp.position : bulb.bounds.center; l.transform.rotation = Quaternion.LookRotation(ShadeAxis(lamp));
        l.type = LightType.Spot; l.color = new Color(1, .773f, .541f); l.range = 6; l.spotAngle = 106.25f; l.innerSpotAngle = 85; l.shadows = LightShadows.Soft; l.shadowBias = .02f; l.shadowNormalBias = .2f; l.shadowNearPlane = .05f;
        var ad = l.GetUniversalAdditionalLightData(); ad.renderingLayers = (RenderingLayerMask)(FishView.RenderBit | FishView.LampBit); ad.customShadowLayers = true; ad.shadowRenderingLayers = (RenderingLayerMask)(FishView.HerBit | FishView.DynBit); ad.softShadowQuality = SoftShadowQuality.Medium; l.gameObject.layer = FishView.DeskLayer; l.enabled = false; return l;
    }
    /// <summary>没有阴影的小灯。bits：照哪些渲染层。</summary>
    static Light Small(string name, Transform parent, int layer, LightType type, Vector3 world, Vector3 dir, Color c, float range, float angle, uint bits)
    {
        var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(parent, false); l.transform.position = world; if (type == LightType.Spot) l.transform.rotation = Quaternion.LookRotation(dir); l.type = type; l.color = c; l.range = range; if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * .35f; } l.shadows = LightShadows.None;
        l.GetUniversalAdditionalLightData().renderingLayers = (RenderingLayerMask)bits; l.renderingLayerMask = (int)bits; l.gameObject.layer = layer; l.enabled = false; return l;
    }
    /// <summary>她的预制体里记一份绑定姿势（FishDynamics 取基准用）。只在还没记过的时候写。</summary>
    static void BindPose(StringBuilder log)
    {
        using var e = new PrefabUtility.EditPrefabContentsScope(HerPrefab); var d = e.prefabContentsRoot.GetComponentInChildren<FishDynamics>(true); FishSkirtSetup.Bake(e.prefabContentsRoot, log); if (d.HasBind) return; d.CaptureBind(); log.AppendLine("DaFeiYu.prefab：记下绑定姿势");
    }
    static Light Sun(string name, Transform parent, Vector3 dir, Color c, float intensity)
    {
        var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(parent, false); l.transform.rotation = Quaternion.LookRotation(dir.normalized);
        l.type = LightType.Directional; l.color = c; l.intensity = intensity; l.shadows = LightShadows.Soft; l.shadowStrength = 1; l.shadowBias = .05f; l.shadowNormalBias = .3f;
        var ad = l.GetUniversalAdditionalLightData(); ad.renderingLayers = (RenderingLayerMask)FishView.RenderBit; ad.softShadowQuality = SoftShadowQuality.Medium;
        l.renderingLayerMask = (int)FishView.RenderBit; l.enabled = false; return l;
    }
    static Camera Cam(string name, Transform parent, int layer)
    {
        var c = new GameObject(name).AddComponent<Camera>(); c.transform.SetParent(parent, false); c.enabled = false;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.02f, .02f, .025f, 1); c.cullingMask = 1 << layer; c.allowHDR = true; c.allowMSAA = true;
        var ad = c.GetUniversalAdditionalCameraData(); ad.renderPostProcessing = false; ad.antialiasing = AntialiasingMode.None; ad.renderShadows = true;
        ad.requiresColorOption = CameraOverrideOption.Off; ad.requiresDepthOption = CameraOverrideOption.Off; ad.volumeLayerMask = 0; ad.stopNaN = false; ad.dithering = false;
        return c;
    }
    public static string Build()
    {
        var log = new StringBuilder(); mats.Clear(); mergedMesh.Clear(); FishFrillSetup.Bake(HerPrefab, log); BindPose(log);
        var dv = J<DV>("desk_view.json"); var ld = J<LayoutJ>("layout_desk.json"); var lk = J<LayoutJ>("layout_kitchen.json");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("FishBox"); root.transform.position = new Vector3(500, 0, 0);   // 离原点不超过约 1000 单位（E 4.5）；在辉叶里放到哪由 P 路定
        var v = root.AddComponent<FishView>(); v.composite = Shader.Find("DaFeiYu/Composite"); if (!v.composite) throw new Exception("找不到 DaFeiYu/Composite"); v.mistShader = Shader.Find("DaFeiYu/Mist");
        // 书桌
        var desk = new GameObject("书桌").transform; desk.SetParent(root.transform, false); v.desk = desk;
        // 房间、走廊、搁板、矮桌、树桩都在合并件里（08_环境/Bake 烘好的那一套）；白模只剩窗外那张背景
        var lit = v.lighting = root.AddComponent<FishLight>(); lit.mixer = Shader.Find("DaFeiYu/Mix"); lit.leaf = Load<Texture2D>(LightDir + "FishLeaf_M4b3.png"); lit.deskWindow = Win(ld.sun_window); lit.kitchenWindow = Win(lk.sun_window); File.Copy(Data + "FishLight.json", Root + "Resources/FishLight.json", true); AssetDatabase.ImportAsset(Root + "Resources/FishLight.json", ImportAssetOptions.ForceUpdate); lit.table = Load<TextAsset>(Root + "Resources/FishLight.json");
        Room("desk", desk, lit.desk, 3, true, log); var se = ld.boxes.First(e => e.mat == "backdrop");
        if (Manifest("desk").raw.TryGetValue("backdrop", out var bo)) { var bd = (Dictionary<string, object>)bo; Vector3 lo = V(Floats(bd["lo"])), hi = V(Floats(bd["hi"])); se.pos = new[] { (lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2 }; se.size = new[] { hi.x - lo.x, hi.y - lo.y, 0 }; }   // 正式场景的背景板比布局里的小、挪近了，跟它走
        var sky = Box(se, desk); sky.GetComponent<MeshRenderer>().sharedMaterial = ViewMat();
        string[] merged = { "小矮桌", "树桩杯托" }; foreach (var p in ld.props.Where(p => merged.Contains(p.name))) Anchor0(p.name, desk, V(p.pos), p.yaw);
        foreach (var p in ld.props.Where(p => !merged.Contains(p.name))) { var g = Prop(p, desk, log); Dress(g, p.name is "台灯" or "笔筒" ? 3 : p.name.StartsWith("绿萝", StringComparison.Ordinal) ? 4 : p.name == "门扇" ? 2 : 0); if (p.name == "笔记本") LidLogo(g.transform); if (p.off) g.SetActive(false); }   // off：她不在时才摆的纸条（Note_Point）
        JoinProp(desk.Find("笔筒").gameObject);   // E3 可选：笔筒和 9 支笔并成一次提交（超 3.0 ms 时第一刀）
        // 贴地一圈暗：底半径从模型底部 0.03 BU 以内的顶点量
        lit.desk.posts = new[] { ("笔筒", .97f), ("树桩杯托", .72f), ("台灯", .36f) }.Select(q => { var pj = ld.props.First(p => p.name == q.Item1); var m = (GameObject)PrefabUtility.InstantiatePrefab(Model(pj.fbx)); m.transform.localScale = V(pj.scale); float r = 0; foreach (var f in m.GetComponentsInChildren<MeshFilter>()) foreach (var x in f.sharedMesh.vertices) { var w = f.transform.TransformPoint(x); if (w.y < .03f) r = Mathf.Max(r, new Vector2(w.x, w.z).magnitude); } Object.DestroyImmediate(m); log.AppendLine($"  {q.Item1} 底半径 {r:F3}"); return new Vector4(pj.pos[0], pj.pos[2], r, q.Item2); }).ToArray();
        v.deskHer = Her(ld.her, desk, log);
        Tag(desk.gameObject, FishView.DeskLayer); foreach (var r in v.deskHer.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = FishView.RenderBit | FishView.HerBit;
        // 夜里给台灯投影的：她和会挪的道具。坐垫、笔记本底座、便签本的影子已经烘进台灯那层了
        foreach (var n in new[] { "茶杯", "毛毯", "纸条" }) foreach (var r in desk.Find(n).GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= FishView.DynBit; foreach (var r in desk.Find("笔记本").GetComponentsInChildren<Renderer>(true)) if (r.name is "Lid" or "Screen") r.renderingLayerMask |= FishView.DynBit;
        v.deskSun = Sun("书桌太阳", desk, new Vector3(-.6f, -.43f, .68f), Color.white, 0); v.deskSun.gameObject.layer = FishView.DeskLayer;   // 方向、颜色、强弱每次 Render 前由 FishLight 写
        var lampProp = desk.Find("台灯"); lit.deskLamp = Lamp(lampProp, desk); lit.deskSun = v.deskSun;
        // 笔记本屏幕光：放在屏幕中心，朝她的脸，只照她（渲染层第 3 位）。夜里她一边打字一边被屏幕照着
        var scr = desk.Find("笔记本").GetComponentsInChildren<Renderer>().First(r => r.name == "Screen").bounds.center; var toFace = (v.deskHer.profile.head.position - scr).normalized; lit.deskScreen = Small("屏幕光", desk, FishView.DeskLayer, LightType.Spot, scr + toFace * .02f, toFace, new Color(1f, .90f, .80f), 1.6f, 130, FishView.HerBit);
        v.deskLights = new[] { v.deskSun, lit.deskLamp, lit.deskScreen };   // 灯不按相机的 cullingMask 剔除（实测）：两个世界隔开靠「只在自己 Render 期间开灯」和渲染层第 1 位
        log.AppendLine($"台灯：灯泡 {desk.InverseTransformPoint(lit.deskLamp.transform.position):F3}，到她的头 {Vector3.Distance(lit.deskLamp.transform.position, v.deskHer.profile.head.position):F3} BU");
        // 眼睛
        v.eye = Cam("眼睛", root.transform, FishView.DeskLayer); v.eye.transform.localPosition = V(dv.eye.pos); v.eye.transform.localRotation = Quaternion.LookRotation(V(dv.eye.forward), V(dv.eye.up));
        v.lens = dv.eye.lens_mm; v.sensor = dv.eye.sensor_mm; v.shiftX = dv.eye.shift_x; v.shiftY = dv.eye.shift_y; v.eyeW = dv.eye.resolution[0]; v.eyeH = dv.eye.resolution[1];
        v.near = dv.eye.near; v.far = dv.eye.far; v.shadowDistance = dv.shadow.distance; v.MW = dv.screen.MW_mm; v.MH = dv.screen.MH_mm;
        var m = Matrix4x4.identity; for (int i = 0; i < 16; i++) m[i / 4, i % 4] = dv.screen.to_root_rowmajor[i]; v.screenToRoot = m;
        v.yawMax = dv.view.yaw_max; v.pitchMin = dv.view.pitch_min; v.pitchMax = dv.view.pitch_max; v.driftPx = dv.view.drift_px; v.driftDeg = dv.view.drift_deg; v.driftHours = dv.view.drift_hours; v.DriftSign = new Vector2(dv.view.drift_sign[0], dv.view.drift_sign[1]);
        // 厨房
        var kit = new GameObject("厨房").transform; kit.SetParent(root.transform, false); kit.localPosition = V(lk.origin_in_root); v.kitchen = kit;
        bool vine = Manifest("kitchen").parts.Any(p => p.mat.Contains("Pothos") || p.mat.Contains("Vine")); var kprops = lk.props.Where(p => !(vine && p.name == "厨房绿萝")).Select(p => Prop(p, kit, log)).ToList();   // 房间里已经有正式的藤叶，就不再摆占位的绿萝
        var rb = kprops.FirstOrDefault(g => g.name == "米盒"); float wallZ = float.NaN;
        if (rb) { var wb = rb.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "WallBracket"); if (wb) { var b = Bound(wb.gameObject); wallZ = kit.InverseTransformPoint(b.min).z; } }
        float yw = float.IsNaN(wallZ) ? lk.wall_Y_mm : -wallZ / .006195f; log.AppendLine($"厨房：米盒墙架背板实测 Y = {yw:F1} mm（json 里 {lk.wall_Y_mm} mm）");
        float dz = (lk.wall_Y_mm - yw) * .006195f;   // 墙、搁板、灯带跟着实测的墙面走；地板前沿不动，后沿接墙
        Room("kitchen", kit, lit.kitchen, 2, false, log); foreach (var e in lk.boxes.Where(e => e.name == "厨房.小搁板")) Anchor0(e.name, kit, V(e.pos));
        foreach (var g in kprops) Dress(g, g.name is "米盒" or "厨房绿萝" ? 3 : g.name is "电饭煲" or "陶瓷碗" or "金属碗" or "饭勺" or "勺子" ? 2 : 0);
        foreach (var p in kprops.Where(p => p.name == "陶瓷碗" || p.name == "厨房绿萝")) p.transform.localPosition += new Vector3(0, 0, dz);
        foreach (var g in kprops.Where(g => g.name is "米盒" or "金属碗")) foreach (var r in g.GetComponentsInChildren<Renderer>(true).Where(r => r.name is "Rice" or "RiceMound"))
        {
            bool box = r.name == "Rice"; var M = (box ? kit : g.transform).worldToLocalMatrix * r.transform.localToWorldMatrix; const float k = 1 / .006195f;
            RiceUV(r, box ? "box" : "bowl", q => { var p = M.MultiplyPoint3x4(q) * k; return box ? new Vector2(-p.x / 240 + .53f, (p.y - 596 + .45f * (-p.z - 125.286f + 84.1f)) / 240 + .02f) : new Vector2(-p.x / 120 + .31f, (p.y + .55f * (-p.z + 55.6f)) / 120 + .22f); });
        }
        v.kitchenHer = Her(lk.her, kit, log);
        Tag(kit.gameObject, FishView.KitchenLayer); foreach (var r in v.kitchenHer.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask = FishView.RenderBit | FishView.HerBit;
        // 厨房：白天日光从画面右侧画外的窗来（D16）；夜里灯带和液晶屏都在烘好的层里，实时只留一盏液晶屏小灯照她
        v.kitchenSun = lit.kitchenSun = Sun("厨房日光", kit, new Vector3(.62f, -.48f, -.62f), Color.white, 0); v.kitchenSun.gameObject.layer = FishView.KitchenLayer;
        lit.kitchenLcd = Small("液晶屏光", kit, FishView.KitchenLayer, LightType.Spot, kit.TransformPoint(V(lk.lights.LCD)) + new Vector3(0, 0, .06f), Vector3.forward, new Color(.45f, .68f, 1f), 1.8f, 150, FishView.HerBit);
        v.kitchenLights = new[] { v.kitchenSun, lit.kitchenLcd }; var still = new HashSet<string> { "LM_Oak_Bowl", "LM_Oak_Corbels", "LM_Oak_Top", "PB_Pothos", "PB_Pothos_Stem", "Porcelain", "Cradle", "Rice", "GuideArm", "WallBracket" }; lit.casts = kit.GetComponentsInChildren<Renderer>(true).Where(r => still.Contains(r.name) && r.gameObject.activeInHierarchy).ToArray();   // 往瓷砖墙上投影的静物
        // 液晶屏自己发光（贴图是厨房组的背光图；显示什么由 FishLcd 接管）
        var lcd = kit.Find("电饭煲").GetComponentsInChildren<Renderer>().First(r => r.name == "LCD"); lcd.sharedMaterial = Mat("lcd"); Mat("lcd").SetFloat("_Group", 5);
        Order(desk); Order(kit); v.SetNight(false);
        v.kitchenCam = Cam("厨房相机", kit, FishView.KitchenLayer); v.kitchenCam.transform.localPosition = V(lk.camera.pos); v.kitchenCam.transform.localRotation = Quaternion.Euler(0, 180, 0);
        v.kitchenCam.orthographic = true; v.kitchenCam.orthographicSize = lk.camera.ortho_half_height; v.kitchenCam.nearClipPlane = lk.camera.near; v.kitchenCam.farClipPlane = lk.camera.far;
        v.kitchenHalf = lk.camera.ortho_half_height; v.kitchenShadow = lk.camera.far;
        // 存
        Directory.CreateDirectory(Root + "Resources"); AssetDatabase.Refresh();
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, Root + "Resources/FishBox.prefab", InteractionMode.AutomatedAction);
        EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
        int tri = desk.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh ? f.sharedMesh.triangles.Length / 3 : 0) + desk.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(f => f.sharedMesh ? f.sharedMesh.triangles.Length / 3 : 0);
        log.AppendLine($"预制体 {Root}Resources/FishBox.prefab，场景 {ScenePath}；书桌世界三角面 {tri}；眼睛 {v.eye.transform.localPosition} near {v.near} far {v.far} 阴影距离 {v.shadowDistance}");
        return log.ToString();
    }
    static string F(Vector3 v) => $"({v.x:F4}, {v.y:F4}, {v.z:F4})";
    static Bounds Baked(GameObject g, Func<Renderer, bool> f = null)   // 蒙皮件烘成网格后的世界包围盒（采样姿势之后 renderer.bounds 不更新）
    {
        Bounds b = default; bool any = false; var m = new Mesh();
        foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (f != null && !f(r)) continue; Vector3[] vs; Matrix4x4 M; if (r is SkinnedMeshRenderer s) { if (!s.sharedMesh) continue; s.BakeMesh(m, true); vs = m.vertices; M = s.transform.localToWorldMatrix; } else { var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue; vs = mf.sharedMesh.vertices; M = r.transform.localToWorldMatrix; }
            foreach (var v in vs) { var p = M.MultiplyPoint3x4(v); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } }
        Object.DestroyImmediate(m); return b;
    }
    /// <summary>笔记本照 A2 书桌组的摆法（05_动作/A2_书桌/desk.py）：宽 0.535、高 0.57、深 0.29，屏幕再往后仰 19°、厚度按 0.57/0.29 补回来。</summary>
    internal static void LaptopA2(GameObject g)
    {
        g.transform.localScale = new Vector3(.535f, .57f, .29f); var lid = g.GetComponentsInChildren<Transform>(true).First(t => t.name == "Lid");
        lid.localRotation = Quaternion.Euler(-19, 0, 0); lid.localScale = new Vector3(1, 1, .57f / .29f);
    }
}
