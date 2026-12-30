using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DaFeiYu;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>把 Data~/brain/*.json、Anim/ 里的片段、root.json、道具片段、毯子的形态键、Kitchen_WalkPlan.json、Desk_WalkPlan.json、Kitchen_Rice.json 烘成 Resources/FishBrain/FishBook.asset。换片段、换布局以后重跑一次（批处理入口 Run）。</summary>
public static class FishCook
{
    static readonly string[] Shaders = { "DaFeiYu/Lcd", "DaFeiYu/LcdInk", "DaFeiYu/Steam", "DaFeiYu/Dot", "DaFeiYu/Grain", "DaFeiYu/Glow" };
    const string Root = "Assets/DaFeiYu3D/", Anim = Root + "Anim/", Out = Root + "Resources/FishBrain/"; const float MM = .006195f;
    [Serializable] class ActionFile { public FishAction[] actions; }
    [Serializable] class HerJ { public float[] pos; public float yaw; }
    [Serializable] class ArchJ { public float centre_z, clear_height; }
    [Serializable] class Layout { public int version; public HerJ her; public ArchJ arch; }
    static readonly StringBuilder log = new(); public static string Log => log.ToString();
    // 批处理打开时可能一个场景都没有（Library/LastSceneManagerSetup 是空的），InstantiatePrefab 会返回 null：先建一个空场景
    public static void Run() { int code = 0; try { if (!UnityEngine.SceneManagement.SceneManager.GetActiveScene().IsValid()) UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene); Cook(); } catch (Exception e) { code = 1; log.AppendLine("FAILED: " + e); Debug.LogException(e); } Directory.CreateDirectory("Shots"); File.WriteAllText("Shots/cook.txt", log.ToString(), new UTF8Encoding(false)); Debug.Log(log); EditorApplication.Exit(code); }

    // ---------------- json（数组里混着数字和字符串，JsonUtility 读不了） ----------------
    static Dictionary<string, object> Read(string path) => (Dictionary<string, object>)FishFaceClip.Json.Parse(File.ReadAllText(path));
    static List<object> L(object o) => (List<object>)o; static float F(object o) => Convert.ToSingle(o, CultureInfo.InvariantCulture); static float[] Fs(object o) => L(o).Select(F).ToArray();

    // ---------------- 位姿：Blender 局部（x, y, z, 绕 Z 的度）→ Unity（x, y, z, 绕 Y 的度） ----------------
    static Vector4 U(float x, float y, float z, float rz) => new(-x, z, -y, -rz);
    static Vector4 Mul(Vector4 a, Vector4 b) { var p = Quaternion.Euler(0, a.w, 0) * (Vector3)b; return new Vector4(a.x + p.x, a.y + p.y, a.z + p.z, a.w + b.w); }

    static GameObject rig; static FishCharacter her; static Transform body; static Dictionary<Transform, Matrix4x4> bind; static Transform[] order;
    public static void Cook()
    {
        log.Clear(); log.AppendLine($"FishCook {DateTime.Now:yyyy-MM-dd HH:mm:ss}"); Directory.CreateDirectory(Out);
        File.Copy(Root + "Data~/brain/brain.json", Out + "brain.json", true); AssetDatabase.Refresh();
        var acts = JsonUtility.FromJson<ActionFile>(File.ReadAllText(Root + "Data~/brain/actions.json")).actions; var lay = JsonUtility.FromJson<Layout>(File.ReadAllText(Root + "Data~/layout_desk.json"));
        var seat = new Vector4(lay.her.pos[0], lay.her.pos[1], lay.her.pos[2], lay.her.yaw); var arch = lay.arch != null ? new Vector3(0, lay.arch.clear_height * .5f, lay.arch.centre_z) : Vector3.zero; log.AppendLine($"书桌布局 v{lay.version}，坐垫 {seat:F3}，拱门洞口中心 {arch:F3}");
        rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Character/Prefabs/DaFeiYu.prefab")); rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); her = rig.GetComponent<FishCharacter>(); body = her.animator.transform; Bind(); Sole();
        var book = AssetDatabase.LoadAssetAtPath<FishBook>(Out + "FishBook.asset"); bool fresh = !book; if (fresh) book = ScriptableObject.CreateInstance<FishBook>();
        var clips = new List<FishClip>(); book.coverKeys = new string[0]; book.sole = sole[0].Concat(sole[1]).ToArray();
        foreach (var a in acts) for (int i = 0; i < a.clips.Length; i++)
        {
            string src = a.clips[i].Split('|').FirstOrDefault(x => File.Exists(Anim + x + ".fbx")) ?? throw new Exception("缺片段 " + a.clips[i]), id = a.clips[i] = src; if (clips.Any(c => c.id == id)) continue;
            string fbx = Anim + src + ".fbx", face = Anim + src + ".face.json"; var anim = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            var j = Read(face); var c = new FishClip { id = id, body = anim, face = AssetDatabase.LoadAssetAtPath<TextAsset>(face), last = (int)F(j["lastFrame"]), loop = j.TryGetValue("loop", out var lo) && lo is true, kitchen = a.anchor == "kitchen" };
            if (!c.face) throw new Exception("表情没导入 " + face); if (Mathf.Abs(anim.length - c.last / 30f) > .02f) log.AppendLine($"  注意 {id}：片段长 {anim.length:F3} 秒，表情表写 {c.last / 30f:F3}");
            if (j.TryGetValue("safeExitFrames", out var sf)) c.safe = L(sf).Select(x => (int)F(x)).ToArray(); if (j.TryGetValue("stay", out var sa)) c.stay = L(sa).Select(x => (int)F(x)).ToArray(); if (j.TryGetValue("stayExit", out var se)) c.stayExit = L(se).Select(x => (int)F(x)).ToArray();
            c.events = j.TryGetValue("events", out var ev) ? L(ev).Cast<Dictionary<string, object>>().Select(e => new FishEvent { frame = (int)F(e["frame"]), name = e["name"] as string, target = e.TryGetValue("target", out var t) ? t as string ?? "" : "", at = e.TryGetValue("positionMm", out var q) ? (Vector3)U(Fs(q)[0] * MM, Fs(q)[1] * MM, Fs(q)[2] * MM, 0) : default }).OrderBy(e => e.frame).ToArray() : new FishEvent[0];
            c.gaze = File.ReadAllText(face).Contains("\"Look") && L(j["keys"]).Cast<Dictionary<string, object>>().Any(k => ((Dictionary<string, object>)k["weights"]).Keys.Any(x => x.StartsWith("Look")));
            c.wink = L(j["keys"]).Cast<Dictionary<string, object>>().Any(k => { var w = (Dictionary<string, object>)k["weights"]; float B(string n) => w.TryGetValue(n, out var x) ? F(x) : 0; return Mathf.Abs(B("Blink.L") - B("Blink.R")) > 25; });
            var anchor = a.anchor == "seat" ? seat : Vector4.zero; c.root = a.anchor == "" ? new float[0] : Roots(src, anchor, c.last); if (j.TryGetValue("seatScaleY", out var sy)) c.seat = Fs(sy); Cover(c, book);
            if (j.TryGetValue("mask", out var mk)) Tail(c, j.TryGetValue("blend", out var bl) ? bl as string ?? "" : "",L(mk).Cast<string>().ToArray(), j.TryGetValue("hold", out var hd) ? L(hd).Select(x => (int)F(x)).ToArray() : new int[0]);
            c.props = Props(src, anchor); bool Sit(string k) => j.TryGetValue(k, out var v) && v is string q && (q.StartsWith("Sit") || q.StartsWith("Curl")); if (a.anchor != "" && !Sit("pose") && !File.Exists(Anim + src + ".root.json")) throw new Exception($"{id}：不是坐着、躺着起头的，又写了 anchor，要有 {src}.root.json，不然她会瞬移到原点"); bool sits = Sit("pose") && (Sit("exitPose") || Sit("endPose")) && !((string)j["pose"]).StartsWith("Sit_Lean"); c.feet = sits ? new byte[0] : Feet(c, a.anchor == "" ? Roots(src, default, c.last) : c.root);   // 从头坐到尾的（吃饭、书桌上）、躺下起身的不锁脚；靠着锅打盹时脚平放在地上，照样钉住
            clips.Add(c);
        }
        book.clips = clips.ToArray(); book.actions = acts; book.arch = arch; book.Reindex(); book.walks = Walks(); Gaits(book); Spoon(book); Rice(book); book.shaders = Shaders.Select(n => Shader.Find(n) ?? throw new Exception("没有着色器 " + n)).ToArray(); EditorUtility.SetDirty(book); if (fresh) AssetDatabase.CreateAsset(book, Out + "FishBook.asset"); AssetDatabase.SaveAssets(); Object.DestroyImmediate(rig);
        log.AppendLine($"片段 {book.clips.Length}，走位 {book.walks.Length}，动作 {acts.Length}，FishBook.asset {new FileInfo(Out + "FishBook.asset").Length / 1024} KB");
        Jumps(book);
        foreach (var c in book.clips) log.AppendLine($"  {c.id,-24} {c.last,4} 帧 根 {c.root.Length / 4,3} 道具轨 {c.props.Length,2}（{string.Join(" ", c.props.Select(p => p.prop + (p.path == "" ? "" : "/" + p.path.Split('/').Last())).Distinct().Take(4))}）落脚帧 左{c.feet.Count(x => (x & 1) != 0)} 右{c.feet.Count(x => (x & 2) != 0)}{(c.cover.Length > 0 ? " 毯子" : "")}{(c.seat.Length > 0 ? " 坐垫" : "")}{(c.gaze ? " 自带视线" : "")}{(c.wink ? " 单眼" : "")}{(c.blend == "walk" ? $" 叠在走路上 {c.mask.Length} 骨" : c.blend != "" ? $" 尾巴层 {c.blend} {c.mask.Length} 骨{(c.hold.Length == 2 ? $" 停 F{c.hold[0]}–F{c.hold[1]}" : "")}" : "")}");
    }

    // ---------------- 骨架 ----------------
    static void Bind()
    {
        bind = new(); foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { var b = r.bones; var p = r.sharedMesh.bindposes; for (int i = 0; i < b.Length; i++) if (b[i] && !bind.ContainsKey(b[i])) bind[b[i]] = rig.transform.worldToLocalMatrix * r.transform.localToWorldMatrix * p[i].inverse; }
        order = body.GetComponentsInChildren<Transform>(true).Where(bind.ContainsKey).ToArray();   // 父在前
    }
    static Transform Bone(string n) => order.First(t => t.name == n);
    /// <summary>尾巴层片段（face.json 顶层写了 mask）：逐帧采样 mask 里几根骨的 localRotation，采法同 Jumps（身体片段在角色预制体上 SampleAnimation）。四元数和上一帧同号，运行时插值不绕远路。</summary>
    static void Tail(FishClip c, string blend, string[] mask, int[] hold)
    {
        if (blend is not ("override" or "additive")) throw new Exception($"{c.id}：face.json 的 blend 只认 override / additive，写的是「{blend}」");
        if (hold.Length != 0 && (hold.Length != 2 || hold[0] < 0 || hold[1] < hold[0] || hold[1] > c.last)) throw new Exception($"{c.id}：hold 要写 [停, 续]，0 ≤ 停 ≤ 续 ≤ {c.last}");
        var bones = mask.Select(n => order.FirstOrDefault(t => t.name == n) ?? throw new Exception($"{c.id}：mask 里的骨 {n} 骨架上没有")).ToArray(); int m = bones.Length; var d = new float[(c.last + 1) * m * 4];
        for (int f = 0; f <= c.last; f++)
        {
            c.body.SampleAnimation(body.gameObject, Mathf.Min(f / 30f, c.body.length));
            for (int k = 0; k < m; k++) { var q = bones[k].localRotation; int i = (f * m + k) * 4; if (f > 0 && q.x * d[i - m * 4] + q.y * d[i - m * 4 + 1] + q.z * d[i - m * 4 + 2] + q.w * d[i - m * 4 + 3] < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w); d[i] = q.x; d[i + 1] = q.y; d[i + 2] = q.z; d[i + 3] = q.w; }
        }
        c.blend = blend; c.mask = mask; c.hold = hold; c.tail = d;
    }

    /// <summary>困着走、饱着走：和平常走逐帧比，差多少存成一张小表（FishClip.Gait），运行时不多混片段。</summary>
    static void Gaits(FishBook b)
    {
        var ts = body.GetComponentsInChildren<Transform>(true).Where(t => t != body).ToArray(); var names = ts.Select(t => t.name).ToArray(); FishClip One(string id) => b.Clip(b.Action(id).clips[0]);
        (Quaternion[] q, Vector3[] p) All(FishClip c) { var q = new List<Quaternion>(); var p = new List<Vector3>(); for (int f = 0; f <= c.last; f++) { c.body.SampleAnimation(body.gameObject, Mathf.Min(f / 30f, c.body.length)); foreach (var t in ts) { q.Add(t.localRotation); p.Add(t.localPosition); } } return (q.ToArray(), p.ToArray()); }
        foreach (var id in FishBook.Gaits) if (b.Has(id)) { var a = One("walk.loop"); var c = One(id); if (c.last != a.last || c.last != 26) throw new Exception($"{c.id} 要和 {a.id} 一样是 26 帧一圈"); var x = All(a); var y = All(c); c.Gait(names, x.q, x.p, y.q, y.p); log.AppendLine($"  {id}：和 {a.id} 差 {c.mask.Length} 根骨（{string.Join(" ", c.mask)}），最多挪 {c.shift.Max(Mathf.Abs) / MM:F1} mm"); }
    }

    // ---------------- 根位移 ----------------
    static float[] Roots(string id, Vector4 anchor, int last)
    {
        var l = new List<Vector4>(); string p = Anim + id + ".root.json";
        if (!File.Exists(p)) l.Add(default);
        else
        {
            var j = Read(p); if (j.ContainsKey("frames")) foreach (var f in L(j["frames"])) { var v = Fs(f); l.Add(U(v[0] * MM, v[1] * MM, v[2] * MM, v[3])); }
            else if (j.ContainsKey("samples")) foreach (Dictionary<string, object> s in L(j["samples"])) { var v = Fs(s["stageBU"]); l.Add(U(v[0], v[1], v[2], v[3])); }
            else foreach (Dictionary<string, object> s in L(j["keys"])) { var v = Fs(s["xyz"]); l.Add(U(v[0], v[1], v[2], 0)); }
            if (l.Count != last + 1) log.AppendLine($"  注意 {id}：根位移 {l.Count} 帧，片段 {last + 1} 帧");
        }
        l = l.Select(v => Mul(anchor, v)).ToList();
        if (l.All(v => (v - l[0]).sqrMagnitude < 1e-10f)) l = l.Take(1).ToList(); return l.SelectMany(v => new[] { v.x, v.y, v.z, v.w }).ToArray();
    }
    /// <summary>片段本身逐帧转得最快的地方（身体骨），和循环首尾的差：接缝跳变要和它比。</summary>
    static void Jumps(FishBook b)
    {
        if (!rig) { rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Character/Prefabs/DaFeiYu.prefab")); her = rig.GetComponent<FishCharacter>(); body = her.animator.transform; Bind(); }
        var bones = order.Where(t => !t.name.StartsWith("Pleat") && !t.name.StartsWith("Hem") && !t.name.Contains("Mantle") && !t.name.Contains("Wisp")).ToArray(); log.AppendLine("片段里逐帧（1/30 秒）转角最大的骨：");
        foreach (var c in b.clips) { var was = new Quaternion[bones.Length]; var first = new Quaternion[bones.Length]; float m = 0; string at = ""; for (int f = 0; f <= c.last; f++) { c.body.SampleAnimation(body.gameObject, Mathf.Min(f / 30f, c.body.length)); for (int i = 0; i < bones.Length; i++) { var q = bones[i].localRotation; if (f == 0) first[i] = q; else { float d = Quaternion.Angle(q, was[i]); if (d > m) { m = d; at = $"F{f} {bones[i].name}"; } } was[i] = q; } } float seam = 0; for (int i = 0; i < bones.Length; i++) seam = Mathf.Max(seam, Quaternion.Angle(first[i], was[i])); log.AppendLine($"  {c.id,-22} {m,5:F1}° {at,-18}{(c.loop ? $" 首尾差 {seam:F2}°" : "")}"); }
        Object.DestroyImmediate(rig);
    }

    // ---------------- 道具轨 ----------------
    static FishTrack[] Props(string id, Vector4 anchor)
    {
        var l = new List<FishTrack>(); foreach (var f in Directory.GetFiles(Anim, id + "__*.fbx"))
        {
            string path = f.Replace('\\', '/'); var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path); var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__")); var g = Object.Instantiate(pf); int n = Mathf.RoundToInt(clip.length * 30); var ts = g.GetComponentsInChildren<Transform>(true).Where(t => t != g.transform).ToArray(); var data = ts.ToDictionary(t => t, _ => new List<float>()); bool Still(List<float> d) { for (int i = 10; i < d.Count; i++) if (Mathf.Abs(d[i] - d[i % 10]) >= 2e-5f) return false; return true; }
            (string prop, string rel, bool world) Map(Transform t)
            {
                string p = AnimationUtility.CalculateTransformPath(t, g.transform); string top = p.Split('/')[0], rest = p.Length > top.Length ? p[(top.Length + 1)..] : "";
                return top switch { "RiceCooker" => ("电饭煲", rest, false), "RiceBox_Mount" => ("米盒", rest, false), "Notepad" => ("便签本", rest, false), "NoteStage" => (rest == "" ? "" : "纸条", "", true), "MetalBowl" => ("金属碗", rest, true), "RicePaddle" => ("饭勺", rest, true), "Spoon" => ("勺子", rest, true), "Mug" => ("茶杯", rest, true), "Blanket" => ("毛毯", rest, true), "Blanket_Covered" => ("盖毯", rest, true), _ => ("", "", false) };
            }
            for (int i = 0; i <= n; i++)
            {
                clip.SampleAnimation(g, Mathf.Min(i / 30f, clip.length)); foreach (var t in ts)
                {
                    var (_, rel, world) = Map(t); Vector3 p = t.localPosition, s = t.localScale; var q = t.localRotation;
                    if (world && rel == "") { var a = Quaternion.Euler(0, anchor.w, 0); p = (Vector3)anchor + a * t.position; q = a * t.rotation; s = t.lossyScale; }
                    data[t].AddRange(new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w, s.x, s.y, s.z });
                }
            }
            bool ribbon = ts.Any(t => t.name.StartsWith("Ribbon_") && !Still(data[t]));   // 丝带有一节在动，整条链就都收：不动的那几节也要每帧写回底，余摆才不会越加越偏
            foreach (var t in ts)
            {
                var (prop, rel, world) = Map(t); if (prop == "") continue; var d = data[t]; if (!world && (rel == "" || Still(d) && !(ribbon && t.name.StartsWith("Ribbon_")))) continue;
                for (int i = 10; i < d.Count; i += 10) if (d[i + 3] * d[i - 7] + d[i + 4] * d[i - 6] + d[i + 5] * d[i - 5] + d[i + 6] * d[i - 4] < 0) for (int k = 3; k < 7; k++) d[i + k] *= -1;   // 四元数别绕远路
                l.Add(new FishTrack { prop = prop, path = rel, world = world, data = d.ToArray() });
            }
            Object.DestroyImmediate(g);
        }
        return l.Where(t => !(t.world && t.path != "")).ToArray();
    }
    /// <summary>小勺搭在碗里时相对碗的位置：取 K-37 第 0 帧的勺子减去碗的使用位（K-33 进场末帧）。</summary>
    static void Spoon(FishBook b)
    {
        var s = b.Clip(b.Action("eat.bite").clips[0]).props.FirstOrDefault(p => p.prop == "勺子"); var w = b.Clip(b.Action("cook.bowl").clips[0]).props.FirstOrDefault(p => p.prop == "金属碗"); if (s == null || w == null) return; int e = w.data.Length - 10;
        b.spoonOnBowl = new Pose(new Vector3(s.data[0] - w.data[e], s.data[1] - w.data[e + 1], s.data[2] - w.data[e + 2]), new Quaternion(s.data[3], s.data[4], s.data[5], s.data[6])); log.AppendLine($"小勺相对碗心 {b.spoonOnBowl.position / MM:F2} mm，碗使用位 {new Vector3(-w.data[e], -w.data[e + 2], w.data[e + 1]) / MM:F1} mm");
    }

    /// <summary>饭山的档位和余粒（Kitchen_Rice.json）。位置已经是导入后碗局部的轴向，只换单位。</summary>
    static void Rice(FishBook b)
    {
        var j = Read(Anim + "Kitchen_Rice.json"); b.rice = L(j["levels"]).Cast<Dictionary<string, object>>().OrderByDescending(x => F(x["level"])).SelectMany(x => { var p = Fs(x["localPositionMm"]); var s = Fs(x["localScale"]); return new[] { F(x["level"]), p[0] * MM, p[1] * MM, p[2] * MM, s[0], s[1], s[2], F(x["topZ"]) * MM }; }).ToArray();
        b.grains = L(j["leftover"]).Cast<Dictionary<string, object>>().Select(x => { var p = Fs(x["localPositionMm"]); var r = L(x["localRotationMatrix"]).Select(Fs).ToArray(); return new Pose(new Vector3(p[0], p[1], p[2]) * MM, Quaternion.LookRotation(new Vector3(r[0][2], r[1][2], r[2][2]), new Vector3(r[0][1], r[1][1], r[2][1]))); }).ToArray();
        var g = AssetDatabase.FindAssets("RiceGrain t:Model", new[] { Root + "Props" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>).First().GetComponentInChildren<MeshFilter>(); b.grainMesh = g.sharedMesh;
        log.AppendLine($"饭山 {b.rice.Length / 8} 档，余粒 {b.grains.Length} 粒");
    }

    // ---------------- 走位 ----------------
    static byte Source(string s) { s = s[(s.LastIndexOf('_') + 1)..]; int i = Array.IndexOf(new[] { "WalkStart", "Walk", "WalkStop", "WalkPad", "TurnL", "TurnR" }, s); return i >= 0 ? (byte)i : throw new Exception("走位表里不认识的片段 " + s); }   // 次序同 FishBook.Sources；前面的编号（G-27、G-28、G-29）不看
    /// <summary>厨房、书桌两份走位表。书桌那份另带叠加曲线（回头、点头、呼吸、尾巴、眼睛、两只脚的补偿），厨房那份只有两只脚的补偿。</summary>
    static FishWalk[] Walks()
    {
        var l = new List<FishWalk>(); foreach (string plan in new[] { "Kitchen_WalkPlan", "Desk_WalkPlan", "Desk_WalkPlan_B2" }) if (plan != "Desk_WalkPlan_B2" || File.Exists(Anim + plan + ".json")) foreach (Dictionary<string, object> s in L(Read(Anim + plan + ".json")["segments"]))   // 最后一份是去看本子的两段（E2），没装就没有
        {
            bool kitchen = plan == "Kitchen_WalkPlan";
            var fr = L(s["frames"]); int n = fr.Count; string id = s["id"] as string; var w = new FishWalk { id = kitchen ? id : id switch { "W01" => "DeskOut", "W02" => "DeskIn", "W03" => "DeskSeat", "W04" => "BookOut", "W05" => "BookIn", _ => throw new Exception("书桌走位多了一段 " + id) }, kitchen = kitchen, last = n - 1, root = new float[n * 4], src = new byte[n], srcFrame = new float[n] };
            w.keep = s.TryGetValue("reelKeepInclusive", out var rk) ? L(rk).SelectMany(Fs).Select(x => x >= w.last - 1 ? w.last : (int)x).ToArray() : new[] { 0, w.last }; float k = kitchen ? MM : 1; int c = kitchen ? 4 : 5;   // 厨房的列：x y z yaw 片段 帧；书桌多一列 look
            for (int i = 0; i < n; i++) { var v = L(fr[i]); var p = U(F(v[0]) * k, F(v[1]) * k, F(v[2]) * k, F(v[3])); for (int q = 0; q < 4; q++) w.root[i * 4 + q] = p[q]; w.src[i] = Source((string)v[c]); w.srcFrame[i] = F(v[c + 1]); }
            if (!kitchen || s.ContainsKey("footCorrectionBU"))
            {
                float[] A(string name) => s.TryGetValue(name, out var o) ? Fs(o) : new float[n]; float[] nod = A("nod_deg"), breath = A("breathBU"), tail = A("tail_deg"), sweep = A("tail_yaw_deg"), eye = A("eye_deg"); var foot = s.TryGetValue("footCorrectionBU", out var fo) ? L(fo) : null; w.over = new float[n * FishWalk.OverN];
                for (int i = 0; i < n; i++) { int o = i * FishWalk.OverN; w.over[o] = kitchen ? 0 : F(L(fr[i])[4]); w.over[o + 1] = nod[i]; w.over[o + 2] = breath[i]; w.over[o + 3] = tail[i]; w.over[o + 4] = sweep[i]; w.over[o + 5] = eye[i]; if (foot != null) for (int h = 0; h < 2; h++) { var d = Fs(L(foot[i])[h]); w.over[o + 6 + h * 3] = -d[0]; w.over[o + 7 + h * 3] = -d[1]; w.over[o + 8 + h * 3] = -d[2]; } }
            }
            if (!kitchen) w.Pace();
            l.Add(w); log.AppendLine($"  走位 {w.id}：{n} 帧，演 {string.Join("、", Enumerable.Range(0, w.keep.Length / 2).Select(i => w.keep[i * 2] + "–" + w.keep[i * 2 + 1]))}，用到 {string.Join(" ", w.src.Distinct().Select(x => FishBook.Sources[x]))}");
        }
        return l.ToArray();
    }

    // ---------------- 鞋底、落脚 ----------------
    static Vector3[][] sole;
    /// <summary>两只鞋底各取 24 个点（脚骨局部）：全跟着脚骨走的顶点里，平站时最低 0.3 mm 那一片，隔得最开的 24 个。</summary>
    static void Sole()
    {
        sole = new Vector3[2][]; for (int k = 0; k < 2; k++)
        {
            var f = Bone(k == 0 ? "Foot.L" : "Foot.R"); var pts = new List<(float y, Vector3 p)>(); foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { var m = r.sharedMesh; int b = Array.IndexOf(r.bones, f); if (b < 0) continue; var vs = m.vertices; var bw = m.boneWeights; var toRoot = rig.transform.worldToLocalMatrix * r.transform.localToWorldMatrix; var bp = m.bindposes[b]; for (int i = 0; i < vs.Length; i++) if (bw[i].boneIndex0 == b && bw[i].weight0 > .95f) pts.Add((toRoot.MultiplyPoint3x4(vs[i]).y, bp.MultiplyPoint3x4(vs[i]))); }
            float lo = pts.Min(x => x.y); var low = pts.Where(x => x.y < lo + .3f * MM).Select(x => x.p).ToList(); var o = new List<Vector3> { low[0] }; while (o.Count < 24 && o.Count < low.Count) o.Add(low.OrderByDescending(p => o.Min(q => (p - q).sqrMagnitude)).First()); sole[k] = o.ToArray();
        }
    }
    /// <summary>哪几帧哪只脚踩着：鞋底最低点离地 0.75 mm 以内；踩在便签本上时看鞋底有没有一点几乎不动。root：这条片段的根位移（走路片段用它自己的）。</summary>
    static byte[] Feet(FishClip c, float[] root)
    {
        if (root.Length <= 4) return new byte[0]; var f = new[] { Bone("Foot.L"), Bone("Foot.R") }; int n = c.last; var w = new Vector3[2, n + 1][];
        for (int i = 0; i <= n; i++) { c.body.SampleAnimation(body.gameObject, Mathf.Min(i / 30f, c.body.length)); var r = FishClip.Lerp(root, i); var q = Quaternion.Euler(0, r.w + 180, 0); for (int k = 0; k < 2; k++) w[k, i] = sole[k].Select(p => (Vector3)r + q * f[k].TransformPoint(p)).ToArray(); }
        var o = new byte[n + 1]; for (int k = 0; k < 2; k++) for (int i = 0; i <= n; i++)
        {
            float low = w[k, i].Min(p => p.y); bool on = low < .75f * MM + .0005f; if (!on) { float Still(int j) => j < 0 || j > n ? 9 : Enumerable.Range(0, sole[k].Length).Where(x => w[k, i][x].y < low + .3f * MM).Min(x => (w[k, i][x] - w[k, j][x]).magnitude); on = low < .06f && Mathf.Min(Still(i - 1), Still(i + 1)) < .0016f; } if (on) o[i] |= (byte)(1 << k);
        }
        return o;
    }
    /// <summary>毯子：每帧露哪一张、盖着那张的形态键（<片段>__Blanket.prop.json）。</summary>
    static void Cover(FishClip c, FishBook b)
    {
        string p = Anim + c.id + "__Blanket.prop.json"; if (!File.Exists(p)) return; if (b.coverKeys.Length == 0) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Props/Desk/Models/Blanket_Covered.fbx") ?? throw new Exception("缺 Blanket_Covered.fbx"); b.coverMesh = g.GetComponentInChildren<SkinnedMeshRenderer>(true).sharedMesh; b.coverKeys = Enumerable.Range(0, b.coverMesh.blendShapeCount).Select(b.coverMesh.GetBlendShapeName).ToArray(); }
        var keys = L(Read(p)["keys"]).Cast<Dictionary<string, object>>().ToList(); if (keys.Count != c.last + 1) throw new Exception($"{p} 有 {keys.Count} 帧，片段 {c.last + 1} 帧"); foreach (var k in keys[0].Keys) if (k is not ("frame" or "time" or "visible") && !b.coverKeys.Contains(k)) throw new Exception("盖毯网格没有形态键 " + k);
        c.cover = keys.SelectMany(k => new[] { (string)k["visible"] == "Blanket_Covered" ? 1f : 0 }.Concat(b.coverKeys.Select(x => k.TryGetValue(x, out var v) ? F(v) : 0))).ToArray();
    }
}
