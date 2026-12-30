using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>房间：把 08_环境/Bake 烘好的一套（Props/Light/房间/：FBX、光照贴图、反射、清单）摆进世界，材质按清单建；道具原来的 Lit 材质换成 FishEnv。
/// 换了模型重烘以后，只要重跑 build，这里不用改：材质按名字里的字样定光滑度和乘色，没认出来的用清单里的值。</summary>
public static partial class FishSetup
{
    const string LightDir = Root + "Props/Light/";
    [Serializable] class ManPart { public string name, mode, mat, kind; public bool cast; public int probe, tris; }
    sealed class Man { public ManPart[] parts; public Dictionary<string, Dictionary<string, object>> mats; public Dictionary<string, object> raw; }
    static Man Manifest(string room)
    {
        var raw = (Dictionary<string, object>)MiniJson.Parse(File.ReadAllText(LightDir + room + "/" + room + "_light.json")); var m = new Man { raw = raw, mats = new() };
        m.parts = ((List<object>)raw["parts"]).Cast<Dictionary<string, object>>().Select(p => new ManPart { name = (string)p["name"], mode = (string)p["mode"], mat = (string)p["mat"], kind = p["kind"] as string ?? "", cast = (bool)p["cast"], probe = (int)(double)p["probe"], tris = (int)(double)p["tris"] }).ToArray();
        foreach (var k in (Dictionary<string, object>)raw["mats"]) m.mats[k.Key] = (Dictionary<string, object>)k.Value; return m;
    }
    static float[] Floats(object o) => ((List<object>)o).Select(x => (float)(double)x).ToArray();
    static T Load<T>(string path) where T : UnityEngine.Object { var a = AssetDatabase.LoadAssetAtPath<T>(path); if (!a) throw new Exception("缺资源 " + path); return a; }
    static Material New(string key, string shader)
    {
        Directory.CreateDirectory(Mats); string path = Mats + key + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); var s = Shader.Find(shader); if (!s) throw new Exception("找不到着色器 " + shader);
        if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, path); } else { m.shader = s; m.shaderKeywords = new string[0]; } m.renderQueue = -1; EditorUtility.SetDirty(m); return mats[key] = m;
    }
    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    static void Flag(Material m, string prop, string kw, bool on) { m.SetFloat(prop, on ? 1 : 0); if (on) m.EnableKeyword(kw); else m.DisableKeyword(kw); }

    // ---------------- 材质怎么调：都在这一张表里 ----------------
    /// <summary>name 里带哪个字样 → 乘色、光滑度范围（遮罩 A 通道 0 和 1 各对应多少）、法线强度、反射强度。先匹配到的算数。乘色用来把木头拉回效果图 10 的蜜色橡木。</summary>
    static readonly (string key, string tint, float lo, float hi, float bump, float spec)[] Looks =
    {
        ("Books__Foil", "#FFFFFF", .2f, .85f, 1, 1), ("Books", "#FFFFFF", .0f, .55f, 1, .6f), ("Brass", "#FFFFFF", .15f, 1, 1, 1), ("Sign", "#FFFFFF", .1f, .5f, 1, .8f), ("Bark", "#FFFFFF", 0, .5f, 1, .5f), ("EndGrain", "#FFF2E2", .1f, .7f, 1, .8f),
        ("Plaster", "#FFFFFF", .0f, .35f, 1, .5f), ("Milk", "#FFFFFF", .1f, .55f, 1, .7f), ("DeskOak", "#FFE2BE", .42f, .82f, .8f, 1.15f), ("Oak_Desk", "#FFE4C2", .35f, .85f, .9f, .45f), ("Aluminium", "#FFFFFF", .2f, .9f, 1, 1), ("Oak_Landing", "#FFE4C2", .35f, .82f, .9f, 1.1f), ("Tile", "#FFFFFF", .25f, .92f, 1, 1.2f),
        ("Oak_Floor", "#FFFAF3", .25f, .80f, 1, 1), ("Oak", "#FFE8CC", .25f, .80f, 1, 1), ("Stairs", "#FFE8CC", .25f, .80f, 1, 1), ("Wood", "#FFE8CC", .2f, .75f, 1, 1),
    };
    /// <summary>第二张表（L 路第二轮）：棚子反射、夜里补光、乘色（可以大于 1）、反射、金属、法线各乘多少。房间的件按材质名找，道具按贴图名找，先匹配到的算数。
    /// studio：金属改照「棚子」（FishRoom.hlsl 的 studio），釉面和漆面加一层；night：夜里自己带的一点暖光，免得书、搁板、绿萝成黑剪影；metal：阳极氧化铝不是镜子，当成一半漫反射才认得出是银灰色。</summary>
    static readonly (string key, float studio, float night, float r, float g, float b, float spec, float metal, float bump)[] Tune =
    {
        ("LaptopTable", 0, 0, 1, 1, 1, 1, 1, 1), ("Books", 0, .34f, 1, 1, 1, 1, 1, 1), ("WallShelf", 0, .08f, 1, 1, 1, 1, 1, 1), ("Bark", 0, .035f, 1.9f, 1.75f, 1.7f, 1, 1, 1), ("Tile", 3.0f, 0, 1.0f, .985f, .985f, .6f, 1, 1),
        ("Laptop", 1, 0, .97f, 1.06f, 1.24f, 1, .45f, 1), ("MetalBowl", 1, 0, 1.0f, 1.03f, 1.08f, 1, .97f, .5f), ("Spoon", 1, 0, 1.0f, 1.03f, 1.08f, 1, .97f, 1), ("RiceCooker", .9f, 0, 1.05f, 1.025f, 1.0f, 1, 1, 1), ("RiceBowl", .8f, 0, 1.03f, 1.01f, .97f, 1, 1, 1), ("RicePaddle", .4f, 0, 1.12f, 1.12f, 1.12f, 1, 1, 1),
        ("Mug", .45f, 0, 1.01f, 1.0f, .97f, 1, 1, 1), ("PencilCup", .35f, 0, 1.0f, 1.0f, .99f, 1, 1, 1), ("DeskLamp", .16f, 0, .90f, .90f, .94f, .78f, 1, 1), ("Cushion", 0, .02f, 1.22f, 1.17f, 1.06f, .25f, 1, 1), ("Blanket", 0, .03f, 1.26f, 1.22f, 1.15f, .15f, 1, 1.4f), ("Note", 0, 0, 1.04f, 1.02f, .97f, .6f, 1, 1), ("PottedPlant", 0, .045f, 1.5f, 1.38f, 1.4f, 1, 1, 1),
    };
    static void Tuned(Material m, string name)
    {
        m.SetFloat("_Top", name.Contains("RiceBowl") ? BowlTop : name.Contains("RiceCooker") ? CookerTop : name.EndsWith("Pothos", StringComparison.Ordinal) ? PothosTop : 1);
        var t = Tune.FirstOrDefault(x => name.Contains(x.key)); if (t.key == null) { m.SetFloat("_Studio", 0); m.SetColor("_Night", Color.black); return; } var c = m.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(c.r * t.r, c.g * t.g, c.b * t.b)); m.SetFloat("_Studio", t.studio); m.SetColor("_Night", new Color(t.night, t.night * .74f, t.night * .54f));
        m.SetFloat("_Spec", m.GetFloat("_Spec") * t.spec); m.SetFloat("_Metal", m.GetFloat("_Metal") * t.metal); m.SetFloat("_BumpScale", m.GetFloat("_BumpScale") * t.bump); m.SetFloat("_Silver", t.key == "Laptop" ? .72f : t.key == "Blanket" ? .35f : 0); m.SetFloat("_Pillow", t.key == "Tile" ? 8 : 0);   // 75 mm 方砖，一张贴图 8 × 8 块
    }
    static Material PartMat(string room, ManPart p, Man man)
    {
        var d = man.mats[p.mat]; string dir = LightDir + room + "/Textures/"; var f = d.TryGetValue("files", out var fo) ? fo as Dictionary<string, object> : null;
        Texture2D T(string k) => f != null && f.TryGetValue(k, out var n) ? Load<Texture2D>(dir + (string)n) : null; var col = Floats(d["color"]); var baseCol = new Color(col[0], col[1], col[2]); string key = room + "_" + p.name;
        int probe = p.probe >= 0 ? p.probe : room == "desk" && (p.mat == "Brass_Aged" || p.mat == "Lantern_Emit") ? 2 : 0;   // E3 把小提灯挪进屋（门右边桌上），烘焙只给 y > .16 的走廊件 5 号，提灯成了 -1；吃离它最近的 2 号（拱门口，约 0.68 BU），不吃 0 号坐垫（约 2 BU、靠窗）
        if (p.kind == "CURTAIN")
        {
            var c = New(key, "DaFeiYu/Curtain"); if (T("base")) c.SetTexture("_BaseMap", T("base")); c.SetColor("_BaseColor", new Color(1, .98f, .95f)); c.SetVector("_Out", new Vector4(0, 0, 1, 0)); c.SetFloat("_Through", .95f); c.SetFloat("_Alpha", .46f); c.SetFloat("_Crease", .34f); c.SetFloat("_Cool", .9f); return c;   // 窗墙的法线在 Unity 里是 +z：往屋里飘
        }
        if (p.mat.Contains("LanternGlass") || p.mat.Contains("Lantern_Emit"))
        {
            var g = New(key, "DaFeiYu/Glass"); g.SetColor("_BaseColor", new Color(.62f, .46f, .28f)); g.SetFloat("_Alpha", .85f); g.SetFloat("_Edge", .95f); g.SetFloat("_Rough", .45f); g.SetColor("_Emit", new Color(4.2f, 2.9f, 1.75f)); g.SetFloat("_EmitGroup", 3); g.SetFloat("_Frost", 1); g.SetTexture("_BaseMap", Load<Texture2D>(LightDir + room + "/Textures/Lantern_Emission.png")); g.SetFloat("_Probe", probe); return g;
        }
        if (p.mat.Contains("Glass"))
        {
            var g = New(key, "DaFeiYu/Glass"); g.SetFloat("_Alpha", .03f); g.SetFloat("_Edge", .25f); g.SetFloat("_Rough", .05f); g.SetFloat("_Refl", .9f); g.SetFloat("_Rain", 1);
            if (p.mat == "IcedTea__Glass") { g.SetFloat("_Rain", 0); g.SetTexture("_BumpMap", T("normal")); g.SetFloat("_Rough", .10f); g.SetFloat("_Probe", 1); g.SetColor("_BaseColor", new Color(1, .95f, .88f)); g.SetVector("_Cup", new Vector4(.8f, .75f, .817f, .948f)); g.SetFloat("_FresMax", .25f); g.SetFloat("_Soak", .2f); g.SetFloat("_Haze", .15f); }   // E3 冰茶的杯壁和吸管（_Cup：杯口上沿在贴图 v .784–.814，吸管在 .953 以上；_FresMax：轮廓边上掠射反射冲到 1，一个像素宽，抗锯齿后是一串橙白小点，封在 .25）：不是窗，不淌雨痕；凝露用 Condensation 的法线，粗糙度着色器只收常数，取 Condensation_Roughness 的均值 .10；吃 1 号点位（路中间，离杯子最近）。茶、冰、柠檬、杯垫是不透明的烘焙件，走下面的 FishEnv
            return g;
        }
        if (p.mat.Contains("LED") && !p.mat.Contains("Alu")) { var b = New(key, "DaFeiYu/Backdrop"); b.SetColor("_BaseColor", new Color(5.2f, 5.2f, 5.2f)); b.SetFloat("_Group", 4); b.SetColor("_Off", new Color(.60f, .56f, .48f)); return b; }
        var m = New(key, "DaFeiYu/Env"); Fill(m, T("base"), T("normal"), T("mask"), p.mat, baseCol, (float)(double)d["smooth"], (float)(double)d["metal"]); Flag(m, "_UseLM", "_FISH_LM", p.mode == "LM"); m.SetFloat("_Probe", probe);
        if (p.mode != "LM" && (p.mat.Contains("Leaf") || p.mat.EndsWith("Pothos", StringComparison.Ordinal))) { var c0 = m.GetColor("_BaseColor"); Leafy(m); m.SetColor("_BaseColor", new Color(c0.r * .95f, c0.g * 1.0f, c0.b * .9f)); m.SetColor("_Through", new Color(.30f, .50f, .12f)); if (room == "kitchen") m.SetFloat("_Probe", 3); } Tuned(m, p.mat); m.SetFloat("_Bleach", new[] { "Oak", "Wood", "Stairs" }.Any(k => p.mat.Contains(k)) ? .74f : 0); m.SetVector("_Soak", p.mat.StartsWith("IcedTea__", StringComparison.Ordinal) ? new Vector4(.045f, .05f, .045f, .1f) : Vector4.zero); m.SetVector("_Brew", p.mat == "IcedTea__Amber" ? new Vector4(.05f, 4.5f, .15f, .4f) : p.mat.StartsWith("IcedTea__", StringComparison.Ordinal) ? new Vector4(.4f, 1.4f, .3f, .3f) : Vector4.zero); return m;   // 上过漆的木头：太阳斑是暖白，不是浓橙
    }
    static void Fill(Material m, Texture2D bas, Texture2D normal, Texture2D mask, string name, Color tint, float smooth, float metal)
    {
        m.SetTexture("_BaseMap", bas); m.SetTexture("_BumpMap", normal); m.SetTexture("_MaskMap", mask); var l = Looks.FirstOrDefault(x => name.Contains(x.key)); bool known = l.key != null; var t = known ? Hex(l.tint) : Color.white; m.SetColor("_BaseColor", new Color(tint.r * t.r, tint.g * t.g, tint.b * t.b));
        m.SetFloat("_BumpScale", known ? l.bump : 1); m.SetFloat("_Spec", known ? l.spec : 1); if (mask) { m.SetFloat("_SmoothLo", known ? l.lo : 0); m.SetFloat("_SmoothHi", known ? l.hi : 1); m.SetFloat("_Metal", 1); } else { m.SetFloat("_SmoothLo", smooth); m.SetFloat("_SmoothHi", smooth); m.SetFloat("_Metal", Mathf.Max(0, metal)); }
        m.SetFloat("_Warm", name.Contains("Oak") || name.Contains("Wood") || name.Contains("Stairs") ? .45f : name.Contains("Plaster") && !name.Contains("Hall") || name.Contains("Milk") ? PlasterWarm : 0);
    }
    /// <summary>厨房灯带直照（FishEnv 的 _Top，乘 topLight；叶子另外乘墙上那片 ledWash）各件乘多少，12-25 复看定的：碗离灯带近、正对着它，夜里比白天还亮，收一点；
    /// 电饭煲只有朝上的锅盖顶吃得到（机身正面背对灯带），多给一点，机身压暗以后锅盖顶仍然是亮的；绿萝的叶子比身后的墙离灯带近、正面朝着它，不能比墙暗。别的都是 1。</summary>
    const float BowlTop = .6f, CookerTop = 2, PothosTop = 2.4f;
    /// <summary>灰泥墙的间接光往哪边偏：中间调偏暖、约 (172,160,146)，冷色只留在最暗处。0 = 照补光原来的颜色。</summary>
    const float PlasterWarm = -.45f;
    static void Leafy(Material m) { var c = m.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(c.r * 2.1f, c.g * 1.95f, c.b * 1.15f)); m.SetColor("_Through", new Color(.50f, .80f, .16f)); m.SetFloat("_Cull", 0); m.SetFloat("_Spec", .9f); }
    /// <summary>道具（桌上的、厨房的）：原来的 Lit 材质 → FishEnv，贴图照用，遮罩用 pack_props.py 合好的。probe：吃哪个点位的 SH。</summary>
    static Material PropMat(Material src, int probe)
    {
        string n = src.name; var bas = src.GetTexture("_BaseMap") as Texture2D; string pre = bas ? bas.name.Replace("_BaseColor", "") : ""; bool special = src.GetColor("_BaseColor") != Color.white || src.GetFloat("_Cull") != 2 || new[] { "Opal", "Reflector", "Display", "Tea", "Leaves", "Glass" }.Any(k => n.EndsWith(k, StringComparison.Ordinal));
        string key = special || pre == "" ? $"prop_{n}_p{probe}" : $"prop_{pre}_p{probe}"; if (mats.TryGetValue(key, out var old) && old) return old;
        if (src.HasProperty("_Surface") && src.GetFloat("_Surface") > .5f) { var g = New(key, "DaFeiYu/Glass"); g.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); g.SetFloat("_Alpha", .05f); g.SetFloat("_Edge", .42f); g.SetFloat("_Rough", .10f); g.SetFloat("_Refl", 1.1f); g.SetFloat("_Probe", probe); g.SetColor("_BaseColor", new Color(.96f, .98f, 1)); return g; }
        string mp = LightDir + "Masks/" + pre + "_Mask.png"; var mask = File.Exists(mp) ? Load<Texture2D>(mp) : null; var m = New(key, "DaFeiYu/Env"); m.SetTexture("_BaseMap", bas); m.SetTexture("_BumpMap", src.GetTexture("_BumpMap")); m.SetTexture("_MaskMap", mask); var c = src.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(c.r, c.g, c.b));
        m.SetFloat("_SmoothLo", 0); m.SetFloat("_SmoothHi", mask ? 1 : .5f); m.SetFloat("_Metal", mask ? 1 : 0); m.SetFloat("_Probe", probe); m.SetFloat("_Cull", src.GetFloat("_Cull")); m.SetFloat("_Spec", 1); m.SetFloat("_BumpScale", 1); if (n.Contains("Leaves")) Leafy(m);   // 先归位：下面 Tuned 是乘上去的，不归位每搭一次就多乘一遍
       
        if (n.EndsWith("Opal", StringComparison.Ordinal)) { m.SetColor("_Emit", new Color(6f, 5.0f, 3.7f)); m.SetFloat("_EmitGroup", 1); m.SetColor("_BaseColor", new Color(c.r * .62f, c.g * .60f, c.b * .56f)); } else if (n.EndsWith("Reflector", StringComparison.Ordinal)) { m.SetColor("_Emit", new Color(1.9f, 1.55f, 1.15f)); m.SetFloat("_EmitGroup", 1); m.SetColor("_BaseColor", new Color(c.r * .40f, c.g * .385f, c.b * .36f)); }   // 灯罩里面：点位 SH 不知道有罩子挡着，没开灯时按六成的遮蔽压暗，不许比墙亮
        else if (n.EndsWith("Display", StringComparison.Ordinal)) { m.SetColor("_Emit", new Color(.55f, .75f, 1.15f)); m.SetFloat("_EmitGroup", 7); m.SetColor("_BaseColor", Color.black); m.SetFloat("_SmoothHi", .9f); m.SetFloat("_SmoothLo", .9f); }
        Tuned(m, n); if (n.EndsWith("Tea", StringComparison.Ordinal)) { m.SetFloat("_Spec", .12f); m.SetFloat("_Studio", 0); } return m;
    }
    /// <summary>一件道具的全部材质换掉。米、米饭、缎面走 FishSoft（第一遍 Prop 已经换好），这里补上点位。</summary>
    static void Dress(GameObject g, int probe)
    {
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(x =>
        {
            if (!x) return x; if (x.shader.name == "DaFeiYu/Soft") { x.SetFloat("_Probe", probe); EditorUtility.SetDirty(x); return x; }
            return x.shader.name.StartsWith("DaFeiYu/", StringComparison.Ordinal) ? x : PropMat(x, probe);
        }).ToArray();
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { Merge(r); if (NoCast.Contains(r.name)) r.shadowCastingMode = ShadowCastingMode.Off; }
    }
    /// <summary>笔记本盖背面的发光小鲸鱼：盖子上一片贴着的小网格，跟着盖子开合。白天只比铝壳浅一点，屏幕亮着的夜里看得出在发光。大小按盖子的世界尺寸定。</summary>
    [Serializable] class LogoJ { public float[] v; public int[] t; }
    static void LidLogo(Transform laptop)
    {
        var lid = laptop.GetComponentsInChildren<Transform>(true).First(x => x.name == "Lid"); var mesh = lid.GetComponent<MeshFilter>().sharedMesh.bounds; var j = JsonUtility.FromJson<LogoJ>(File.ReadAllText(Data + "whale_logo.json")); string path = Mats + "whale_logo.asset";
        // Lid 局部：x 横、y 从转轴往上、−z 是盖子背面。横竖的缩放不一样，按世界长度折回局部，鲸鱼才不变形
        var s = lid.lossyScale; float w = .36f * mesh.size.x * Mathf.Abs(s.x); var at = new Vector3(mesh.center.x, mesh.min.y + mesh.size.y * .56f, 0); var v = Enumerable.Range(0, j.v.Length / 2).Select(i => new Vector3(at.x + j.v[i * 2] * w / Mathf.Abs(s.x), at.y + j.v[i * 2 + 1] * w / Mathf.Abs(s.y), 0)).ToArray();
        // 贴在背面上：从后往前找每个点落在盖子网格的哪一层
        var src = lid.GetComponent<MeshFilter>().sharedMesh; var mv = src.vertices; var mt = src.triangles; for (int i = 0; i < v.Length; i++) { float z = 1e9f; for (int k = 0; k < mt.Length; k += 3) { Vector3 a = mv[mt[k]], b = mv[mt[k + 1]], c = mv[mt[k + 2]]; float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(d) < 1e-9f) continue; float u = ((b.y - c.y) * (v[i].x - c.x) + (c.x - b.x) * (v[i].y - c.y)) / d, q = ((c.y - a.y) * (v[i].x - c.x) + (a.x - c.x) * (v[i].y - c.y)) / d; if (u < -1e-4f || q < -1e-4f || u + q > 1.0001f) continue; z = Mathf.Min(z, u * a.z + q * b.z + (1 - u - q) * c.z); } v[i].z = (z > 1e8f ? mesh.min.z : z) - .0012f / Mathf.Abs(s.z); }
        var tri = j.t.ToArray(); var m = new Mesh { name = "whale_logo" }; m.SetVertices(v); m.SetNormals(Enumerable.Repeat(Vector3.back, v.Length).ToArray()); m.SetTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), v.Length).ToArray()); m.SetUVs(0, new Vector2[v.Length]); if (Vector3.Cross(v[tri[1]] - v[tri[0]], v[tri[2]] - v[tri[0]]).z > 0) Array.Reverse(tri); m.SetTriangles(tri, 0); m.RecalculateBounds();
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); var g = new GameObject("WhaleLogo"); g.transform.SetParent(lid, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off;
        var mat = New("laptop_logo", "DaFeiYu/Env"); mat.SetColor("_BaseColor", new Color(.88f, .93f, 1)); mat.SetFloat("_Metal", 0); mat.SetFloat("_SmoothLo", .5f); mat.SetFloat("_SmoothHi", .5f); mat.SetFloat("_EmitGroup", 7); mat.SetColor("_Emit", new Color(.34f, .50f, .78f)); r.sharedMaterial = mat;
    }
    /// <summary>太小、贴着别的东西、或者藏在里面，影子看不出来的件：不投影，省下阴影图里的提交。</summary>
    static readonly HashSet<string> NoCast = new() { "Coaster", "Tea", "Screen", "TopSheet", "Pencil", "Bulb", "Vines", "Bow", "LCD", "RiceSurface", "InnerPot", "Button", "Axles", "BoxHinge", "Hinge", "Bezel", "Clip_L", "Clip_R", "Gate", "WallBracket", "GlassShell", "DoorHardware" };   // DoorHardware：E3 门扇的黄铜合页和门钮，贴着门扇
    /// <summary>一个渲染器里材质相同的子网格并成一个：少提交几次（前向、投影各省一遍），画面不变。骨骼权重、形态键照带。网格存成资产。</summary>
    static readonly Dictionary<string, Mesh> mergedMesh = new();   // 这一次搭建里合过的：同一件用了两份时（绿萝和加长藤）直接复用，删掉重建会让前一份丢网格
    static void Merge(Renderer r)
    {
        var smr = r as SkinnedMeshRenderer; var mf = r.GetComponent<MeshFilter>(); var src = smr ? smr.sharedMesh : mf ? mf.sharedMesh : null; var ms = r.sharedMaterials; if (!src || src.subMeshCount != ms.Length || ms.Distinct().Count() == ms.Length) return;
        string path = Mats + "merged_" + src.name + "_" + string.Join("", ms.Select(m => Array.IndexOf(ms, m).ToString("x"))) + ".asset"; var uniq = ms.Distinct().ToArray(); if (mergedMesh.TryGetValue(path, out var done) && done) { if (smr) smr.sharedMesh = done; else mf.sharedMesh = done; r.sharedMaterials = uniq; return; }
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); var m2 = UnityEngine.Object.Instantiate(src); m2.name = src.name; var tris = uniq.Select(u => Enumerable.Range(0, ms.Length).Where(i => ms[i] == u).SelectMany(i => src.GetTriangles(i)).ToArray()).ToArray(); m2.subMeshCount = uniq.Length; for (int i = 0; i < uniq.Length; i++) m2.SetTriangles(tris[i], i, false); m2.bounds = src.bounds;
        AssetDatabase.CreateAsset(m2, path); mergedMesh[path] = m2; if (smr) smr.sharedMesh = m2; else mf.sharedMesh = m2; r.sharedMaterials = uniq;
    }
    /// <summary>不会动的道具：子件里和根同一个材质的网格并到根上，一次提交（E3 笔筒 + 9 支笔：前向 10 次、投影 10 次 → 各 1 次）。画面不变。网格存成资产。</summary>
    static void JoinProp(GameObject g)
    {
        var root = g.GetComponent<MeshRenderer>(); if (!root || root.sharedMaterials.Length != 1) return; var same = g.GetComponentsInChildren<MeshRenderer>(true).Where(r => r != root && r.sharedMaterials.Length == 1 && r.sharedMaterial == root.sharedMaterial).ToArray(); if (same.Length == 0) return;
        string path = Mats + "joinprop_" + g.name + ".asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); var to = root.transform.worldToLocalMatrix;
        var m = new Mesh { name = "joinprop_" + g.name }; m.CombineMeshes(new[] { root }.Concat(same).Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = to * r.transform.localToWorldMatrix }).ToArray(), true, true); m.RecalculateBounds(); AssetDatabase.CreateAsset(m, path); root.GetComponent<MeshFilter>().sharedMesh = m; foreach (var r in same) r.enabled = false;
    }
    /// <summary>进了光照贴图、用同一套贴图的件合成一个网格、一个材质（书的布面和烫金、踏面和踢面、指示牌的木头和铜钉）：金属和光滑度本来就在遮罩贴图里。返回剩下几件。</summary>
    static int Join(string room, GameObject g, Man man)
    {
        Renderer At(ManPart p) => g.GetComponentsInChildren<Transform>(true).First(t => t.name == p.name || p.mat.Contains("LED") && t.name == "厨房.灯带").GetComponent<Renderer>();
        foreach (var k in man.parts.Where(p => p.mode == "LM" && man.mats[p.mat]["tex"] != null).GroupBy(p => (p.cast, man.mats[p.mat]["tex"])).Where(k => k.Count() > 1))
        {
            var rs = k.OrderBy(p => p.mat.Contains("Brass") || p.mat.Contains("Foil") ? 1 : 0).ThenByDescending(p => p.tris).Select(At).ToArray(); string path = Mats + $"join_{room}_{k.Key.Item2}_{(k.Key.cast ? 1 : 0)}.asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); var to = rs[0].transform.worldToLocalMatrix;
            var m = new Mesh { name = "join_" + k.Key.Item2, indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(rs.Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = to * r.transform.localToWorldMatrix }).ToArray(), true, true); m.RecalculateBounds(); AssetDatabase.CreateAsset(m, path); rs[0].GetComponent<MeshFilter>().sharedMesh = m; foreach (var r in rs.Skip(1)) r.gameObject.SetActive(false);
        }
        return g.GetComponentsInChildren<Renderer>().Length;
    }
    /// <summary>不透明的东西按谁挡谁排次序：她（2000–2020）→ 道具 → 房间 → 窗外。厨房的瓷砖墙大半被锅和米盒挡着，先画墙等于白算一遍最贵的像素；画面不变。build 最后调一次。</summary>
    static void Order(Transform room)
    {
        foreach (var m in room.GetComponentsInChildren<Renderer>(true).Where(r => !r.GetComponentInParent<DaFeiYu.FishCharacter>()).SelectMany(r => r.sharedMaterials).Where(m => m && m.shader.name is "DaFeiYu/Env" or "DaFeiYu/Soft" or "DaFeiYu/Backdrop").Distinct())
        { bool wall = m.name.Contains("Plaster") || m.name.Contains("Tile"), lm = m.IsKeywordEnabled("_FISH_LM"); m.renderQueue = m.shader.name.EndsWith("Backdrop", StringComparison.Ordinal) ? 2070 : wall ? 2065 : lm ? 2060 : 2030; EditorUtility.SetDirty(m); }
    }
    /// <summary>房间投影用的一整块：所有要投影的件合成一个网格，只投影不显示，一次提交。</summary>
    static void Caster(string room, Transform parent, List<MeshFilter> parts)
    {
        string path = Mats + "caster_" + room + ".asset"; if (AssetDatabase.LoadAssetAtPath<Mesh>(path)) AssetDatabase.DeleteAsset(path); var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        foreach (var f in parts) { var M = parent.worldToLocalMatrix * f.transform.localToWorldMatrix; int k = v.Count; var m = f.sharedMesh; v.AddRange(m.vertices.Select(M.MultiplyPoint3x4)); n.AddRange(m.normals.Select(x => M.MultiplyVector(x).normalized)); for (int s = 0; s < m.subMeshCount; s++) t.AddRange(m.GetTriangles(s).Select(i => i + k)); }
        var c = new Mesh { name = "caster_" + room, indexFormat = IndexFormat.UInt32 }; c.SetVertices(v); c.SetNormals(n); c.SetTriangles(t, 0); c.RecalculateBounds(); AssetDatabase.CreateAsset(c, path);
        var g = new GameObject("房间投影"); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = c; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = New("caster", "DaFeiYu/Env"); r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
    }

    // ---------------- 摆房间 ----------------
    /// <summary>把一个房间的合并件摆进去（坐标已经是房间局部），填好 FishLight 的那一份。</summary>
    static void Room(string room, Transform parent, FishLight.Baked b, int herPoints, bool isDesk, StringBuilder log)
    {
        var man = Manifest(room); string dir = LightDir + room + "/"; var g = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(dir + room + "_env.fbx")); g.name = isDesk ? "书桌房间" : "厨房房间"; g.transform.SetParent(parent, false); int tris = 0, cast = 0; var casters = new List<MeshFilter>();
        foreach (var p in man.parts)
        {
            var t = g.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == p.name); if (!t) throw new Exception($"{room}_env.fbx 里没有 {p.name}"); var r = t.GetComponent<MeshRenderer>(); r.sharedMaterial = PartMat(room, p, man); bool glow = r.sharedMaterial.shader.name != "DaFeiYu/Env";
            r.shadowCastingMode = ShadowCastingMode.Off; tris += p.tris; if (p.cast && !glow) { cast++; casters.Add(t.GetComponent<MeshFilter>()); } if (p.mat.Contains("LED") && !p.mat.Contains("Alu")) t.name = "厨房.灯带";
        }
        Caster(room, parent, casters); int draws = Join(room, g, man); var raw = man.raw; var layers = (Dictionary<string, object>)raw["layers"]; var sun = (Dictionary<string, object>)raw["sun"]; b.room = room; b.layer = layers.Keys.ToArray(); if (b.layer.Length > 16) throw new Exception("层数超过 16");
        b.lm = b.layer.Select(l => Load<Texture2D>($"{dir}{room}_LM_{l}.exr")).ToArray(); b.rf = b.layer.Select(l => Load<Texture2D>($"{dir}{room}_RF_{l}.exr")).ToArray();
        // 场景坐标 → Unity：书桌 DeskCorner (X, Y, Z) → (−Y, Z, X)；厨房 → (−X, Z, −Y)
        Vector3 U(float[] v) => isDesk ? new Vector3(-v[1], v[2], v[0]) : new Vector3(-v[0], v[2], -v[1]);
        b.points = ((Dictionary<string, object>)raw["points"]).Values.Select(x => U(Floats(x))).ToArray(); b.herPoints = herPoints; b.refl = U(Floats(raw["refl"])); var box = ((List<object>)raw["box"]).Select(x => U(Floats(x))).ToArray(); b.lo = Vector3.Min(box[0], box[1]); b.hi = Vector3.Max(box[0], box[1]);
        Vector3 wn = isDesk ? Vector3.forward : Vector3.right, side = isDesk ? Vector3.left : Vector3.back; b.sunAz = b.layer.Select(l => { if (!sun.TryGetValue(l, out var d)) return -999; var u = U(Floats(d)); return Mathf.Atan2(Vector3.Dot(u, side), Vector3.Dot(u, wn)) * Mathf.Rad2Deg; }).ToArray();   // 每层太阳烘的时候在哪个方位
        b.sh = b.layer.SelectMany(l => ((List<object>)((Dictionary<string, object>)layers[l])["sh"]).SelectMany(p => ((List<object>)p).SelectMany(Floats))).ToArray(); if (b.sh.Length != b.layer.Length * b.points.Length * 27) throw new Exception($"SH 个数不对：{b.sh.Length}");
        log.AppendLine($"{room}：{man.parts.Length} 件 {tris} 面（投影并成 1 件，显示 {draws} 件），{b.layer.Length} 层光 {string.Join(" ", b.layer)}，图集 {b.lm[0].width}²，{raw["density"]} 像素/BU，{raw["samples"]} 采样，来自 {raw["source"]}");
    }
    /// <summary>以前单独成件、现在并进房间网格的东西：留一个同名的空节点，别的路按名字找得到位置。</summary>
    static void Anchor0(string name, Transform parent, Vector3 pos, float yaw = 0) { if (parent.Find(name)) return; var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; t.localRotation = Quaternion.Euler(0, yaw, 0); }
    static Material ViewMat()
    {
        var m = New("window_view", "DaFeiYu/Backdrop"); string e = Root + "Props/Env/Textures/Backdrop_"; m.SetTexture("_BaseMap", Load<Texture2D>(e + "Day.png")); m.SetTexture("_Map1", Load<Texture2D>(e + "Golden.png")); m.SetTexture("_Map2", Load<Texture2D>(e + "Night.png")); m.SetTexture("_Map3", Load<Texture2D>(e + "Overcast.png"));
        Flag(m, "_View", "_FISH_VIEW", true); m.SetFloat("_Group", 6); m.SetColor("_BaseColor", new Color(1.08f, 1.08f, 1.055f)); m.SetFloat("_Wash", 0); return m;   // E2d 的新图没有荧光，不用再洗；提亮 8%、蓝少一点，树的明暗差和颜色才够（建议 4）
    }
}

