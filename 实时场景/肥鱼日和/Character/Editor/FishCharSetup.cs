// 大肥鱼角色：从 P09 参考预制体搭运行版预制体（批处理入口 DaFeiYu.EditorTools.FishCharSetup.Build）。
// 只读 Assets/P09Ref（参考），产出全在 Assets/DaFeiYu3D/Character/：材质、预制体、尾鳍探针；最后把角色 FBX 的 Read/Write 关掉。
// 不引用 DeepSeekMaid 的类型（并进测试台时没有 P09Ref 也能编译）：旧组件的数据用 SerializedObject 按字段名读。
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DaFeiYu.EditorTools
{
    public static class FishCharSetup
    {
        public const string Root = "Assets/DaFeiYu3D/Character/";
        public const string RefDir = "Assets/P09Ref/DeepSeekMaid/";
        public const string PrefabPath = Root + "Prefabs/DaFeiYu.prefab";
        public const int RenderingLayers = 1 << 1;   // 渲染器不用第 0 位（E 4.2 / A 6.4）

        static readonly StringBuilder Log = new StringBuilder();
        static void Note(string s) { Log.AppendLine(s); }
        static void Need(bool ok, string msg) { if (!ok) throw new System.Exception(msg); }

        public static void Build()
        {
            Log.Clear();
            ShaderUtil.allowAsyncCompilation = false;
            var fbxImporter = (ModelImporter)AssetImporter.GetAtPath(FishCharInfo.Fbx);
            if (!fbxImporter.isReadable) { fbxImporter.isReadable = true; fbxImporter.SaveAndReimport(); }
            else AssetDatabase.ImportAsset(FishCharInfo.Fbx, ImportAssetOptions.ForceUpdate);   // 让 FishImport 的张手法线生效

            var cel = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Shaders/FishCel.shader");
            var eye = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Shaders/FishEye.shader");
            foreach (var s in new[] { cel, eye })
            {
                Need(s, "shader missing");
                foreach (var m in ShaderUtil.GetShaderMessages(s)) Debug.Log($"[SHADER] {s.name} {m.severity} {m.file}:{m.line} {m.message} | {m.messageDetails} | {m.platform}");
                Need(!ShaderUtil.ShaderHasError(s), "shader error " + s.name);
            }

            // ---- 材质 ----
            var mats = new Dictionary<string, Material>
            {
                ["Cheeks"] = MakeMaterial("FishCheeks", "Cheeks", cel, "WhaleInk", "WhaleLockSep", "WhaleFringe", "WhaleGlaze"),
                ["PaintedCel"] = MakeMaterial("FishCostume", "PaintedCel", cel, "WhaleProtect", "WhaleLockSep", "WhaleFringe", "WhaleGlaze"),
                ["Ocean"] = MakeMaterial("FishOcean", "Ocean", cel, "WhaleProtect", "WhaleLockSep", "WhaleFringe", "WhaleGlaze"),
                ["HairFront"] = MakeMaterial("FishHairFront", "IndigoHair", cel, "WhaleProtect"),
                // 后发 Curls：ID 就绪时它们的轮廓、刘海线、发釉在着色器里整件 discard，干脆不排这些 Pass；发组分隔（α .08）保留
                ["HairBack"] = MakeMaterial("FishHairBack", "IndigoHair", cel, "WhaleProtect", "WhaleInk", "WhaleFringe", "WhaleGlaze"),
                ["FaceDetails"] = MakeMaterial("FishFace", "FaceDetails", eye),
            };

            // ---- 预制体 ----
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(RefDir + "DeepSeek.prefab");
            Need(src, "P09 reference prefab missing");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "DaFeiYu";
            try
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FishCharInfo.Fbx);
                var fbxParts = fbx.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => r.name);
                var all = go.GetComponentsInChildren<Transform>(true);
                Transform Find(string n) => System.Array.Find(all, t => t && t.name == n);   // 合并后发会删掉几个节点
                var parts = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Need(parts.Length == 16, "parts " + parts.Length);
                foreach (var r in parts)
                {
                    Need(fbxParts.TryGetValue(r.name, out var f), "no fbx part " + r.name);
                    r.sharedMesh = f.sharedMesh;
                    string key = r.sharedMaterial ? r.sharedMaterial.name : "";
                    if (key == "IndigoHair") key = r.name == "Hair" ? "HairFront" : "HairBack";
                    Need(mats.ContainsKey(key), "material map " + r.name + " " + key);
                    r.sharedMaterial = mats[key];
                    r.renderingLayerMask = RenderingLayers;
                    r.skinnedMotionVectors = false;
                    r.updateWhenOffscreen = false;
                    Note($"[PART] {r.name} <- {mats[key].name} bones {r.bones.Length} verts {r.sharedMesh.vertexCount}");
                }
                parts = MergeCurls(parts, Root + "Model/FishCurls.asset");
                var animator = go.GetComponentInChildren<Animator>(true);
                animator.avatar = fbx.GetComponentInChildren<Animator>(true) ? fbx.GetComponentInChildren<Animator>(true).avatar
                    : AssetDatabase.LoadAllAssetsAtPath(FishCharInfo.Fbx).OfType<Avatar>().FirstOrDefault();
                Need(animator.avatar && animator.avatar.isValid, "avatar");
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // 手动渲染时拿不到可见判定（B 4.4）
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = null;

                // 旧组件的数据
                MonoBehaviour Old(string type) => go.GetComponents<MonoBehaviour>().FirstOrDefault(m => m && m.GetType().Name == type);
                var oldView = new SerializedObject(Old("WhaleView"));
                var oldFace = new SerializedObject(Old("WhaleFace"));
                var oldDyn = Old("WhaleDynamics");

                var face = go.AddComponent<FishFace>();
                face.face = (SkinnedMeshRenderer)oldFace.FindProperty("face").objectReferenceValue;
                var profile = go.AddComponent<FishProfile>();
                profile.controls = face;
                profile.head = (Transform)oldView.FindProperty("head").objectReferenceValue;
                profile.portrait = (SkinnedMeshRenderer)oldView.FindProperty("portrait").objectReferenceValue;
                profile.hair = parts.First(p => p.name == "Hair");
                profile.forwardLocal = oldView.FindProperty("forwardLocal").vector3Value;
                profile.leftLocal = oldView.FindProperty("leftLocal").vector3Value;
                profile.upLocal = oldView.FindProperty("upLocal").vector3Value;
                Need(profile.head && profile.portrait && face.face, "view binding");
                Note($"[VIEW] head {profile.head.name} fwd {profile.forwardLocal} left {profile.leftLocal} up {profile.upLocal}");
                var gaze = go.AddComponent<FishGaze>();
                gaze.face = face; gaze.view = profile;
                var dyn = go.AddComponent<FishDynamics>();
                if (oldDyn) CopyFields(new SerializedObject(oldDyn), new SerializedObject(dyn));

                var ch = go.AddComponent<FishCharacter>();
                CopyFields(new SerializedObject(Old("WhaleLighting")), new SerializedObject(ch));
                var lines = Old("WhaleLockLines");
                if (lines) ch.lockStrength = new SerializedObject(lines).FindProperty("strength").floatValue;
                FishFrillSetup.Bake(go, Log);   // 肩花边；要在裙子前面
                Note($"[SHADE] strength {ch.strength} glints {ch.glints} outline {ch.outline} grade {ch.colorGrade} key {ch.cameraKey} lock {ch.lockStrength} brow {ch.browThroughHair}");
                ch.face = face; ch.gaze = gaze; ch.profile = profile; ch.dynamics = dyn; ch.animator = animator; FishSkirtSetup.Bake(go, Log); dyn.CaptureBind();
                ch.tailRenderer = parts.First(p => p.name == "WhaleTail");
                ch.mouth = profile.head.GetComponentsInChildren<Transform>(true).First(t => t.name == "Mouth");
                ch.tailProbes = BakeTail(go, ch.tailRenderer, Find("Tail03"));

                // WhaleGaze 依赖 WhaleFace（RequireComponent），WhaleFace 放最后删
                foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m && m.GetType().Namespace == "DeepSeekMaid")
                             .OrderBy(m => m.GetType().Name == "WhaleFace" ? 1 : 0).ToArray())
                    Object.DestroyImmediate(m);
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true)) Need(m && m.GetType().Namespace == "DaFeiYu", "leftover component " + (m ? m.GetType().FullName : "missing"));

                System.IO.Directory.CreateDirectory(Root + "Prefabs");
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath, out bool ok);
                Need(ok, "save prefab");
                Note("[PREFAB] saved " + PrefabPath);
            }
            finally { Object.DestroyImmediate(go); }

            // 探针烘好了，关掉 Read/Write（省一份 CPU 侧网格拷贝）
            fbxImporter = (ModelImporter)AssetImporter.GetAtPath(FishCharInfo.Fbx);
            fbxImporter.isReadable = false; fbxImporter.SaveAndReimport();
            var check = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Note($"[READWRITE] off; prefab meshes ok {check.All(r => r.sharedMesh)} readable {check.Any(r => r.sharedMesh.isReadable)}");
            AssetDatabase.SaveAssets();
            Debug.Log("[FishCharSetup]\n" + Log);
        }

        /// <summary>后发 8 件（Curls.*，同一材质、同一副 96 根骨）并成一个蒙皮件：三角面、权重、画面不变，
        /// 每帧少 7 次蒙皮派发，颜色、阴影、发片 ID、发组分隔 4 个 Pass 各少 7 次绘制。</summary>
        static SkinnedMeshRenderer[] MergeCurls(SkinnedMeshRenderer[] parts, string path)
        {
            var curls = parts.Where(p => p.name.StartsWith("Curls.")).OrderBy(p => p.name, System.StringComparer.Ordinal).ToArray();
            Need(curls.Length == 8, "curls " + curls.Length);
            var host = curls[0]; var bones = host.bones; var bind = host.sharedMesh.bindposes;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var w = new List<BoneWeight>(); var tri = new List<int>();
            var uv = new[] { new List<Vector2>(), new List<Vector2>(), new List<Vector2>(), new List<Vector2>() };
            var box = new Bounds(); bool any = false;
            foreach (var r in curls)
            {
                var m = r.sharedMesh; int at = v.Count;
                Need(m.blendShapeCount == 0 && m.subMeshCount == 1 && r.sharedMaterial == host.sharedMaterial, "curls mesh " + r.name);
                Need(r.rootBone == host.rootBone, "curls root bone " + r.name);
                var map = new int[r.bones.Length];
                for (int i = 0; i < map.Length; i++)
                {
                    map[i] = System.Array.IndexOf(bones, r.bones[i]); Need(map[i] >= 0, "curls bone " + r.name);
                    var a = m.bindposes[i]; var b = bind[map[i]]; for (int k = 0; k < 16; k++) Need(Mathf.Abs(a[k] - b[k]) < 1e-5f, "curls bindpose " + r.name);
                }
                v.AddRange(m.vertices); n.AddRange(m.normals); c.AddRange(m.colors32);
                for (int k = 0; k < 4; k++) { var t = new List<Vector2>(); m.GetUVs(k, t); Need(t.Count == m.vertexCount, "curls uv" + k + " " + r.name); uv[k].AddRange(t); }
                foreach (var q in m.boneWeights) { var x = q; x.boneIndex0 = map[q.boneIndex0]; x.boneIndex1 = map[q.boneIndex1]; x.boneIndex2 = map[q.boneIndex2]; x.boneIndex3 = map[q.boneIndex3]; w.Add(x); }
                tri.AddRange(m.triangles.Select(t => t + at));
                if (!any) { box = r.localBounds; any = true; } else box.Encapsulate(r.localBounds);
            }
            Need(n.Count == v.Count && c.Count == v.Count && w.Count == v.Count, "curls attributes");
            var mesh = new Mesh { name = "FishCurls", indexFormat = v.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); for (int k = 0; k < 4; k++) mesh.SetUVs(k, uv[k]);
            mesh.boneWeights = w.ToArray(); mesh.bindposes = bind; mesh.SetTriangles(tri, 0); mesh.bounds = box; mesh.UploadMeshData(false);
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; } else AssetDatabase.CreateAsset(mesh, path);
            var so = new SerializedObject(mesh); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(mesh);   // 运行时不留 CPU 拷贝
            foreach (var r in curls) if (r != host) Object.DestroyImmediate(r.gameObject);
            host.gameObject.name = "Curls"; host.sharedMesh = mesh; host.localBounds = box;
            Note($"[CURLS] 8 parts -> 1: verts {v.Count} tris {tri.Count / 3}");
            return parts.Where(p => p).ToArray();
        }

        static Material MakeMaterial(string name, string source, Shader shader, params string[] off)
        {
            var s = AssetDatabase.LoadAssetAtPath<Material>(RefDir + source + ".mat");
            Need(s, "ref material " + source);
            var m = new Material(shader) { name = name };
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                string p = shader.GetPropertyName(i);
                switch (shader.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        var t = s.HasTexture(p) ? s.GetTexture(p) : null;
                        if (t)
                        {
                            var copy = AssetDatabase.LoadAssetAtPath<Texture>(Root + "Maps/" + System.IO.Path.GetFileName(AssetDatabase.GetAssetPath(t)));
                            Need(copy, "map copy " + t.name);
                            m.SetTexture(p, copy);
                        }
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Color: if (s.HasColor(p)) m.SetColor(p, s.GetColor(p)); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Float:
                    case UnityEngine.Rendering.ShaderPropertyType.Range: if (s.HasFloat(p)) m.SetFloat(p, s.GetFloat(p)); break;
                }
            }
            m.renderQueue = s.renderQueue;
            // 16 位（鲸尾）只由鲸尾自己写，别的件的 COLOR 不清它：尾鳍外壳线靠这一位避开「尾巴画过的地方」，
            // B1 先画完全部颜色再画线，头发要是清掉它，尾鳍的线就会压到发尖上
            if (m.HasFloat("_ClassMask")) m.SetFloat("_ClassMask", Mathf.Approximately(m.GetFloat("_Class"), 16) ? 112 : 96);
            foreach (var pass in off) m.SetShaderPassEnabled(pass, false);
            string path = Root + "Materials/" + name + ".mat";
            System.IO.Directory.CreateDirectory(Root + "Materials");
            var old = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (old) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); m = old; EditorUtility.SetDirty(m); }
            else AssetDatabase.CreateAsset(m, path);
            Note($"[MAT] {name} <- {source} queue {m.renderQueue} layer {m.GetFloat("_Layer")} class {m.GetFloat("_Class")} off [{string.Join(",", off)}]");
            return m;
        }

        static void CopyFields(SerializedObject from, SerializedObject to)
        {
            var it = from.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name == "m_Script") continue;
                var dst = to.FindProperty(it.name);
                if (dst != null && dst.propertyType == it.propertyType) to.CopyFromSerializedProperty(it);
            }
            to.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>原 WhaleTailPat 构造函数里的筛选，搬到编辑器预烘。</summary>
        static FishTailProbes BakeTail(GameObject root, SkinnedMeshRenderer tail, Transform mid)
        {
            Need(tail && mid && tail.sharedMesh.isReadable, "tail bake needs a readable mesh");
            var mesh = tail.sharedMesh; var rig = tail.bones; var bind = mesh.bindposes;
            var weights = mesh.boneWeights; var v = mesh.vertices;
            var local = root.transform.worldToLocalMatrix * tail.transform.localToWorldMatrix;
            var used = new List<int>(); var pts = new List<Vector3>(); var bi = new List<int>(); var bw = new List<float>();
            int Use(int j) { int k = used.IndexOf(j); if (k < 0) { used.Add(j); k = used.Count - 1; } return k; }
            for (int k = 0; k < v.Length; k++)
            {
                var p = local.MultiplyPoint3x4(v[k]);
                if (p.z < .37f || p.y > .119f) continue;
                var w = weights[k];
                if (!rig[w.boneIndex0].IsChildOf(mid)) continue;
                pts.Add(v[k]);
                bi.Add(Use(w.boneIndex0)); bi.Add(Use(w.boneIndex1)); bi.Add(Use(w.boneIndex2)); bi.Add(Use(w.boneIndex3));
                bw.Add(w.weight0); bw.Add(w.weight1); bw.Add(w.weight2); bw.Add(w.weight3);
            }
            var data = ScriptableObject.CreateInstance<FishTailProbes>();
            data.joint = mid.name;
            data.boneNames = used.Select(j => rig[j].name).ToArray();
            data.bindposes = used.Select(j => bind[j]).ToArray();
            data.points = pts.ToArray(); data.bones = bi.ToArray(); data.weights = bw.ToArray();
            // 精简子集：根空间 xz 按 0.006 BU 分格，每格留最低的点（扁平尾鳍上下两面里留下表面）
            var cells = new Dictionary<(int, int), int>();
            for (int k = 0; k < data.points.Length; k++)
            {
                var p = local.MultiplyPoint3x4(data.points[k]);
                var key = (Mathf.FloorToInt(p.x / .006f), Mathf.FloorToInt(p.z / .006f));
                if (!cells.TryGetValue(key, out int j) || local.MultiplyPoint3x4(data.points[j]).y > p.y) cells[key] = k;
            }
            data.keep = cells.Values.OrderBy(k => k).ToArray();
            string path = Root + "Data/FishTailProbes.asset";
            System.IO.Directory.CreateDirectory(Root + "Data");
            var old = AssetDatabase.LoadAssetAtPath<FishTailProbes>(path);
            if (old) { EditorUtility.CopySerialized(data, old); Object.DestroyImmediate(data); data = old; EditorUtility.SetDirty(data); }
            else AssetDatabase.CreateAsset(data, path);
            Note($"[TAIL] probes {data.points.Length} (runtime subset {data.keep.Length}) bones {data.boneNames.Length} ({string.Join(",", data.boneNames)})");
            return data;
        }
    }
}