/// <summary>够用的 JSON 读取（清单里有以名字当键的表，JsonUtility 读不了）：对象 → Dictionary（保留次序），数组 → List，数 → double。</summary>
static class MiniJson
{
    public static object Parse(string s) { int i = 0; return Value(s, ref i); }
    static void Space(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
    static object Value(string s, ref int i)
    {
        Space(s, ref i); char c = s[i];
        if (c == '{') { var d = new Dictionary<string, object>(); i++; Space(s, ref i); while (s[i] != '}') { Space(s, ref i); string k = Str(s, ref i); Space(s, ref i); i++; d[k] = Value(s, ref i); Space(s, ref i); if (s[i] == ',') { i++; Space(s, ref i); } } i++; return d; }
        if (c == '[') { var l = new List<object>(); i++; Space(s, ref i); while (s[i] != ']') { l.Add(Value(s, ref i)); Space(s, ref i); if (s[i] == ',') { i++; Space(s, ref i); } } i++; return l; }
        if (c == '"') return Str(s, ref i); if (c == 't') { i += 4; return true; } if (c == 'f') { i += 5; return false; } if (c == 'n') { i += 4; return null; }
        int a = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++; return double.Parse(s.Substring(a, i - a), System.Globalization.CultureInfo.InvariantCulture);
    }
    static string Str(string s, ref int i)
    {
        var b = new StringBuilder(); i++; while (s[i] != '"') { if (s[i] == '\\') { i++; char e = s[i++]; if (e == 'u') { b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; } else b.Append(e switch { 'n' => '\n', 't' => '\t', 'r' => '\r', 'b' => '\b', 'f' => '\f', _ => e }); } else b.Append(s[i++]); } i++; return b.ToString();
    }
}
